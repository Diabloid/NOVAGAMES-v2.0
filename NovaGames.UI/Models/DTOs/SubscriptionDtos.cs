using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NovaGames.UI.Models.DTOs
{
    public class SubscriptionPoolGameDto
    {
        public int ProductId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public double AverageRating { get; set; }

        [JsonIgnore]
        public string? DisplayImagePath => string.IsNullOrWhiteSpace(ImagePath) ? null : ImagePath;
    }

    public class UserSubscriptionResponseDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string PlanTitle { get; set; } = string.Empty;
        public string PlanCoverUrl { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int DurationMonths { get; set; }
        public bool IncludesAllDigitalGames { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsActive { get; set; }
        public bool IsCurrentlyActive { get; set; }
        public bool AutoRenew { get; set; }
        public int DaysRemaining { get; set; }

        public string PaymentMethod { get; set; } = "Wallet";
        public string LastPaymentStatus { get; set; } = string.Empty;
        public DateTime? CancelledAt { get; set; }

        public List<SubscriptionPoolGameDto> IncludedGames { get; set; } = new();

        [JsonIgnore]
        public string? DisplayPlanCoverUrl => string.IsNullOrWhiteSpace(PlanCoverUrl) ? null : PlanCoverUrl;

        [JsonIgnore]
        public DateTime StartDateLocal => StartDate.Kind == DateTimeKind.Utc ? StartDate.ToLocalTime() : StartDate;

        [JsonIgnore]
        public DateTime EndDateLocal => EndDate.Kind == DateTimeKind.Utc ? EndDate.ToLocalTime() : EndDate;

        [JsonIgnore]
        public string StatusBadgeText => !IsCurrentlyActive
            ? "Неактивна"
            : AutoRenew
                ? "Активна"
                : "Скасована (діє до кінця періоду)";

        [JsonIgnore]
        public string StatusColorHex => !IsCurrentlyActive
            ? "#FF5555"
            : AutoRenew
                ? "#00D26A"
                : "#FFB900";

        [JsonIgnore]
        public string PaymentMethodLabel => PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase)
            ? "Банківська картка (Stripe)"
            : "Гаманець NovaGames";

        [JsonIgnore]
        public string AutoRenewButtonText => AutoRenew
            ? "Вимкнути автоподовження"
            : "Увімкнути автоподовження";

        [JsonIgnore]
        public string DaysRemainingLabel => IsCurrentlyActive
            ? $"Залишилось: {DaysRemaining} дн. (до {EndDateLocal:dd.MM.yyyy})"
            : $"Завершилась {EndDateLocal:dd.MM.yyyy}";

        [JsonIgnore]
        public string PeriodLabel => $"{StartDateLocal:dd.MM.yyyy} — {EndDateLocal:dd.MM.yyyy}";

        [JsonIgnore]
        public string DurationLabel => DurationMonths == 1 ? "1 міс." : $"{DurationMonths} міс.";

        [JsonIgnore]
        public string CatalogScopeLabel => IncludesAllDigitalGames ? "Весь цифровий каталог" : "Вибраний пул ігор";

        [JsonIgnore]
        public string AutoRenewStatusLabel => AutoRenew ? "Увімкнено" : "Вимкнено";

        [JsonIgnore]
        public string AutoRenewStatusColorHex => AutoRenew ? "#00D26A" : "#888888";

        [JsonIgnore]
        public bool CanToggleAutoRenew => IsCurrentlyActive;

        [JsonIgnore]
        public bool CanSimulateExpire => IsCurrentlyActive;

        [JsonIgnore]
        public string RenewButtonText => IsCurrentlyActive ? "Подовжити завчасно" : "Поновити підписку";

        [JsonIgnore]
        public bool HasIncludedGames => IncludedGames != null && IncludedGames.Count > 0;

        [JsonIgnore]
        public string IncludedGamesHeader => $"ІГРИ В ПІДПИСЦІ ({IncludedGames?.Count ?? 0})";

        [JsonIgnore]
        public string LastPaymentStatusLabel
        {
            get
            {
                if (string.IsNullOrWhiteSpace(LastPaymentStatus))
                    return "Оплачено";

                string code = LastPaymentStatus.Trim();

                if (code.Equals("Expired", StringComparison.OrdinalIgnoreCase))
                    return "Термін дії завершився";
                if (code.Equals("Paid_Wallet", StringComparison.OrdinalIgnoreCase))
                    return "Оплачено з гаманця";
                if (code.StartsWith("Stripe_Txn_", StringComparison.OrdinalIgnoreCase))
                    return "Оплачено карткою";
                if (code.Equals("Renew_Wallet", StringComparison.OrdinalIgnoreCase))
                    return "Поновлено з гаманця";
                if (code.StartsWith("Renew_Stripe_", StringComparison.OrdinalIgnoreCase))
                    return "Поновлено карткою";
                if (code.Equals("AutoRenew_Wallet", StringComparison.OrdinalIgnoreCase))
                    return "Автоподовжено з гаманця";
                if (code.StartsWith("AutoRenew_Stripe_", StringComparison.OrdinalIgnoreCase))
                    return "Автоподовжено карткою";
                if (code.Equals("RenewalFailed_InsufficientFunds", StringComparison.OrdinalIgnoreCase))
                    return "Недостатньо коштів на балансі";
                if (code.StartsWith("RenewalFailed_Stripe", StringComparison.OrdinalIgnoreCase))
                    return "Не вдалося списати з картки";
                if (code.Equals("Paid", StringComparison.OrdinalIgnoreCase) ||
                    code.Equals("Completed", StringComparison.OrdinalIgnoreCase))
                    return "Оплачено";

                return code;
            }
        }
    }

    public class RenewSubscriptionRequest
    {
        public string PaymentMethod { get; set; } = "Wallet";
        public string CardNumber { get; set; } = string.Empty;
        public string ExpiryDate { get; set; } = string.Empty;
        public string Cvv { get; set; } = string.Empty;
        public bool EnableAutoRenew { get; set; } = true;
    }

    public class SubscriptionActionResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public decimal? NewBalance { get; set; }
        public bool? Renewed { get; set; }
        public bool? Expired { get; set; }
    }
}
