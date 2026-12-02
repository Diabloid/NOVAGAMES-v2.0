using NovaGames.Core.Interfaces;
using System;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace NovaGames.Core.Entities
{
    public class UserSubscription : IEntity
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public int ProductId { get; set; }
        public DateTime StartDate { get; set; } = DateTime.UtcNow;
        public DateTime EndDate { get; set; }
        public bool IsActive { get; set; } = true;
        public bool AutoRenew { get; set; } = true;

        public string PaymentMethod { get; set; } = "Wallet"; // "Wallet" або "Card"
        public string LastPaymentStatus { get; set; } = "Paid_Wallet";
        public DateTime? CancelledAt { get; set; }

        [NotMapped]
        [JsonIgnore]
        public bool IsCurrentlyActive => IsActiveAt();

        public bool IsActiveAt(DateTime? utcNow = null)
        {
            var now = utcNow ?? DateTime.UtcNow;
            return IsActive && EndDate > now;
        }

        public int GetDaysRemaining(DateTime? utcNow = null)
        {
            var now = utcNow ?? DateTime.UtcNow;
            if (!IsActive || EndDate <= now) return 0;
            return Math.Max(1, (int)Math.Ceiling((EndDate - now).TotalDays));
        }
    }
}
