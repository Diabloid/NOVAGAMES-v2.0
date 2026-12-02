using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.DTOs;
using NovaGames.API.Helpers;
using NovaGames.API.Services;
using NovaGames.Core.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace NovaGames.API.Controllers
{
    [Route("api/v1/[controller]")]
    [ApiController]
    [Authorize]
    public class OrdersController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLog;

        public OrdersController(AppDbContext context, IAuditLogService auditLog)
        {
            _context = context;
            _auditLog = auditLog;
        }

        // GET: api/v1/orders/my-orders
        // Повертає всі замовлення поточного користувача разом із позиціями та статусом доставки
        [HttpGet("my-orders")]
        public async Task<ActionResult<IEnumerable<OrderResponseDto>>> GetMyOrders()
        {
            if (!TryGetCurrentUserId(out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var orders = await _context.Orders
                .AsNoTracking()
                .Include(o => o.Items)
                .Include(o => o.ShippingDetail)
                .Where(o => o.UserId == userId)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            // Підтягуємо актуальні продукти одним запитом для зображень та fallback-назв
            var productIds = orders
                .SelectMany(o => o.Items)
                .Select(i => i.ProductId)
                .Distinct()
                .ToList();

            var productsById = productIds.Count > 0
                ? await _context.Products
                    .AsNoTracking()
                    .Where(p => productIds.Contains(p.Id))
                    .ToDictionaryAsync(p => p.Id)
                : new Dictionary<int, Game>();

            string baseUrl = $"{Request.Scheme}://{Request.Host}";

            var result = orders.Select(order =>
            {
                var itemDtos = order.Items.Select(oi =>
                {
                    productsById.TryGetValue(oi.ProductId, out var product);
                    string rawCover = product?.Media?.CoverUrl ?? string.Empty;
                    string fullImage = string.IsNullOrWhiteSpace(rawCover)
                        ? string.Empty
                        : rawCover.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                            ? rawCover
                            : $"{baseUrl}/{rawCover.TrimStart('/')}";

                    string title = !string.IsNullOrWhiteSpace(oi.ProductTitle)
                        ? oi.ProductTitle
                        : (product?.Title ?? $"Товар #{oi.ProductId}");

                    string type = !string.IsNullOrWhiteSpace(oi.ProductType)
                        ? oi.ProductType
                        : (product != null ? ShippingHelper.GetProductTypeLabel(product) : "Digital");

                    return new OrderItemResponseDto
                    {
                        Id = oi.Id,
                        ProductId = oi.ProductId,
                        Title = title,
                        ProductType = type,
                        ImagePath = fullImage,
                        PriceAtPurchase = oi.PriceAtPurchase,
                        Quantity = oi.Quantity
                    };
                }).ToList();

                bool hasPhysical = order.ShippingDetail != null || itemDtos.Any(i => i.ProductType == "Physical");

                return new OrderResponseDto
                {
                    Id = order.Id,
                    OrderDate = order.OrderDate,
                    PaymentMethod = order.PaymentMethod,
                    PaymentStatus = order.Status,
                    TotalAmount = order.TotalAmount,
                    HasPhysicalItems = hasPhysical,
                    Items = itemDtos,
                    ShippingDetail = order.ShippingDetail != null ? MapShippingDetail(order.ShippingDetail) : null
                };
            }).ToList();

            return Ok(result);
        }

        // PUT: api/v1/orders/5/shipping-info
        // Введення або оновлення даних доставки для замовлення з фізичним мерчем
        [HttpPut("{orderId}/shipping-info")]
        public async Task<IActionResult> UpdateOrderShippingInfo(int orderId, [FromBody] UpdateOrderShippingDto dto)
        {
            if (!TryGetCurrentUserId(out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            if (!ShippingHelper.IsCompleteAddress(dto.City, dto.PostOfficeAddress, dto.RecipientPhone) ||
                string.IsNullOrWhiteSpace(dto.RecipientName))
            {
                return BadRequest(new { Message = "Заповніть ПІБ отримувача, місто, відділення та телефон." });
            }

            var order = await _context.Orders
                .Include(o => o.ShippingDetail)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

            if (order == null)
                return NotFound(new { Message = "Замовлення не знайдено." });

            if (order.ShippingDetail == null)
                return BadRequest(new { Message = "Це замовлення не містить фізичних товарів для доставки." });

            var shipping = order.ShippingDetail;
            if (shipping.Status != ShippingStatus.AwaitingAddress && shipping.Status != ShippingStatus.Processing)
            {
                return BadRequest(new { Message = "Неможливо змінити адресу після відправлення посилки." });
            }

            shipping.RecipientName = dto.RecipientName.Trim();
            shipping.RecipientPhone = dto.RecipientPhone.Trim();
            shipping.City = dto.City.Trim();
            shipping.PostOfficeAddress = dto.PostOfficeAddress.Trim();
            shipping.ZipCode = string.IsNullOrWhiteSpace(dto.ZipCode) ? null : dto.ZipCode.Trim();

            // Якщо замовлення чекало адресу — переводимо в обробку та генеруємо ТТН
            if (shipping.Status == ShippingStatus.AwaitingAddress)
            {
                shipping.Status = ShippingStatus.Processing;
            }

            if (string.IsNullOrWhiteSpace(shipping.TrackingNumber))
            {
                shipping.TrackingNumber = ShippingHelper.GenerateTrackingNumber(order.Id);
            }

            // За бажанням зберігаємо адресу в профілі як дефолтну
            if (dto.SaveToProfile)
            {
                var user = await _context.Users.FindAsync(userId);
                if (user != null)
                {
                    user.RecipientName = shipping.RecipientName;
                    user.DeliveryPhone = shipping.RecipientPhone;
                    user.DeliveryCity = shipping.City;
                    user.DeliveryPostOffice = shipping.PostOfficeAddress;
                    user.DeliveryZipCode = shipping.ZipCode;
                }
            }

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "ORDER_SHIPPING_UPDATED",
                $"Оновлено дані доставки для замовлення ID:{order.Id} ({shipping.City}, {shipping.PostOfficeAddress}). ТТН: {shipping.TrackingNumber}");

            return Ok(new
            {
                Message = "Дані доставки збережено! Замовлення передано в обробку.",
                ShippingDetail = MapShippingDetail(shipping)
            });
        }

        // POST: api/v1/orders/5/simulate-status
        // Тестова симуляція етапів доставки: Processing -> Shipped -> Delivered
        [HttpPost("{orderId}/simulate-status")]
        public async Task<IActionResult> SimulateShippingStatus(int orderId)
        {
            if (!TryGetCurrentUserId(out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var order = await _context.Orders
                .Include(o => o.ShippingDetail)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

            if (order == null)
                return NotFound(new { Message = "Замовлення не знайдено." });

            if (order.ShippingDetail == null)
                return BadRequest(new { Message = "У цього замовлення немає фізичної доставки." });

            var shipping = order.ShippingDetail;

            if (shipping.Status == ShippingStatus.AwaitingAddress)
                return BadRequest(new { Message = "Спочатку вкажіть дані доставки для цього замовлення." });

            if (shipping.Status == ShippingStatus.Delivered)
                return BadRequest(new { Message = "Посилка вже прибула у відділення. Підтвердіть отримання («Забрав» або «Не забрав»)." });

            if (shipping.Status == ShippingStatus.Received || shipping.Status == ShippingStatus.Declined)
                return BadRequest(new { Message = "Доставку за цим замовленням уже завершено." });

            var nextStatus = ShippingHelper.GetNextSimulatedStatus(shipping.Status);
            if (!nextStatus.HasValue)
                return BadRequest(new { Message = "Неможливо просунути поточний статус доставки." });

            var now = DateTime.UtcNow;
            shipping.Status = nextStatus.Value;

            if (string.IsNullOrWhiteSpace(shipping.TrackingNumber))
            {
                shipping.TrackingNumber = ShippingHelper.GenerateTrackingNumber(order.Id, now);
            }

            if (nextStatus.Value == ShippingStatus.Shipped)
            {
                shipping.ShippedAt = now;
            }
            else if (nextStatus.Value == ShippingStatus.Delivered)
            {
                shipping.ShippedAt ??= now;
                shipping.DeliveredAt = now;
            }

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "ORDER_SHIPPING_SIMULATED",
                $"Симуляція доставки замовлення ID:{order.Id} -> статус {shipping.Status} (ТТН: {shipping.TrackingNumber}).");

            string message = shipping.Status == ShippingStatus.Shipped
                ? $"Посилку відправлено! Номер ТТН: {shipping.TrackingNumber}"
                : "Посилка прибула у відділення та готова до отримання!";

            return Ok(new
            {
                Message = message,
                ShippingDetail = MapShippingDetail(shipping)
            });
        }

        // POST: api/v1/orders/5/confirm-delivery
        // Підтвердження клієнтом отримання посилки ("Забрав") або відмови ("Не забрав")
        [HttpPost("{orderId}/confirm-delivery")]
        public async Task<IActionResult> ConfirmDelivery(int orderId, [FromBody] ConfirmDeliveryDto? dto = null)
        {
            if (!TryGetCurrentUserId(out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            dto ??= new ConfirmDeliveryDto { IsReceived = true };

            var order = await _context.Orders
                .Include(o => o.Items)
                .Include(o => o.ShippingDetail)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

            if (order == null)
                return NotFound(new { Message = "Замовлення не знайдено." });

            if (order.ShippingDetail == null)
                return BadRequest(new { Message = "У цього замовлення немає фізичної доставки." });

            var shipping = order.ShippingDetail;
            var targetStatus = dto.IsReceived ? ShippingStatus.Received : ShippingStatus.Declined;

            if (!ShippingHelper.CanTransition(shipping.Status, targetStatus))
            {
                return BadRequest(new { Message = "Підтвердити отримання або відмову можна лише після прибуття посилки у відділення." });
            }

            shipping.Status = targetStatus;
            shipping.CompletedAt = DateTime.UtcNow;

            // Якщо клієнт відмовився ("Не забрав") — повертаємо фізичний товар назад на склад
            if (!dto.IsReceived)
            {
                var physicalItemIds = order.Items
                    .Where(i => i.ProductType == "Physical")
                    .Select(i => i.ProductId)
                    .Distinct()
                    .ToList();

                if (physicalItemIds.Count > 0)
                {
                    var products = await _context.Products
                        .OfType<PhysicalGame>()
                        .Where(p => physicalItemIds.Contains(p.Id))
                        .ToListAsync();

                    foreach (var physical in products)
                    {
                        if (physical.StockQuantity.HasValue)
                        {
                            int returnedQty = order.Items.Where(i => i.ProductId == physical.Id).Sum(i => i.Quantity);
                            physical.StockQuantity += returnedQty;
                        }
                    }
                }
            }

            await _context.SaveChangesAsync();

            string auditAction = dto.IsReceived ? "ORDER_DELIVERY_RECEIVED" : "ORDER_DELIVERY_DECLINED";
            string auditText = dto.IsReceived
                ? $"Клієнт підтвердив отримання замовлення ID:{order.Id} (ТТН: {shipping.TrackingNumber})."
                : $"Клієнт не забрав / відмовився від замовлення ID:{order.Id} (ТТН: {shipping.TrackingNumber}). Товар повернуто на склад.";

            await _auditLog.LogActionAsync(userId, auditAction, auditText);

            return Ok(new
            {
                Message = dto.IsReceived
                    ? "Отримання замовлення підтверджено! Дякуємо за покупку."
                    : "Позначено як «Не забрав». Товар буде повернуто на склад.",
                ShippingDetail = MapShippingDetail(shipping)
            });
        }

        private bool TryGetCurrentUserId(out int userId)
        {
            string? claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(claim, out userId);
        }

        private static ShippingDetailResponseDto MapShippingDetail(ShippingDetail sd)
        {
            return new ShippingDetailResponseDto
            {
                Id = sd.Id,
                OrderId = sd.OrderId,
                RecipientName = sd.RecipientName,
                RecipientPhone = sd.RecipientPhone,
                City = sd.City,
                PostOfficeAddress = sd.PostOfficeAddress,
                ZipCode = sd.ZipCode,
                TrackingNumber = sd.TrackingNumber,
                Status = sd.Status,
                CreatedAt = sd.CreatedAt,
                ShippedAt = sd.ShippedAt,
                DeliveredAt = sd.DeliveredAt,
                CompletedAt = sd.CompletedAt
            };
        }
    }
}
