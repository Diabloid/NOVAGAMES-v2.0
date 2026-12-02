public class CheckoutRequest
{
    public string PaymentMethod { get; set; } = "Wallet"; // "Wallet" або "Card"

    // Дані картки (потрібні тільки якщо PaymentMethod == "Card")
    public string CardNumber { get; set; } = string.Empty;
    public string ExpiryDate { get; set; } = string.Empty;
    public string Cvv { get; set; } = string.Empty;
    public bool SaveCard { get; set; }

    // Опційні дані доставки для фізичних товарів (якщо не передано — підтягнуться з профілю користувача)
    public string? RecipientName { get; set; }
    public string? RecipientPhone { get; set; }
    public string? City { get; set; }
    public string? PostOfficeAddress { get; set; }
    public string? ZipCode { get; set; }
}
