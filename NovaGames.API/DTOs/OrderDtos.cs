using NovaGames.Core.Entities;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace NovaGames.API.DTOs
{
    public class UpdateDeliveryProfileDto
    {
        [MaxLength(150)]
        public string? RecipientName { get; set; }

        [MaxLength(100)]
        public string? DeliveryCity { get; set; }

        [MaxLength(250)]
        public string? DeliveryPostOffice { get; set; }

        [MaxLength(20)]
        public string? DeliveryZipCode { get; set; }

        [MaxLength(40)]
        public string? DeliveryPhone { get; set; }
    }

    public class UpdateOrderShippingDto
    {
        [Required(ErrorMessage = "Вкажіть ПІБ отримувача.")]
        [MaxLength(150)]
        public string RecipientName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Вкажіть номер телефону отримувача.")]
        [MaxLength(40)]
        public string RecipientPhone { get; set; } = string.Empty;

        [Required(ErrorMessage = "Вкажіть місто доставки.")]
        [MaxLength(100)]
        public string City { get; set; } = string.Empty;

        [Required(ErrorMessage = "Вкажіть відділення пошти або адресу.")]
        [MaxLength(250)]
        public string PostOfficeAddress { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? ZipCode { get; set; }

        public bool SaveToProfile { get; set; } = true;
    }

    public class ConfirmDeliveryDto
    {
        // true -> "Забрав" (Received), false -> "Не забрав / Відмовився" (Declined)
        public bool IsReceived { get; set; } = true;

        [MaxLength(500)]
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
    }
}
