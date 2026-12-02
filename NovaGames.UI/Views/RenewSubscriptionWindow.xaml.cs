using NovaGames.UI.Models.DTOs;
using System.Windows;
using System.Windows.Controls;

namespace NovaGames.UI.Views
{
    public partial class RenewSubscriptionWindow : Window
    {
        private readonly decimal _planPrice;
        private readonly decimal _walletBalance;

        public RenewSubscriptionRequest? ResultRequest { get; private set; }

        public RenewSubscriptionWindow(UserSubscriptionResponseDto subscription, decimal walletBalance)
        {
            InitializeComponent();

            _planPrice = subscription.Price;
            _walletBalance = walletBalance;

            txtPlanTitle.Text = subscription.PlanTitle;
            txtPlanDetails.Text = $"Термін дії: +{subscription.DurationLabel} • {subscription.CatalogScopeLabel}";
            txtPlanPrice.Text = $"{subscription.Price:N2} ₴";
            txtWalletBalance.Text = $"Баланс гаманця: {walletBalance:N2} ₴";

            if (subscription.PaymentMethod.Equals("Card", System.StringComparison.OrdinalIgnoreCase))
            {
                rbCard.IsChecked = true;
            }
            else
            {
                rbWallet.IsChecked = true;
            }

            UpdatePaymentPanelState();
        }

        private void PaymentMethod_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdatePaymentPanelState();
        }

        private void UpdatePaymentPanelState()
        {
            if (panelCardFields == null || panelInsufficientFunds == null) return;

            bool isCard = rbCard.IsChecked == true;
            panelCardFields.Visibility = isCard ? Visibility.Visible : Visibility.Collapsed;
            panelInsufficientFunds.Visibility = (!isCard && _walletBalance < _planPrice)
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (txtValidationError != null)
                txtValidationError.Visibility = Visibility.Collapsed;
        }

        private void TxtExpiry_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is not TextBox tb) return;
            tb.TextChanged -= TxtExpiry_TextChanged;
            string clean = tb.Text.Replace("/", "");
            if (clean.Length > 2)
                clean = clean.Insert(2, "/");
            tb.Text = clean;
            tb.CaretIndex = tb.Text.Length;
            tb.TextChanged += TxtExpiry_TextChanged;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            txtValidationError.Visibility = Visibility.Collapsed;
            bool isCard = rbCard.IsChecked == true;

            if (!isCard && _walletBalance < _planPrice)
            {
                txtValidationError.Text = "На балансі гаманця недостатньо коштів для оплати цього тарифу.";
                txtValidationError.Visibility = Visibility.Visible;
                return;
            }

            var request = new RenewSubscriptionRequest
            {
                PaymentMethod = isCard ? "Card" : "Wallet",
                EnableAutoRenew = chkEnableAutoRenew.IsChecked ?? true
            };

            if (isCard)
            {
                string cardNum = txtCardNumber.Text.Replace(" ", "").Trim();
                string expiry = txtExpiry.Text.Trim();
                string cvv = txtCvv.Text.Trim();

                if (cardNum.Length < 16 || expiry.Length < 5 || cvv.Length < 3)
                {
                    txtValidationError.Text = "Введіть коректні реквізити картки (16 цифр, MM/YY та CVV).";
                    txtValidationError.Visibility = Visibility.Visible;
                    return;
                }

                request.CardNumber = cardNum;
                request.ExpiryDate = expiry;
                request.Cvv = cvv;
            }

            ResultRequest = request;
            DialogResult = true;
            Close();
        }
    }
}
