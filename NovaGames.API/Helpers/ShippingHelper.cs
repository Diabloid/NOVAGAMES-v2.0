using NovaGames.Core.Entities;
using System;
using System.Security.Cryptography;

namespace NovaGames.API.Helpers
{
    /// <summary>
    /// Допоміжний клас логістики: генерація трекінг-номерів та перевірка допустимих переходів стейт-машини доставки.
    /// </summary>
    public static class ShippingHelper
    {
        public static string GenerateTrackingNumber(int orderId, DateTime? utcNow = null)
        {
            int year = (utcNow ?? DateTime.UtcNow).Year;
            string suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(2)); // 4 символи HEX
            return $"NVG-UA-{year}-{orderId:D4}-{suffix}";
        }

        public static bool CanTransition(ShippingStatus current, ShippingStatus next)
        {
            return (current, next) switch
            {
                (ShippingStatus.AwaitingAddress, ShippingStatus.Processing) => true,
                (ShippingStatus.Processing, ShippingStatus.Shipped) => true,
                (ShippingStatus.Shipped, ShippingStatus.Delivered) => true,
                (ShippingStatus.Delivered, ShippingStatus.Received) => true,
                (ShippingStatus.Delivered, ShippingStatus.Declined) => true,
                _ => false
            };
        }

        public static ShippingStatus? GetNextSimulatedStatus(ShippingStatus current)
        {
            return current switch
            {
                ShippingStatus.Processing => ShippingStatus.Shipped,
                ShippingStatus.Shipped => ShippingStatus.Delivered,
                _ => null
            };
        }

        public static string GetProductTypeLabel(Game product)
        {
            return product switch
            {
                PhysicalGame => "Physical",
                SubscriptionGame => "Subscription",
                _ => "Digital"
            };
        }

        public static bool IsCompleteAddress(string? city, string? postOfficeAddress, string? phone)
        {
            return !string.IsNullOrWhiteSpace(city)
                && !string.IsNullOrWhiteSpace(postOfficeAddress)
                && !string.IsNullOrWhiteSpace(phone);
        }
    }
}
