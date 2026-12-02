using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.DTOs;
using NovaGames.API.Services;
using NovaGames.Core.Entities;
using Stripe;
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
    public class SubscriptionsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ISubscriptionService _subscriptionService;
        private readonly IAuditLogService _auditLog;
        private readonly IConfiguration _config;

        public SubscriptionsController(
            AppDbContext context,
            ISubscriptionService subscriptionService,
            IAuditLogService auditLog,
            IConfiguration config)
        {
            _context = context;
            _subscriptionService = subscriptionService;
            _auditLog = auditLog;
            _config = config;
        }

        // GET: api/v1/subscriptions/plans/16/games
        // Повертає список ігор, що входять до тарифу підписки (для відображення на сторінці підписки в магазині)
        [HttpGet("plans/{productId}/games")]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<SubscriptionPoolGameDto>>> GetPlanIncludedGames(int productId)
        {
            var plan = await _context.Products
                .AsNoTracking()
                .OfType<SubscriptionGame>()
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (plan == null)
                return NotFound(new { Message = "Тариф підписки не знайдено." });

            var pool = await _subscriptionService.GetPoolGamesForSubscriptionAsync(plan);
            string baseUrl = $"{Request.Scheme}://{Request.Host}";

            var result = pool.Select(g =>
            {
                string rawImg = g.Media?.CoverUrl ?? string.Empty;
                string fullImg = string.IsNullOrWhiteSpace(rawImg)
                    ? string.Empty
                    : rawImg.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                        ? rawImg
                        : $"{baseUrl}/{rawImg.TrimStart('/')}";

                return new SubscriptionPoolGameDto
                {
                    ProductId = g.Id,
                    Title = g.Title,
                    ImagePath = fullImg,
                    AverageRating = g.AverageRating
                };
            }).ToList();

            return Ok(result);
        }

        // GET: api/v1/subscriptions/my
        // Повертає всі підписки поточного користувача з пулом ігор
        [HttpGet("my")]
        public async Task<ActionResult<IEnumerable<UserSubscriptionResponseDto>>> GetMySubscriptions()
        {
            if (!TryGetCurrentUserId(out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var now = DateTime.UtcNow;
            var userSubs = await _context.UserSubscriptions
                .AsNoTracking()
                .Where(us => us.UserId == userId)
                .OrderByDescending(us => us.IsActive)
                .ThenByDescending(us => us.EndDate)
                .ToListAsync();

            if (userSubs.Count == 0)
                return Ok(new List<UserSubscriptionResponseDto>());

            var productIds = userSubs.Select(s => s.ProductId).Distinct().ToList();
            var subProducts = await _context.Products
                .AsNoTracking()
                .OfType<SubscriptionGame>()
                .Where(p => productIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            string baseUrl = $"{Request.Scheme}://{Request.Host}";
            var result = new List<UserSubscriptionResponseDto>();

            foreach (var sub in userSubs)
            {
                subProducts.TryGetValue(sub.ProductId, out var plan);

                string coverUrl = string.Empty;
                if (!string.IsNullOrWhiteSpace(plan?.Media?.CoverUrl))
                {
                    coverUrl = plan.Media.CoverUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                        ? plan.Media.CoverUrl
                        : $"{baseUrl}/{plan.Media.CoverUrl.TrimStart('/')}";
                }

                var includedGames = new List<SubscriptionPoolGameDto>();
                if (plan != null)
                {
                    var pool = await _subscriptionService.GetPoolGamesForSubscriptionAsync(plan);
                    includedGames = pool.Select(g =>
                    {
                        string rawImg = g.Media?.CoverUrl ?? string.Empty;
                        string fullImg = string.IsNullOrWhiteSpace(rawImg)
                            ? string.Empty
                            : rawImg.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                                ? rawImg
                                : $"{baseUrl}/{rawImg.TrimStart('/')}";

                        return new SubscriptionPoolGameDto
                        {
                            ProductId = g.Id,
                            Title = g.Title,
                            ImagePath = fullImg,
                            AverageRating = g.AverageRating
                        };
                    }).ToList();
                }

                result.Add(new UserSubscriptionResponseDto
                {
                    Id = sub.Id,
                    ProductId = sub.ProductId,
                    PlanTitle = plan?.Title ?? $"Підписка #{sub.ProductId}",
                    PlanCoverUrl = coverUrl,
                    Price = plan?.FinalPrice ?? 0m,
                    DurationMonths = plan?.DurationMonths ?? 1,
                    IncludesAllDigitalGames = plan?.IncludesAllDigitalGames ?? false,
                    StartDate = sub.StartDate,
                    EndDate = sub.EndDate,
                    IsActive = sub.IsActive,
                    IsCurrentlyActive = sub.IsActiveAt(now),
                    AutoRenew = sub.AutoRenew,
                    DaysRemaining = sub.GetDaysRemaining(now),
                    PaymentMethod = sub.PaymentMethod,
                    LastPaymentStatus = sub.LastPaymentStatus,
                    CancelledAt = sub.CancelledAt,
                    IncludedGames = includedGames
                });
            }

            return Ok(result);
        }

        // POST: api/v1/subscriptions/5/toggle-autorenew
        // Увімкнення або вимкнення автоматичного подовження підписки
        [HttpPost("{id}/toggle-autorenew")]
        public async Task<IActionResult> ToggleAutoRenew(int id)
        {
            if (!TryGetCurrentUserId(out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var sub = await _context.UserSubscriptions
                .FirstOrDefaultAsync(us => us.Id == id && us.UserId == userId);

            if (sub == null)
                return NotFound(new { Message = "Підписку не знайдено." });

            sub.AutoRenew = !sub.AutoRenew;
            sub.CancelledAt = sub.AutoRenew ? null : DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "SUBSCRIPTION_AUTORENEW_TOGGLED",
                $"Користувач {(sub.AutoRenew ? "увімкнув" : "вимкнув")} автоподовження для підписки ID:{sub.Id}.");

            return Ok(new
            {
                Message = sub.AutoRenew
                    ? "Автоматичне подовження увімкнено."
                    : "Автоматичне подовження вимкнено. Доступ зберігатиметься до кінця оплаченого періоду.",
                AutoRenew = sub.AutoRenew
            });
        }

        // POST: api/v1/subscriptions/5/renew-now
        // Ручне поновлення або продовження підписки через Stripe Sandbox або Гаманець
        [HttpPost("{id}/renew-now")]
        public async Task<IActionResult> RenewNow(int id, [FromBody] RenewSubscriptionDto dto)
        {
            if (!TryGetCurrentUserId(out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var sub = await _context.UserSubscriptions
                    .FirstOrDefaultAsync(us => us.Id == id && us.UserId == userId);

                if (sub == null)
                    return NotFound(new { Message = "Підписку не знайдено." });

                var plan = await _context.Products
                    .OfType<SubscriptionGame>()
                    .FirstOrDefaultAsync(p => p.Id == sub.ProductId);

                if (plan == null)
                    return NotFound(new { Message = "Тарифний план більше недоступний у каталозі." });

                var user = await _context.Users.FindAsync(userId);
                if (user == null)
                    return Unauthorized();

                decimal amount = plan.FinalPrice;
                string paymentStatus;

                if (dto.PaymentMethod.Equals("Wallet", StringComparison.OrdinalIgnoreCase))
                {
                    if (user.WalletBalance < amount)
                        return BadRequest(new { Message = $"Недостатньо коштів на балансі гаманця (потрібно {amount:N2} ₴)." });

                    user.WalletBalance -= amount;
                    paymentStatus = "Renew_Wallet";
                }
                else if (dto.PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        string cleanCard = (dto.CardNumber ?? string.Empty).Replace(" ", "");
                        string stripeTokenId;

                        if (cleanCard.StartsWith("4242"))
                            stripeTokenId = "tok_visa";
                        else if (cleanCard.StartsWith("5555"))
                            stripeTokenId = "tok_mastercard";
                        else if (cleanCard.StartsWith("4000000000000002"))
                            stripeTokenId = "tok_chargeDeclined";
                        else if (cleanCard.StartsWith("4000000000000004"))
                            stripeTokenId = "tok_chargeDeclinedInsufficientFunds";
                        else
                            return BadRequest(new { Message = "Використовуйте тестову картку Stripe (наприклад, 4242 4242 4242 4242)." });

                        StripeConfiguration.ApiKey = _config["Stripe:SecretKey"];
                        var chargeService = new ChargeService();
                        var charge = await chargeService.CreateAsync(new ChargeCreateOptions
                        {
                            Amount = (long)(amount * 100),
                            Currency = "uah",
                            Description = $"NovaGames Renewal: {plan.Title} ({user.Username})",
                            Source = stripeTokenId,
                            Capture = true
                        });

                        if (charge.Status != "succeeded")
                            return BadRequest(new { Message = $"Банк відхилив платіж ({charge.Status})." });

                        paymentStatus = $"Renew_Stripe_{charge.Id}";
                    }
                    catch (StripeException stripeEx)
                    {
                        return BadRequest(new { Message = $"Помилка Stripe: {stripeEx.StripeError.Message}" });
                    }
                }
                else
                {
                    return BadRequest(new { Message = "Невідомий метод оплати." });
                }

                // Створюємо запис замовлення в історії покупок
                var order = new Order
                {
                    UserId = userId,
                    OrderDate = DateTime.UtcNow,
                    PaymentMethod = dto.PaymentMethod,
                    Status = paymentStatus,
                    TotalAmount = amount
                };
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                _context.OrderItems.Add(new OrderItem
                {
                    OrderId = order.Id,
                    ProductId = plan.Id,
                    ProductTitle = $"{plan.Title} (Подовження)",
                    ProductType = "Subscription",
                    PriceAtPurchase = amount,
                    Quantity = 1
                });

                var (updatedSub, addedIds) = await _subscriptionService.ActivateOrExtendSubscriptionAsync(
                    userId,
                    plan,
                    dto.PaymentMethod,
                    paymentStatus,
                    enableAutoRenew: dto.EnableAutoRenew);

                await transaction.CommitAsync();

                await _auditLog.LogActionAsync(userId, "SUBSCRIPTION_RENEWED",
                    $"Підписку «{plan.Title}» (ID:{updatedSub.Id}) поновлено через {dto.PaymentMethod} до {updatedSub.EndDate:dd.MM.yyyy}.");

                return Ok(new
                {
                    Message = $"Підписку «{plan.Title}» успішно подовжено до {updatedSub.EndDate.ToLocalTime():dd.MM.yyyy}!",
                    NewBalance = user.WalletBalance,
                    EndDate = updatedSub.EndDate,
                    AddedLibraryGameIds = addedIds
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { Message = $"Помилка подовження підписки: {ex.Message}" });
            }
        }

        // POST: api/v1/subscriptions/5/simulate-expire
        // Демонстраційна симуляція завершення терміну підписки (перевіряє автосписання Stripe/Wallet або блокування ігор)
        [HttpPost("{id}/simulate-expire")]
        public async Task<IActionResult> SimulateExpiration(int id)
        {
            if (!TryGetCurrentUserId(out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var sub = await _context.UserSubscriptions
                .FirstOrDefaultAsync(us => us.Id == id && us.UserId == userId);

            if (sub == null)
                return NotFound(new { Message = "Підписку не знайдено." });

            if (!sub.IsActive)
                return BadRequest(new { Message = "Ця підписка вже неактивна." });

            // Переводимо дату завершення в минуле і запускаємо штатний цикл обробки
            sub.EndDate = DateTime.UtcNow.AddMinutes(-1);
            var result = await _subscriptionService.ProcessSingleExpiredSubscriptionAsync(sub, forceExpireNow: true);

            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);

            return Ok(new
            {
                result.Renewed,
                result.Expired,
                result.Message,
                result.NewEndDate,
                result.PaymentStatus,
                NewBalance = user?.WalletBalance
            });
        }

        // PUT: api/v1/subscriptions/catalog/10/games
        // Налаштування пулу ігор підписки (тільки для Admin / SuperAdmin)
        [HttpPut("catalog/{subscriptionProductId}/games")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> UpdateSubscriptionCatalog(int subscriptionProductId, [FromBody] UpdateSubscriptionCatalogDto dto)
        {
            var plan = await _context.Products
                .OfType<SubscriptionGame>()
                .FirstOrDefaultAsync(p => p.Id == subscriptionProductId);

            if (plan == null)
                return NotFound(new { Message = "Підписку в каталозі не знайдено." });

            plan.IncludesAllDigitalGames = dto.IncludesAllDigitalGames;

            var existingLinks = await _context.SubscriptionCatalogGames
                .Where(sc => sc.SubscriptionProductId == subscriptionProductId)
                .ToListAsync();

            _context.SubscriptionCatalogGames.RemoveRange(existingLinks);

            if (dto.IncludedGameIds != null && dto.IncludedGameIds.Count > 0)
            {
                var validDigitalIds = await _context.Products
                    .OfType<DigitalGame>()
                    .Where(g => dto.IncludedGameIds.Contains(g.Id))
                    .Select(g => g.Id)
                    .ToListAsync();

                foreach (int gameId in validDigitalIds.Distinct())
                {
                    _context.SubscriptionCatalogGames.Add(new SubscriptionCatalogGame
                    {
                        SubscriptionProductId = subscriptionProductId,
                        IncludedGameId = gameId
                    });
                }
            }

            await _context.SaveChangesAsync();

            if (TryGetCurrentUserId(out int adminId))
            {
                await _auditLog.LogActionAsync(adminId, "SUBSCRIPTION_CATALOG_UPDATED",
                    $"Оновлено пул ігор для підписки «{plan.Title}» (IncludesAll={plan.IncludesAllDigitalGames}, ігор вручну={dto.IncludedGameIds?.Count ?? 0}).");
            }

            return Ok(new { Message = "Пул ігор підписки оновлено." });
        }

        private bool TryGetCurrentUserId(out int userId)
        {
            string? claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(claim, out userId);
        }
    }
}
