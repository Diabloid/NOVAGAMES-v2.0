using Microsoft.Extensions.DependencyInjection;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Models.DTOs;
using NovaGames.UI.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace NovaGames.UI.Views
{
    public partial class SubscriptionsView : UserControl
    {
        private readonly SubscriptionApiService _subscriptionService;
        private readonly UserSession _userSession;
        private readonly ILogger? _logger;

        private List<UserSubscriptionResponseDto> _allSubscriptions = new();
        public ObservableCollection<UserSubscriptionResponseDto> FilteredSubscriptions { get; } = new();

        public SubscriptionsView()
        {
            InitializeComponent();

            _subscriptionService = App.AppHost!.Services.GetRequiredService<SubscriptionApiService>();
            _userSession = App.AppHost!.Services.GetRequiredService<UserSession>();
            _logger = App.AppHost.Services.GetService<ILogger>();

            listSubscriptions.ItemsSource = FilteredSubscriptions;
            this.Loaded += async (s, e) => await LoadSubscriptionsAsync();
        }

        public async Task LoadSubscriptionsAsync()
        {
            if (txtLoading == null) return;

            txtLoading.Visibility = Visibility.Visible;
            panelEmpty.Visibility = Visibility.Collapsed;
            listSubscriptions.Visibility = Visibility.Collapsed;

            try
            {
                _allSubscriptions = await _subscriptionService.GetMySubscriptionsAsync();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка завантаження підписок: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                txtLoading.Visibility = Visibility.Collapsed;
            }
        }

        private void ApplyFilter()
        {
            if (comboFilter == null) return;

            IEnumerable<UserSubscriptionResponseDto> query = _allSubscriptions;

            if (comboFilter.SelectedIndex == 1)
                query = query.Where(s => s.IsCurrentlyActive);
            else if (comboFilter.SelectedIndex == 2)
                query = query.Where(s => !s.IsCurrentlyActive);

            var result = query.ToList();
            FilteredSubscriptions.Clear();
            foreach (var item in result)
                FilteredSubscriptions.Add(item);

            txtSubsCount.Text = $"({result.Count})";

            if (result.Count == 0)
            {
                panelEmpty.Visibility = Visibility.Visible;
                listSubscriptions.Visibility = Visibility.Collapsed;
            }
            else
            {
                panelEmpty.Visibility = Visibility.Collapsed;
                listSubscriptions.Visibility = Visibility.Visible;
            }
        }

        private void ComboFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilter();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadSubscriptionsAsync();
        }

        private void BtnGoToStore_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = Window.GetWindow(this) as MainWindow;
            mainWindow?.NavigateToStore();
        }

        private void BtnOpenLibrary_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = Window.GetWindow(this) as MainWindow;
            mainWindow?.NavigateToLibrary();
        }

        private void BtnPoolGame_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is SubscriptionPoolGameDto poolGame)
            {
                var mainWindow = Window.GetWindow(this) as MainWindow;
                mainWindow?.NavigateToLibrary(poolGame.ProductId);
            }
        }

        private async void BtnToggleAutoRenew_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not UserSubscriptionResponseDto sub) return;

            if (sub.AutoRenew)
            {
                var confirm = new ConfirmWindow(
                    "СКАСУВАННЯ АВТОПОДОВЖЕННЯ",
                    $"Вимкнути автоматичне списання для «{sub.PlanTitle}»?",
                    "ВИМКНУТИ",
                    $"Доступ до ігор збережеться до {sub.EndDateLocal:dd.MM.yyyy}, після чого підписка завершиться.",
                    true,
                    "#FFB900")
                { Owner = Window.GetWindow(this) };

                if (confirm.ShowDialog() != true) return;
            }

            btn.IsEnabled = false;
            try
            {
                var result = await _subscriptionService.ToggleAutoRenewAsync(sub.Id);
                ShowResultDialog(result.Success ? "ПІДПИСКУ ОНОВЛЕНО" : "ПОМИЛКА", result.Message, result.Success);

                if (result.Success)
                    await LoadSubscriptionsAsync();
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка перемикання автоподовження підписки #{sub.Id}: {ex.Message}", LogType.ERROR);
                ShowResultDialog("ПОМИЛКА", "Не вдалося змінити статус автоподовження.", false);
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnRenew_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not UserSubscriptionResponseDto sub) return;

            decimal currentBalance = _userSession.CurrentUser?.WalletBalance ?? 0m;
            var modal = new RenewSubscriptionWindow(sub, currentBalance)
            {
                Owner = Window.GetWindow(this)
            };

            if (modal.ShowDialog() != true || modal.ResultRequest == null) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _subscriptionService.RenewNowAsync(sub.Id, modal.ResultRequest);

                if (result.Success && result.NewBalance.HasValue)
                {
                    var mainWindow = Window.GetWindow(this) as MainWindow;
                    mainWindow?.UpdateWalletBalance(result.NewBalance.Value);
                }

                ShowResultDialog(result.Success ? "ПІДПИСКУ ПОНОВЛЕНО" : "ПОМИЛКА ОПЛАТИ", result.Message, result.Success);

                if (result.Success)
                    await LoadSubscriptionsAsync();
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка ручного поновлення підписки #{sub.Id}: {ex.Message}", LogType.ERROR);
                ShowResultDialog("ПОМИЛКА", "Сталася помилка під час поновлення підписки.", false);
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnSimulateExpire_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not UserSubscriptionResponseDto sub) return;

            string explanation = sub.AutoRenew
                ? $"Автоподовження УВІМКНЕНО ({sub.PaymentMethodLabel}). Система негайно спробує списати {sub.Price:N2} ₴ та автоматично подовжити підписку."
                : "Автоподовження ВИМКНЕНО. Підписка перейде у статус «Неактивна», а ігри з пулу Nova Pass у бібліотеці будуть заблоковані до поновлення.";

            var confirm = new ConfirmWindow(
                "СИМУЛЯЦІЯ ЗАВЕРШЕННЯ ТЕРМІНУ",
                $"Завершити поточний білінговий період «{sub.PlanTitle}» зараз?",
                "СИМУЛЮВАТИ",
                explanation,
                true,
                "#FFB900")
            { Owner = Window.GetWindow(this) };

            if (confirm.ShowDialog() != true) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _subscriptionService.SimulateExpireAsync(sub.Id);

                if (result.NewBalance.HasValue)
                {
                    var mainWindow = Window.GetWindow(this) as MainWindow;
                    mainWindow?.UpdateWalletBalance(result.NewBalance.Value);
                }

                string header = result.Renewed == true
                    ? "АВТОПОДОВЖЕННЯ ВИКОНАНО"
                    : result.Expired == true
                        ? "ПІДПИСКУ ДЕАКТИВОВАНО"
                        : "РЕЗУЛЬТАТ СИМУЛЯЦІЇ";

                ShowResultDialog(header, result.Message, result.Renewed == true);
                await LoadSubscriptionsAsync();
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка симуляції завершення підписки #{sub.Id}: {ex.Message}", LogType.ERROR);
                ShowResultDialog("ПОМИЛКА", "Не вдалося виконати симуляцію завершення терміну.", false);
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private void ShowResultDialog(string header, string message, bool isSuccess)
        {
            var dialog = new ConfirmWindow(
                header,
                message,
                "ЗРОЗУМІЛО",
                "",
                false,
                isSuccess ? "#00ADEF" : "#FFB900",
                isSuccess ? "ModernButtonStyle" : "DialogRedButtonStyle")
            { Owner = Window.GetWindow(this) };
            dialog.ShowDialog();
        }
    }
}
