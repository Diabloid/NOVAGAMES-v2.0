using System.Collections.Generic;

namespace NovaGames.Core.Entities
{
    public class SubscriptionGame : Game
    {
        public int DurationMonths { get; set; } = 1;           // Тривалість підписки в місяцях
        public bool IsAutoRenew { get; set; } = true;          // Чи увімкнено автоподовження за замовчуванням
        public bool IncludesAllDigitalGames { get; set; } = true; // Якщо true — відкриває всі опубліковані цифрові ігри

        public ICollection<SubscriptionCatalogGame> CatalogGames { get; set; } = new List<SubscriptionCatalogGame>();
    }
}
