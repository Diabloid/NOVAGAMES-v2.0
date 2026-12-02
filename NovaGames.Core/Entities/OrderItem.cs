using NovaGames.Core.Interfaces;

namespace NovaGames.Core.Entities
{
    public class OrderItem : IEntity
    {
        public int Id { get; set; }
        public int OrderId { get; set; }   // FK на замовлення
        public Order? Order { get; set; }

        public int ProductId { get; set; } // ID товару з каталогу
        public string ProductTitle { get; set; } = string.Empty; // Знімок назви на момент покупки
        public string ProductType { get; set; } = "Digital";     // Digital / Physical / Subscription

        public decimal PriceAtPurchase { get; set; }
        public int Quantity { get; set; }
    }
}
