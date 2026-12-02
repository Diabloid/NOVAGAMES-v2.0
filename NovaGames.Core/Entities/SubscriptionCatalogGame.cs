using System.ComponentModel.DataAnnotations.Schema;

namespace NovaGames.Core.Entities
{
    // Зв'язкова таблиця Many-to-Many: які цифрові ігри входять до пулу конкретної підписки
    public class SubscriptionCatalogGame
    {
        public int SubscriptionProductId { get; set; }

        [ForeignKey(nameof(SubscriptionProductId))]
        public SubscriptionGame? SubscriptionProduct { get; set; }

        public int IncludedGameId { get; set; }

        [ForeignKey(nameof(IncludedGameId))]
        public Game? IncludedGame { get; set; }
    }
}
