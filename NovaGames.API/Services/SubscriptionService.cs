using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.DTOs;
using NovaGames.Core.Entities;
using Stripe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace NovaGames.API.Services
{
    /// <summary>
    /// Бізнес-логіка підписок Nova Pass: активація, синхронізація пулу ігор у бібліотеці,
    /// автоподовження через Stripe Sandbox / гаманець та деактивація прострочених тарифів.
    /// </summary>
    public class SubscriptionService : ISubscriptionService
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLog;
        private readonly IConfiguration _config;

        public SubscriptionService(AppDbContext context, IAuditLogService auditLog, IConfiguration config)
        {
            _context = context;
            _auditLog = auditLog;
            _config = config;
        }

        public async Task<List<DigitalGame>> GetPoolGamesForSubscriptionAsync(SubscriptionGame subGame)
        {
            var explicitGameIds = await _context.SubscriptionCatalogGames
                .Where(sc => sc.SubscriptionProductId == subGame.Id)
                .Select(sc => sc.IncludedGameId)
                .ToListAsync();

            if (explicitGameIds.Count > 0)
            {
                return await _context.Products
                    .OfType<DigitalGame>()
                    .Where(g => g.IsPublished && explicitGameIds.Contains(g.Id))
                    .OrderBy(g => g.Title)
                    .ToListAsync();
            }

            if (subGame.IncludesAllDigitalGames)
            {
                return await _context.Products
                    .OfType<DigitalGame>()
                    .Where(g => g.IsPublished)
                    .OrderBy(g => g.Title)
                    .ToListAsync();
            }

            return new List<DigitalGame>();
        }

        public async Task<HashSet<int>> GetActiveCoveredGameIdsAsync(int userId, DateTime? utcNow = null)
        {
            var now = utcNow ?? DateTime.UtcNow;

            var activeSubs = await _context.UserSubscriptions
                .AsNoTracking()
                .Where(us => us.UserId == userId && us.IsActive && us.EndDate > now)
                .ToListAsync();

            var coveredIds = new HashSet<int>();
            if (activeSubs.Count == 0) return coveredIds;

            var subProductIds = activeSubs.Select(s => s.ProductId).Distinct().ToList();
            var subProducts = await _context.Products
                .AsNoTracking()
                .OfType<SubscriptionGame>()
                .Where(p => subProductIds.Contains(p.Id))
                .ToListAsync();

            foreach (var subProduct in subProducts)
            {
                var poolGames = await GetPoolGamesForSubscriptionAsync(subProduct);
                foreach (var game in poolGames)
                {
                    coveredIds.Add(game.Id);
                }
            }

            return coveredIds;
        }

        public async Task<(UserSubscription Subscription, List<int> AddedLibraryGameIds)> ActivateOrExtendSubscriptionAsync(
            int userId,
            SubscriptionGame subGame,
            string paymentMethod,
            string paymentStatus,
            bool? enableAutoRenew = null,
            DateTime? utcNow = null)
        {
            var now = utcNow ?? DateTime.UtcNow;
            int months = subGame.DurationMonths > 0 ? subGame.DurationMonths : 1;

            var existingSub = await _context.UserSubscriptions
                .Where(us => us.UserId == userId && us.ProductId == subGame.Id)
                .OrderByDescending(us => us.EndDate)
                .FirstOrDefaultAsync();

            UserSubscription subscription;
            if (existingSub != null && existingSub.IsActive && existingSub.EndDate > now)
            {
                // Продовжуємо активну підписку від поточної дати завершення
                existingSub.EndDate = existingSub.EndDate.AddMonths(months);
                existingSub.PaymentMethod = paymentMethod;
                existingSub.LastPaymentStatus = paymentStatus;
                existingSub.CancelledAt = null;
                if (enableAutoRenew.HasValue)
                    existingSub.AutoRenew = enableAutoRenew.Value;

                subscription = existingSub;
            }
            else if (existingSub != null)
            {
                // Поновлюємо раніше завершену підписку
                existingSub.StartDate = now;
                existingSub.EndDate = now.AddMonths(months);
                existingSub.IsActive = true;
                existingSub.AutoRenew = enableAutoRenew ?? subGame.IsAutoRenew;
                existingSub.PaymentMethod = paymentMethod;
                existingSub.LastPaymentStatus = paymentStatus;
                existingSub.CancelledAt = null;

                subscription = existingSub;
            }
            else
            {
                // Створюємо нову підписку
                subscription = new UserSubscription
                {
                    UserId = userId,
                    ProductId = subGame.Id,
                    StartDate = now,
                    EndDate = now.AddMonths(months),
                    IsActive = true,
                    AutoRenew = enableAutoRenew ?? subGame.IsAutoRenew,
                    PaymentMethod = paymentMethod,
                    LastPaymentStatus = paymentStatus,
                    CancelledAt = null
                };
                _context.UserSubscriptions.Add(subscription);
                await _context.SaveChangesAsync(); // Потрібен subscription.Id для SourceSubscriptionId
            }

            // Синхронізуємо ігри пулу в бібліотеку користувача (не чіпаємо куплені назавжди!)
            var poolGames = await GetPoolGamesForSubscriptionAsync(subGame);
            var existingLibrary = await _context.UserLibraries
                .Where(ul => ul.UserId == userId)
                .ToDictionaryAsync(ul => ul.ProductId);

            var addedIds = new List<int>();
            foreach (var game in poolGames)
            {
                if (!existingLibrary.TryGetValue(game.Id, out var existingEntry))
                {
                    _context.UserLibraries.Add(new UserLibrary
                    {
                        UserId = userId,
                        ProductId = game.Id,
                        AcquiredAt = now,
                        Category = "Nova Pass",
                        AcquiredViaSubscription = true,
                        SourceSubscriptionId = subscription.Id
                    });
                    addedIds.Add(game.Id);
                }
                else if (existingEntry.AcquiredViaSubscription)
                {
                    // Оновлюємо прив'язку до активної підписки, якщо раніше гра була по підписці
                    existingEntry.SourceSubscriptionId = subscription.Id;
                }
            }

            await _context.SaveChangesAsync();
            return (subscription, addedIds);
        }

        public async Task<SubscriptionRenewalResult> ProcessSingleExpiredSubscriptionAsync(
            UserSubscription subscription,
            bool forceExpireNow = false)
        {
            var now = DateTime.UtcNow;

            if (!forceExpireNow && subscription.EndDate > now)
            {
                return new SubscriptionRenewalResult
                {
                    Renewed = false,
                    Expired = false,
                    Message = "Підписка ще активна.",
                    NewEndDate = subscription.EndDate,
                    PaymentStatus = subscription.LastPaymentStatus
                };
            }

            var subGame = await _context.Products
                .OfType<SubscriptionGame>()
                .FirstOrDefaultAsync(p => p.Id == subscription.ProductId);

            var user = await _context.Users.FindAsync(subscription.UserId);

            // Якщо автоподовження вимкнено або тариф/користувач видалені — деактивуємо підписку
            if (!subscription.AutoRenew || subGame == null || user == null)
            {
                subscription.IsActive = false;
                subscription.LastPaymentStatus = "Expired";
                await _context.SaveChangesAsync();

                await _auditLog.LogActionAsync(subscription.UserId, "SUBSCRIPTION_EXPIRED",
                    $"Термін дії підписки ID:{subscription.Id} ({subGame?.Title ?? subscription.ProductId.ToString()}) завершився. Автоподовження вимкнено.");

                return new SubscriptionRenewalResult
                {
                    Renewed = false,
                    Expired = true,
                    Message = "Термін дії підписки завершився. Ігри за підпискою тимчасово заблоковано до поновлення.",
                    NewEndDate = subscription.EndDate,
                    PaymentStatus = "Expired"
                };
            }

            // Спроба автоматичного списання коштів
            decimal amount = subGame.FinalPrice;
            int months = subGame.DurationMonths > 0 ? subGame.DurationMonths : 1;
            string paymentStatus;

            if (subscription.PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string? secretKey = _config["Stripe:SecretKey"];
                    if (string.IsNullOrWhiteSpace(secretKey))
                    {
                        throw new InvalidOperationException("Stripe SecretKey не налаштовано.");
                    }

                    StripeConfiguration.ApiKey = secretKey;
                    var chargeService = new ChargeService();
                    var charge = await chargeService.CreateAsync(new ChargeCreateOptions
                    {
                        Amount = (long)(amount * 100),
                        Currency = "uah",
                        Description = $"NovaGames Auto-Renewal: {subGame.Title} ({user.Username})",
                        Source = "tok_visa",
                        Capture = true
                    });

                    if (charge.Status != "succeeded")
                    {
                        subscription.IsActive = false;
                        subscription.LastPaymentStatus = $"RenewalFailed_Stripe_{charge.Status}";
                        await _context.SaveChangesAsync();

                        await _auditLog.LogActionAsync(user.Id, "SUBSCRIPTION_RENEWAL_FAILED",
                            $"Автосписання Stripe для підписки ID:{subscription.Id} відхилено ({charge.Status}).");

                        return new SubscriptionRenewalResult
                        {
                            Renewed = false,
                            Expired = true,
                            Message = $"Автоматичне списання Stripe відхилено ({charge.Status}). Підписку деактивовано.",
                            PaymentStatus = subscription.LastPaymentStatus
                        };
                    }

                    paymentStatus = $"AutoRenew_Stripe_{charge.Id}";
                }
                catch (Exception ex)
                {
                    subscription.IsActive = false;
                    subscription.LastPaymentStatus = "RenewalFailed_StripeError";
                    await _context.SaveChangesAsync();

                    await _auditLog.LogActionAsync(user.Id, "SUBSCRIPTION_RENEWAL_FAILED",
                        $"Помилка автосписання Stripe для підписки ID:{subscription.Id}: {ex.Message}");

                    return new SubscriptionRenewalResult
                    {
                        Renewed = false,
                        Expired = true,
                        Message = $"Помилка платіжного шлюзу Stripe під час автоподовження: {ex.Message}",
                        PaymentStatus = subscription.LastPaymentStatus
                    };
                }
            }
            else
            {
                // Автосписання з внутрішнього гаманця
                if (user.WalletBalance < amount)
                {
                    subscription.IsActive = false;
                    subscription.LastPaymentStatus = "RenewalFailed_InsufficientFunds";
                    await _context.SaveChangesAsync();

                    await _auditLog.LogActionAsync(user.Id, "SUBSCRIPTION_RENEWAL_FAILED",
                        $"Недостатньо коштів на гаманці для автоподовження підписки ID:{subscription.Id} (потрібно {amount:N2} ₴, є {user.WalletBalance:N2} ₴).");

                    return new SubscriptionRenewalResult
                    {
                        Renewed = false,
                        Expired = true,
                        Message = $"Недостатньо коштів на гаманці ({user.WalletBalance:N2} ₴ з {amount:N2} ₴). Підписку призупинено.",
                        PaymentStatus = subscription.LastPaymentStatus
                    };
                }

                user.WalletBalance -= amount;
                paymentStatus = "AutoRenew_Wallet";
            }

            // Успішне автоподовження: створюємо запис замовлення та продовжуємо EndDate
            var renewalOrder = new Order
            {
                UserId = user.Id,
                OrderDate = now,
                PaymentMethod = subscription.PaymentMethod,
                Status = paymentStatus,
                TotalAmount = amount
            };
            _context.Orders.Add(renewalOrder);
            await _context.SaveChangesAsync();

            _context.OrderItems.Add(new OrderItem
            {
                OrderId = renewalOrder.Id,
                ProductId = subGame.Id,
                ProductTitle = $"{subGame.Title} (Автоподовження)",
                ProductType = "Subscription",
                PriceAtPurchase = amount,
                Quantity = 1
            });

            subscription.StartDate = now;
            subscription.EndDate = now.AddMonths(months);
            subscription.IsActive = true;
            subscription.LastPaymentStatus = paymentStatus;
            subscription.CancelledAt = null;

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(user.Id, "SUBSCRIPTION_AUTORENEWED",
                $"Підписку «{subGame.Title}» (ID:{subscription.Id}) автоматично подовжено до {subscription.EndDate:dd.MM.yyyy} ({paymentStatus}).");

            return new SubscriptionRenewalResult
            {
                Renewed = true,
                Expired = false,
                Message = $"Підписку автоматично подовжено до {subscription.EndDate.ToLocalTime():dd.MM.yyyy} ({(subscription.PaymentMethod == "Card" ? "Stripe" : "Гаманець")})!",
                NewEndDate = subscription.EndDate,
                PaymentStatus = paymentStatus
            };
        }

        public async Task<int> ProcessAllExpiredSubscriptionsAsync(CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;
            var expiredSubs = await _context.UserSubscriptions
                .Where(us => us.IsActive && us.EndDate <= now)
                .ToListAsync(cancellationToken);

            int processed = 0;
            foreach (var sub in expiredSubs)
            {
                if (cancellationToken.IsCancellationRequested) break;
                await ProcessSingleExpiredSubscriptionAsync(sub);
                processed++;
            }

            return processed;
        }
    }
}
