using NovaGames.Core.Entities;
using Xunit;

namespace NovaGames.Testing
{
    public class GameDomainTests
    {
        [Fact]
        public void FinalPrice_WithNoDiscount_ReturnsFullPrice()
        {
            var game = new DigitalGame
            {
                Price = 1000m,
                Discount = 0m
            };

            Assert.False(game.HasDiscount);
            Assert.Equal(1000m, game.FinalPrice);
        }

        [Fact]
        public void FinalPrice_WithFiftyPercentDiscount_ReturnsHalvedPrice()
        {
            var game = new DigitalGame
            {
                Price = 1200m,
                Discount = 50m
            };

            Assert.True(game.HasDiscount);
            Assert.Equal(600m, game.FinalPrice);
        }

        [Theory]
        [InlineData(100, 20, 80)]
        [InlineData(599.99, 10, 539.991)]
        [InlineData(0, 0, 0)]
        public void FinalPrice_CalculatesExpectedPrice_ForVariousDiscounts(decimal price, decimal discount, decimal expected)
        {
            var game = new DigitalGame
            {
                Price = price,
                Discount = discount
            };

            Assert.Equal(expected, game.FinalPrice);
        }

        [Fact]
        public void PhysicalGame_Properties_SetCorrectly()
        {
            var physicalGame = new PhysicalGame
            {
                Title = "Collector's Edition",
                Price = 2500m,
                ShippingWeight = 1.75,
                StockQuantity = 15
            };

            Assert.Equal(1.75, physicalGame.ShippingWeight);
            Assert.Equal(15, physicalGame.StockQuantity);
            Assert.Equal("Collector's Edition", physicalGame.Title);
        }

        [Fact]
        public void SubscriptionGame_Properties_SetCorrectly()
        {
            var subGame = new SubscriptionGame
            {
                Title = "Nova Pass 1 Month",
                Price = 199m,
                DurationMonths = 1,
                IsAutoRenew = true
            };

            Assert.Equal(1, subGame.DurationMonths);
            Assert.True(subGame.IsAutoRenew);
        }

        [Fact]
        public void DigitalGame_DefaultRequirements_AreInitialized()
        {
            var digital = new DigitalGame();

            Assert.NotNull(digital.Requirements);
            Assert.NotNull(digital.Media);
            Assert.NotNull(digital.Genres);
        }
    }
}
