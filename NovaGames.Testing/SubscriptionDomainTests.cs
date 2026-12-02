using NovaGames.Core.Entities;
using System;
using Xunit;

namespace NovaGames.Testing
{
    public class SubscriptionDomainTests
    {
        [Fact]
        public void UserSubscription_IsActiveAt_RespectsFlagAndEndDate()
        {
            var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            var sub = new UserSubscription
            {
                UserId = 1,
                ProductId = 10,
                StartDate = now.AddDays(-5),
                EndDate = now.AddDays(25),
                IsActive = true,
                AutoRenew = true
            };

            Assert.True(sub.IsActiveAt(now));
            Assert.Equal(25, sub.GetDaysRemaining(now));

            // Після закінчення терміну неактивна
            Assert.False(sub.IsActiveAt(now.AddDays(25)));
            Assert.Equal(0, sub.GetDaysRemaining(now.AddDays(26)));

            // Якщо примусово деактивована
            sub.IsActive = false;
            Assert.False(sub.IsActiveAt(now));
            Assert.Equal(0, sub.GetDaysRemaining(now));
        }

        [Fact]
        public void SubscriptionGame_DefaultValues_IncludeAllDigitalGames()
        {
            var plan = new SubscriptionGame
            {
                Title = "Nova Pass Ultimate",
                Price = 299m
            };

            Assert.Equal(1, plan.DurationMonths);
            Assert.True(plan.IsAutoRenew);
            Assert.True(plan.IncludesAllDigitalGames);
            Assert.NotNull(plan.CatalogGames);
        }

        [Fact]
        public void UserLibrary_DefaultValues_ArePermanentOwnership()
        {
            var lib = new UserLibrary
            {
                UserId = 1,
                ProductId = 5
            };

            Assert.False(lib.AcquiredViaSubscription);
            Assert.Null(lib.SourceSubscriptionId);
        }
    }
}
