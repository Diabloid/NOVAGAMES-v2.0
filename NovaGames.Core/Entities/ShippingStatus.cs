namespace NovaGames.Core.Entities
{
    public enum ShippingStatus
    {
        AwaitingAddress = 0, // Очікує введення даних доставки
        Processing = 1,      // Обробляється на складі
        Shipped = 2,         // Відправлено / В дорозі
        Delivered = 3,       // Прибуло у відділення
        Received = 4,        // Отримано клієнтом ("Забрав")
        Declined = 5         // Відмова / Не забрав
    }
}
