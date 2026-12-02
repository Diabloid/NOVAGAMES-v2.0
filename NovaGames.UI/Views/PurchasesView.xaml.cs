using Microsoft.Extensions.DependencyInjection;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Models.DTOs;
using NovaGames.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace NovaGames.UI.Views
{
    public partial class PurchasesView : UserControl
    {
        private readonly OrderApiService _orderService;
        private readonly UserSession _userSession;
        private readonly ILogger _logger;

        private List<OrderResponseDto> _allOrders = new();
        private string _currentFilter = "all";

        public PurchasesView()
        {
            InitializeComponent();

            _orderService = App.AppHost!.Services.GetRequiredService<OrderApiService>();
            _userSession = App.AppHost!.Services.GetRequiredService<UserSession>();
            _logger = App.AppHost!.Services.GetRequiredService<ILogger>();

            this.Loaded += async (s, e) => await LoadOrdersAsync();
        }

        public async Task LoadOrdersAsync()
        {
            try
            {
                _allOrders = await _orderService.GetMyOrdersAsync();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження історії покупок: {ex.Message}", LogType.ERROR);
            }
        }

        private void ApplyFilter()
        {
            if (listOrders == null) return;

            var filtered = _currentFilter switch
            {
                "subscriptions" => _allOrders.Where(o => o.Items.Any(i => i.ProductType == "Subscription")).ToList(),
                "physical" => _allOrders.Where(o => o.HasPhysicalItems).ToList(),
                "digital" => _allOrders.Where(o => o.Items.Any(i => i.ProductType == "Digital")).ToList(),
                _ => _allOrders
            };

            listOrders.ItemsSource = filtered;
            txtOrdersCount.Text = $"({filtered.Count})";

            bool isEmpty = filtered.Count == 0;
            panelEmptyOrders.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
            scrollOrders.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
        }

        private void ComboOrderFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            if (comboOrderFilter.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                _currentFilter = tag;
                ApplyFilter();
            }
        }

        private async void BtnRefreshOrders_Click(object sender, RoutedEventArgs e)
        {
            await LoadOrdersAsync();
        }

        private void BtnCopyTtn_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string ttn && !string.IsNullOrWhiteSpace(ttn))
            {
                try
                {
                    Clipboard.SetText(ttn);
                    ShowFeedback("ТТН СКОПІЙОВАНО", $"Номер відстеження {ttn} скопійовано до буфера обміну.", true);
                }
                catch { }
            }
        }

        private async void BtnEditShipping_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not ShippingDetailResponseDto shipping) return;

            var user = _userSession.CurrentUser;
            string prefillName = !string.IsNullOrWhiteSpace(shipping.RecipientName)
                ? shipping.RecipientName
                : (user?.RecipientName ?? user?.Username ?? string.Empty);
            string prefillPhone = !string.IsNullOrWhiteSpace(shipping.RecipientPhone)
                ? shipping.RecipientPhone
                : (user?.DeliveryPhone ?? string.Empty);
            string prefillCity = !string.IsNullOrWhiteSpace(shipping.City)
                ? shipping.City
                : (user?.DeliveryCity ?? string.Empty);
            string prefillOffice = !string.IsNullOrWhiteSpace(shipping.PostOfficeAddress)
                ? shipping.PostOfficeAddress
                : (user?.DeliveryPostOffice ?? string.Empty);
            string prefillZip = !string.IsNullOrWhiteSpace(shipping.ZipCode)
                ? shipping.ZipCode
                : (user?.DeliveryZipCode ?? string.Empty);

            var dialog = new ShippingDetailsWindow(
                shipping.OrderId,
                prefillName,
                prefillPhone,
                prefillCity,
                prefillOffice,
                prefillZip)
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() != true) return;

            var result = await _orderService.UpdateOrderShippingInfoAsync(shipping.OrderId, dialog.ResultRequest);

            if (result.Success && dialog.ResultRequest.SaveToProfile && user != null)
            {
                user.RecipientName = dialog.ResultRequest.RecipientName;
                user.DeliveryPhone = dialog.ResultRequest.RecipientPhone;
                user.DeliveryCity = dialog.ResultRequest.City;
                user.DeliveryPostOffice = dialog.ResultRequest.PostOfficeAddress;
                user.DeliveryZipCode = dialog.ResultRequest.ZipCode;
            }

            ShowFeedback(result.Success ? "ДАНІ ДОСТАВКИ ЗБЕРЕЖЕНО" : "ПОМИЛКА", result.Message, result.Success);

            if (result.Success)
            {
                await LoadOrdersAsync();
            }
        }

        private async void BtnSimulateShipping_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not ShippingDetailResponseDto shipping) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _orderService.SimulateNextShippingStatusAsync(shipping.OrderId);
                ShowFeedback(result.Success ? "СТАТУС ОНОВЛЕНО" : "ПОМИЛКА", result.Message, result.Success);

                if (result.Success)
                {
                    await LoadOrdersAsync();
                }
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnConfirmReceived_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not ShippingDetailResponseDto shipping) return;

            var confirm = new ConfirmWindow(
                header: "ПІДТВЕРДЖЕННЯ ОТРИМАННЯ",
                message: $"Ви підтверджуєте, що забрали посилку за замовленням #{shipping.OrderId}?",
                confirmBtnText: "ТАК, ЗАБРАВ",
                warningText: "Після підтвердження замовлення перейде у статус «Отримано».",
                showCancelButton: true,
                headerColorHex: "#00D26A",
                confirmBtnStyle: "ModernButtonStyle")
            {
                Owner = Window.GetWindow(this)
            };

            if (confirm.ShowDialog() != true) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _orderService.ConfirmDeliveryAsync(shipping.OrderId, isReceived: true);
                ShowFeedback(result.Success ? "ДЯКУЄМО!" : "ПОМИЛКА", result.Message, result.Success);

                if (result.Success)
                {
                    await LoadOrdersAsync();
                }
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnConfirmDeclined_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not ShippingDetailResponseDto shipping) return;

            var confirm = new ConfirmWindow(
                header: "ВІДМОВА ВІД ПОСИЛКИ",
                message: $"Позначити замовлення #{shipping.OrderId} як «Не забрав»?",
                confirmBtnText: "НЕ ЗАБРАВ",
                warningText: "Посилка буде повернена на склад, а статус зміниться на «Відмова».",
                showCancelButton: true,
                headerColorHex: "#FF5555",
                confirmBtnStyle: "DialogRedButtonStyle")
            {
                Owner = Window.GetWindow(this)
            };

            if (confirm.ShowDialog() != true) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _orderService.ConfirmDeliveryAsync(shipping.OrderId, isReceived: false);
                ShowFeedback(result.Success ? "СТАТУС ОНОВЛЕНО" : "ПОМИЛКА", result.Message, result.Success);

                if (result.Success)
                {
                    await LoadOrdersAsync();
                }
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private void ShowFeedback(string header, string message, bool isSuccess)
        {
            var dlg = new ConfirmWindow(
                header: header,
                message: message,
                confirmBtnText: "ЗРОЗУМІЛО",
                warningText: "",
                showCancelButton: false,
                headerColorHex: isSuccess ? "#00D26A" : "#FF5555",
                confirmBtnStyle: isSuccess ? "ModernButtonStyle" : "DialogRedButtonStyle")
            {
                Owner = Window.GetWindow(this)
            };
            dlg.ShowDialog();
        }
    }
}
