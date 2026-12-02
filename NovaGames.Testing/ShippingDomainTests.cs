using NovaGames.API.Helpers;
using NovaGames.Core.Entities;
using System;
using Xunit;

namespace NovaGames.Testing
{
    public class ShippingDomainTests
    {
        [Fact]
        public void GenerateTrackingNumber_FormatsExpectedPattern()
        {
            var date = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            string tracking = ShippingHelper.GenerateTrackingNumber(42, date);

            Assert.StartsWith("NVG-UA-2026-0042-", tracking);
            Assert.Equal(21, tracking.Length);
        }

        [Theory]
        [InlineData(ShippingStatus.AwaitingAddress, ShippingStatus.Processing, true)]
        [InlineData(ShippingStatus.Processing, ShippingStatus.Shipped, true)]
        [InlineData(ShippingStatus.Shipped, ShippingStatus.Delivered, true)]
        [InlineData(ShippingStatus.Delivered, ShippingStatus.Received, true)]
        [InlineData(ShippingStatus.Delivered, ShippingStatus.Declined, true)]
        [InlineData(ShippingStatus.AwaitingAddress, ShippingStatus.Shipped, false)]
        [InlineData(ShippingStatus.Processing, ShippingStatus.Delivered, false)]
        [InlineData(ShippingStatus.Processing, ShippingStatus.Received, false)]
        [InlineData(ShippingStatus.Received, ShippingStatus.Declined, false)]
        [InlineData(ShippingStatus.Declined, ShippingStatus.Received, false)]
        public void CanTransition_EnforcesLogisticsStateMachine(ShippingStatus from, ShippingStatus to, bool expected)
        {
            Assert.Equal(expected, ShippingHelper.CanTransition(from, to));
        }

        [Theory]
        [InlineData(ShippingStatus.Processing, ShippingStatus.Shipped)]
        [InlineData(ShippingStatus.Shipped, ShippingStatus.Delivered)]
        [InlineData(ShippingStatus.AwaitingAddress, null)]
        [InlineData(ShippingStatus.Delivered, null)]
        [InlineData(ShippingStatus.Received, null)]
        [InlineData(ShippingStatus.Declined, null)]
        public void GetNextSimulatedStatus_ReturnsExpectedNextState(ShippingStatus current, ShippingStatus? expected)
        {
            Assert.Equal(expected, ShippingHelper.GetNextSimulatedStatus(current));
        }

        [Fact]
        public void User_HasCompleteDeliveryDetails_ValidatesRequiredFields()
        {
            var user = new User { Username = "Ivan" };
            Assert.False(user.HasCompleteDeliveryDetails());

            user.DeliveryCity = "Чернівці";
            user.DeliveryPostOffice = "Нова Пошта №5";
            Assert.False(user.HasCompleteDeliveryDetails()); // Немає телефону

            user.DeliveryPhone = "+380991234567";
            Assert.True(user.HasCompleteDeliveryDetails());
        }

        [Fact]
        public void GetProductTypeLabel_IdentifiesAllPolymorphicTypes()
        {
            Assert.Equal("Digital", ShippingHelper.GetProductTypeLabel(new DigitalGame()));
            Assert.Equal("Physical", ShippingHelper.GetProductTypeLabel(new PhysicalGame()));
            Assert.Equal("Subscription", ShippingHelper.GetProductTypeLabel(new SubscriptionGame()));
        }
    }
}
