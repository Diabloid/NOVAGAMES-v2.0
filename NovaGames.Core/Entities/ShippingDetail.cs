using NovaGames.Core.Interfaces;
using System;

namespace NovaGames.Core.Entities
{
    public class ShippingDetail : IEntity
    {
        public int Id { get; set; }
        public int OrderId { get; set; } // FK на замовлення
        public Order? Order { get; set; }

        public string RecipientName { get; set; } = string.Empty;
        public string RecipientPhone { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string PostOfficeAddress { get; set; } = string.Empty;
        public string? ZipCode { get; set; }

        public string TrackingNumber { get; set; } = string.Empty;
        public ShippingStatus Status { get; set; } = ShippingStatus.AwaitingAddress;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ShippedAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public DateTime? CompletedAt { get; set; }
    }
}
