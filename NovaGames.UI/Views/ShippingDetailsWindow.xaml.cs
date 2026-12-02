using NovaGames.UI.Models.DTOs;
using System.Windows;

namespace NovaGames.UI.Views
{
    public partial class ShippingDetailsWindow : Window
    {
        public UpdateOrderShippingRequest ResultRequest { get; private set; } = new();

        public ShippingDetailsWindow(
            int orderId,
            string? recipientName,
            string? phone,
            string? city,
            string? postOffice,
            string? zipCode)
        {
            InitializeComponent();

            txtOrderSub.Text = $"Замовлення #{orderId}";
            txtRecipientName.Text = recipientName ?? string.Empty;
            txtPhone.Text = phone ?? string.Empty;
            txtCity.Text = city ?? string.Empty;
            txtPostOffice.Text = postOffice ?? string.Empty;
            txtZipCode.Text = zipCode ?? string.Empty;

            this.Loaded += (s, e) => txtRecipientName.Focus();
            this.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string name = txtRecipientName.Text?.Trim() ?? string.Empty;
            string city = txtCity.Text?.Trim() ?? string.Empty;
            string postOffice = txtPostOffice.Text?.Trim() ?? string.Empty;
            string phone = txtPhone.Text?.Trim() ?? string.Empty;
            string zip = txtZipCode.Text?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(name) ||
                string.IsNullOrWhiteSpace(city) ||
                string.IsNullOrWhiteSpace(postOffice) ||
                string.IsNullOrWhiteSpace(phone))
            {
                txtValidationError.Text = "Будь ласка, заповніть ПІБ отримувача, місто, відділення та номер телефону.";
                txtValidationError.Visibility = Visibility.Visible;
                return;
            }

            ResultRequest = new UpdateOrderShippingRequest
            {
                RecipientName = name,
                City = city,
                PostOfficeAddress = postOffice,
                RecipientPhone = phone,
                ZipCode = string.IsNullOrWhiteSpace(zip) ? null : zip,
                SaveToProfile = chkSaveToProfile.IsChecked == true
            };

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
