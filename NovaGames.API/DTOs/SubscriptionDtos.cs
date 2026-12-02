using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NovaGames.API.DTOs
{
    public class SubscriptionPoolGameDto
    {
        public int ProductId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public double AverageRating { get; set; }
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
    }

    public class RenewSubscriptionDto
    {
        [Required]
        public string PaymentMethod { get; set; } = "Wallet"; // "Wallet" або "Card"

        // Для оплати карткою через Stripe Sandbox
        public string CardNumber { get; set; } = string.Empty;
        public string ExpiryDate { get; set; } = string.Empty;
        public string Cvv { get; set; } = string.Empty;
        public bool EnableAutoRenew { get; set; } = true;
    }

    public class UpdateSubscriptionCatalogDto
    {
        public bool IncludesAllDigitalGames { get; set; } = true;
        public List<int> IncludedGameIds { get; set; } = new();
    }

    public class SubscriptionRenewalResult
    {
        public bool Renewed { get; set; }
        public bool Expired { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTime? NewEndDate { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
    }
}
