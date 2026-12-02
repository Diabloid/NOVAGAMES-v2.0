using NovaGames.Core.Entities;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NovaGames.UI.Models.DTOs
{
    public class UpdateDeliveryProfileRequest
    {
        public string? RecipientName { get; set; }
        public string? DeliveryCity { get; set; }
        public string? DeliveryPostOffice { get; set; }
        public string? DeliveryZipCode { get; set; }
        public string? DeliveryPhone { get; set; }
    }

    public class UpdateOrderShippingRequest
    {
        public string RecipientName { get; set; } = string.Empty;
        public string RecipientPhone { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string PostOfficeAddress { get; set; } = string.Empty;
        public string? ZipCode { get; set; }
        public bool SaveToProfile { get; set; } = true;
    }

    public class ConfirmDeliveryRequest
    {
        public bool IsReceived { get; set; } = true;
        public string? Note { get; set; }
    }

    public class OrderItemResponseDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string ProductType { get; set; } = "Digital";
        public string ImagePath { get; set; } = string.Empty;
        public decimal PriceAtPurchase { get; set; }
        public int Quantity { get; set; }

        [JsonIgnore]
        public string? DisplayImagePath => string.IsNullOrWhiteSpace(ImagePath) ? null : ImagePath;

        [JsonIgnore]
        public string TypeBadgeText => ProductType switch
        {
            "Physical" => "ФІЗИЧНЕ ВИДАННЯ / МЕРЧ",
            "Subscription" => "ПІДПИСКА",
            _ => "ЦИФРОВА ГРА"
        };
    }

    public class ShippingDetailResponseDto
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string RecipientName { get; set; } = string.Empty;
        public string RecipientPhone { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string PostOfficeAddress { get; set; } = string.Empty;
        public string? ZipCode { get; set; }
        public string TrackingNumber { get; set; } = string.Empty;
        public ShippingStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ShippedAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public DateTime? CompletedAt { get; set; }

        [JsonIgnore]
        public bool NeedsAddress => Status == ShippingStatus.AwaitingAddress;

        [JsonIgnore]
        public bool CanEditAddress => Status == ShippingStatus.Processing;

        [JsonIgnore]
        public bool CanSimulateNextStep => Status == ShippingStatus.Processing || Status == ShippingStatus.Shipped;

        [JsonIgnore]
        public string SimulateButtonText => Status == ShippingStatus.Processing
            ? "Симулювати відправку"
            : "Симулювати прибуття у відділення";

        [JsonIgnore]
        public bool CanConfirmReceipt => Status == ShippingStatus.Delivered;

        [JsonIgnore]
        public bool HasTrackingNumber => !string.IsNullOrWhiteSpace(TrackingNumber);

        [JsonIgnore]
        public bool HasAddressSummary => !string.IsNullOrWhiteSpace(City) || !string.IsNullOrWhiteSpace(PostOfficeAddress);

        [JsonIgnore]
        public string DeliveryAddressSummary =>
            $"{RecipientName} ({RecipientPhone}) • {City}, {PostOfficeAddress}" +
            (string.IsNullOrWhiteSpace(ZipCode) ? string.Empty : $", {ZipCode}");

        // Кольори для 4-етапної візуальної шкали доставки
        [JsonIgnore]
        public string Step1ColorHex => Status >= ShippingStatus.Processing ? "#00ADEF" : "#333333";

        [JsonIgnore]
        public string Step2ColorHex => Status >= ShippingStatus.Shipped ? "#00ADEF" : "#333333";

        [JsonIgnore]
        public string Step3ColorHex => Status >= ShippingStatus.Delivered ? "#00D26A" : "#333333";

        [JsonIgnore]
        public string Step4ColorHex => Status switch
        {
            ShippingStatus.Received => "#00D26A",
            ShippingStatus.Declined => "#FF5555",
            _ => "#333333"
        };

        [JsonIgnore]
        public string Step4Label => Status == ShippingStatus.Declined ? "Відмова" : "Отримано";

        [JsonIgnore]
        public string StatusBadgeText => Status switch
        {
            ShippingStatus.AwaitingAddress => "Очікує дані доставки",
            ShippingStatus.Processing => "Обробляється",
            ShippingStatus.Shipped => "Відправлено / В дорозі",
            ShippingStatus.Delivered => "Прибуло у відділення",
            ShippingStatus.Received => "Отримано",
            ShippingStatus.Declined => "Відмова / Не забрав",
            _ => Status.ToString()
        };

        [JsonIgnore]
        public string StatusColorHex => Status switch
        {
            ShippingStatus.AwaitingAddress => "#FF8C00",
            ShippingStatus.Processing => "#FFB900",
            ShippingStatus.Shipped => "#00ADEF",
            ShippingStatus.Delivered => "#00D26A",
            ShippingStatus.Received => "#AAAAAA",
            ShippingStatus.Declined => "#FF5555",
            _ => "#AAAAAA"
        };
    }

    public class OrderResponseDto
    {
        public int Id { get; set; }
        public DateTime OrderDate { get; set; }
        public string PaymentMethod { get; set; } = "Wallet";
        public string PaymentStatus { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public bool HasPhysicalItems { get; set; }
        public List<OrderItemResponseDto> Items { get; set; } = new();
        public ShippingDetailResponseDto? ShippingDetail { get; set; }

        [JsonIgnore]
        public bool HasShippingDetail => ShippingDetail != null;

        [JsonIgnore]
        public DateTime OrderDateLocal => OrderDate.Kind == DateTimeKind.Utc ? OrderDate.ToLocalTime() : OrderDate;

        [JsonIgnore]
        public string PaymentMethodLabel => PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase)
            ? "Банківська картка (Stripe)"
            : "Гаманець NovaGames";
    }
}
