using NovaGames.Core.Interfaces;
using System;
using System.Collections.Generic;

namespace NovaGames.Core.Entities
{
    public class Order : IEntity
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public DateTime OrderDate { get; set; } = DateTime.UtcNow;
        public string Status { get; set; } = "Pending"; // Paid_Wallet, Stripe_Txn_...
        public string PaymentMethod { get; set; } = "Wallet"; // Wallet / Card
        public decimal TotalAmount { get; set; }

        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
        public ShippingDetail? ShippingDetail { get; set; }
    }
}
