using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.Helpers;
using NovaGames.API.Services;
using NovaGames.Core.Entities;
using Stripe;
using System.Security.Claims;

namespace NovaGames.API.Controllers
{
    [Route("api/v1/[controller]")]
    [ApiController]
    [Authorize]
    public class CartController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLog;
        private readonly IConfiguration _config;
        private readonly ISubscriptionService _subscriptionService;

        public CartController(
            AppDbContext context,
            IAuditLogService auditLog,
            IConfiguration config,
            ISubscriptionService subscriptionService)
        {
            _context = context;
            _auditLog = auditLog;
            _config = config;
            _subscriptionService = subscriptionService;
        }

        // Отримуємо всі ID ігор у кошику поточного юзера
        [HttpGet("my-cart-ids")]
        public async Task<ActionResult<IEnumerable<int>>> GetMyCartItemIds()
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var gameIds = await _context.CartItems
                .Where(c => c.UserId == userId)
                .Select(c => c.ProductId)
                .ToListAsync();

            return Ok(gameIds);
        }

        // Додавання гри в кошик
        [HttpPost("{productId}")]
        public async Task<IActionResult> AddToCart(int productId)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
            if (product == null || !product.IsVisibleInStore())
                return BadRequest("Цей товар наразі недоступний для додавання в кошик.");

            // Перевіряємо, чи немає її вже там
            var existingItem = await _context.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);
            if (existingItem != null) return BadRequest("Гра вже у кошику.");

            // Якщо немає — додаємо новий запис у CartItems
            var cartItem = new CartItem
            {
                UserId = userId,
                ProductId = productId,
                Quantity = 1
            };

            _context.CartItems.Add(cartItem);
            await _context.SaveChangesAsync();
            await _auditLog.LogActionAsync(userId, "CART_ADD", $"Користувач додав товар ID:{productId} у кошик.");

            return Ok();
        }

        // Отримуємо всі ігри, які є в кошику поточного юзера (повні дані, а не тільки ID)
        [HttpGet("my-items")]
        public async Task<ActionResult<IEnumerable<Game>>> GetMyCartItems()
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            // 1. Спочатку дістаємо всі ID ігор, які є в кошику юзера
            var gameIds = await _context.CartItems
                .Where(c => c.UserId == userId)
                .Select(c => c.ProductId)
                .ToListAsync();

            // 2. Тепер дістаємо самі ігри напряму з таблиці Products
            var games = await _context.Products
                .Where(p => gameIds.Contains(p.Id))
                .ToListAsync();

            return Ok(games);
        }

        // Видалення гри з кошика
        [HttpDelete("{productId}")]
        public async Task<IActionResult> RemoveFromCart(int productId)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            var item = await _context.CartItems
                .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

            if (item == null) return NotFound();

            _context.CartItems.Remove(item);
            await _context.SaveChangesAsync();
            await _auditLog.LogActionAsync(userId, "CART_REMOVE", $"Користувач видалив товар ID:{productId} з кошика.");

            return Ok();
        }

        // Оформлення замовлення
        [HttpPost("checkout")]
        public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var user = await _context.Users.FindAsync(userId);
                if (user == null) return NotFound("Користувача не знайдено.");

                var cartItems = await _context.CartItems.Where(c => c.UserId == userId).ToListAsync();
                if (!cartItems.Any()) return BadRequest("Ваш кошик порожній.");

                var productIds = cartItems.Select(c => c.ProductId).ToList();
                var products = await _context.Products.Where(p => productIds.Contains(p.Id)).ToListAsync();

                var unavailableProduct = products.FirstOrDefault(p => !p.IsVisibleInStore());
                if (unavailableProduct != null)
                {
                    return BadRequest($"Товар «{unavailableProduct.Title}» наразі недоступний для покупки. Видаліть його з кошика.");
                }

                // Перевіряємо наявність на складі для фізичних товарів ДО списання коштів
                var physicalProducts = products.OfType<PhysicalGame>().ToList();
                foreach (var physical in physicalProducts)
                {
                    int requestedQty = cartItems.First(c => c.ProductId == physical.Id).Quantity;
                    if (physical.StockQuantity.HasValue && physical.StockQuantity.Value < requestedQty)
                    {
                        return BadRequest($"Товар «{physical.Title}» відсутній у потрібній кількості на складі.");
                    }
                }

                decimal totalAmount = products.Sum(p => p.FinalPrice);

                // ==========================================
                // СИСТЕМА ОПЛАТИ (STRIPE SANDBOX АБО ГАМАНЕЦЬ)
                // ==========================================
                // ==========================================
                // РЕАЛЬНА ІНТЕГРАЦІЯ ЗІ STRIPE (SANDBOX)
                // ==========================================
                string paymentStatus = "Paid_Wallet";

                if (request.PaymentMethod == "Wallet")
                {
                    if (user.WalletBalance < totalAmount)
                        return BadRequest("Недостатньо коштів на балансі гаманця.");

                    user.WalletBalance -= totalAmount;
                }
                else if (request.PaymentMethod == "Card")
                {
                    try
                    {
                        // 1. Ініціалізуємо клієнт Stripe з конфігу
                        StripeConfiguration.ApiKey = _config["Stripe:SecretKey"];

                        // 2. ОБХІД БЛОКУВАННЯ STRIPE: 
                        // Використовуємо вбудовані тестові токени Stripe замість сирих номерів карток
                        string stripeTokenId;

                        if (request.CardNumber.StartsWith("4242"))
                            stripeTokenId = "tok_visa"; // Успішна Visa
                        else if (request.CardNumber.StartsWith("5555"))
                            stripeTokenId = "tok_mastercard"; // Успішна MasterCard
                        else if (request.CardNumber.StartsWith("4000000000000002"))
                            stripeTokenId = "tok_chargeDeclined"; // Імітація відмови банку
                        else if (request.CardNumber.StartsWith("4000000000000004"))
                            stripeTokenId = "tok_chargeDeclinedInsufficientFunds"; // Недостатньо коштів
                        else
                            return BadRequest("Транзакцію відхилено. Використовуйте авторизовані тестові картки (наприклад, 4242...).");

                        // 3. Здійснюємо реальний платіж (Charge)
                        var chargeOptions = new ChargeCreateOptions
                        {
                            Amount = (long)(totalAmount * 100), // Stripe приймає суму ТІЛЬКИ в копійках/центах!
                            Currency = "uah",
                            Description = $"NovaGames: Order by {user.Email}",
                            Source = stripeTokenId, // Передаємо готовий безпечний токен!
                            Capture = true
                        };

                        var chargeService = new ChargeService();
                        var charge = await chargeService.CreateAsync(chargeOptions);

                        // Перевіряємо відповідь від серверів Stripe
                        if (charge.Status != "succeeded")
                        {
                            return BadRequest($"Банк відхилив транзакцію. Статус: {charge.Status}");
                        }

                        // Зберігаємо реальний ID транзакції зі Stripe у нашу базу
                        paymentStatus = $"Stripe_Txn_{charge.Id}";
                    }
                    catch (StripeException stripeEx)
                    {
                        return BadRequest($"Помилка платіжного шлюзу: {stripeEx.StripeError.Message}");
                    }
                }
                else
                {
                    return BadRequest("Невідомий метод оплати.");
                }

                // Створення запису замовлення
                var order = new Order
                {
                    UserId = userId,
                    TotalAmount = totalAmount,
                    PaymentMethod = request.PaymentMethod,
                    Status = paymentStatus,
                    OrderDate = DateTime.UtcNow
                };
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                var existingLibraryByProductId = await _context.UserLibraries
                    .Where(ul => ul.UserId == userId)
                    .ToDictionaryAsync(ul => ul.ProductId);

                var addedToLibraryIds = new List<int>();
                bool hasPhysicalItems = false;
                bool hasSubscriptions = false;
                var purchasedSubscriptions = new List<SubscriptionGame>();

                foreach (var item in cartItems)
                {
                    var product = products.First(p => p.Id == item.ProductId);
                    int qty = item.Quantity > 0 ? item.Quantity : 1;

                    _context.OrderItems.Add(new OrderItem
                    {
                        OrderId = order.Id,
                        ProductId = product.Id,
                        ProductTitle = product.Title,
                        ProductType = ShippingHelper.GetProductTypeLabel(product),
                        PriceAtPurchase = product.FinalPrice,
                        Quantity = qty
                    });

                    if (product is DigitalGame)
                    {
                        if (!existingLibraryByProductId.TryGetValue(product.Id, out var existingEntry))
                        {
                            var newEntry = new UserLibrary
                            {
                                UserId = userId,
                                ProductId = product.Id,
                                AcquiredAt = DateTime.UtcNow,
                                Category = "Без категорії",
                                AcquiredViaSubscription = false,
                                SourceSubscriptionId = null
                            };
                            _context.UserLibraries.Add(newEntry);
                            existingLibraryByProductId[product.Id] = newEntry;
                            addedToLibraryIds.Add(product.Id);
                        }
                        else if (existingEntry.AcquiredViaSubscription)
                        {
                            // Користувач купив назавжди гру, у яку раніше грав за підпискою
                            existingEntry.AcquiredViaSubscription = false;
                            existingEntry.SourceSubscriptionId = null;
                            addedToLibraryIds.Add(product.Id);
                        }
                    }
                    else if (product is PhysicalGame physical)
                    {
                        hasPhysicalItems = true;
                        if (physical.StockQuantity.HasValue)
                        {
                            physical.StockQuantity = Math.Max(0, physical.StockQuantity.Value - qty);
                        }
                    }
                    else if (product is SubscriptionGame subGame)
                    {
                        hasSubscriptions = true;
                        purchasedSubscriptions.Add(subGame);
                    }
                }

                // Зберігаємо цифрові покупки перед активацією підписок, щоб підписка бачила вже куплені назавжди ігри
                await _context.SaveChangesAsync();

                foreach (var subGame in purchasedSubscriptions)
                {
                    var (_, unlockedGameIds) = await _subscriptionService.ActivateOrExtendSubscriptionAsync(
                        userId,
                        subGame,
                        request.PaymentMethod,
                        paymentStatus);

                    foreach (int unlockedId in unlockedGameIds)
                    {
                        if (!addedToLibraryIds.Contains(unlockedId))
                            addedToLibraryIds.Add(unlockedId);
                    }
                }

                // Автоматичне створення логістичного запису для замовлень із фізичним мерчем
                ShippingDetail? shippingDetail = null;
                if (hasPhysicalItems)
                {
                    string recipientName = !string.IsNullOrWhiteSpace(request.RecipientName)
                        ? request.RecipientName.Trim()
                        : (!string.IsNullOrWhiteSpace(user.RecipientName) ? user.RecipientName : user.Username);

                    string recipientPhone = !string.IsNullOrWhiteSpace(request.RecipientPhone)
                        ? request.RecipientPhone.Trim()
                        : (user.DeliveryPhone ?? string.Empty);

                    string city = !string.IsNullOrWhiteSpace(request.City)
                        ? request.City.Trim()
                        : (user.DeliveryCity ?? string.Empty);

                    string postOffice = !string.IsNullOrWhiteSpace(request.PostOfficeAddress)
                        ? request.PostOfficeAddress.Trim()
                        : (user.DeliveryPostOffice ?? string.Empty);

                    string? zipCode = !string.IsNullOrWhiteSpace(request.ZipCode)
                        ? request.ZipCode.Trim()
                        : user.DeliveryZipCode;

                    bool hasAddress = ShippingHelper.IsCompleteAddress(city, postOffice, recipientPhone);

                    shippingDetail = new ShippingDetail
                    {
                        OrderId = order.Id,
                        RecipientName = recipientName,
                        RecipientPhone = recipientPhone,
                        City = city,
                        PostOfficeAddress = postOffice,
                        ZipCode = zipCode,
                        Status = hasAddress ? ShippingStatus.Processing : ShippingStatus.AwaitingAddress,
                        TrackingNumber = hasAddress ? ShippingHelper.GenerateTrackingNumber(order.Id) : string.Empty,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.ShippingDetails.Add(shippingDetail);
                }

                _context.CartItems.RemoveRange(cartItems);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                await _auditLog.LogActionAsync(userId, "CHECKOUT_SUCCESS",
                    $"Замовлення ID:{order.Id} сплачено через {request.PaymentMethod}. Додано ігор у бібліотеку: {addedToLibraryIds.Count}, мерч: {hasPhysicalItems}, підписки: {hasSubscriptions}.");

                return Ok(new
                {
                    OrderId = order.Id,
                    NewBalance = user.WalletBalance,
                    AddedToLibraryIds = addedToLibraryIds,
                    HasPhysicalItems = hasPhysicalItems,
                    HasSubscriptions = hasSubscriptions,
                    TrackingNumber = shippingDetail?.TrackingNumber,
                    ShippingStatus = shippingDetail?.Status.ToString()
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, $"Помилка при оформленні замовлення: {ex.Message}");
            }
        }
    }
}