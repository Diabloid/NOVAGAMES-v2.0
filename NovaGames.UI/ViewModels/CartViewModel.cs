using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovaGames.Core.Entities;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace NovaGames.UI.ViewModels
{
    public partial class CartViewModel : ViewModelBase
    {
        private readonly CartApiService _cartService;
        private readonly UserSession _userSession;
        private readonly ILogger _logger;

        [ObservableProperty]
        private ObservableCollection<Game> _cartItems = new();

        [ObservableProperty]
        private decimal _subtotal;

        [ObservableProperty]
        private decimal _totalDiscount;

        [ObservableProperty]
        private decimal _totalPrice;

        [ObservableProperty]
        private bool _isEmpty = true;

        [ObservableProperty]
        private string _paymentMethod = "Wallet";

        [ObservableProperty]
        private string _cardNumber = string.Empty;

        [ObservableProperty]
        private string _expiryDate = string.Empty;

        [ObservableProperty]
        private string _cvv = string.Empty;

        [ObservableProperty]
        private bool _saveCard;

        [ObservableProperty]
        private bool _isProcessing;

        [ObservableProperty]
        private string _walletButtonText = "Мій Гаманець (0.00 ₴)";

        public event Action? RequestNavigateToStore;
        public event Action<(bool Success, string Message)>? CheckoutFinished;

        public CartViewModel(CartApiService cartService, UserSession userSession, ILogger logger)
        {
            _cartService = cartService;
            _userSession = userSession;
            _logger = logger;

            UpdateWalletButtonText();
            _userSession.CurrentUserUpdated += UpdateWalletButtonText;
        }

        private void UpdateWalletButtonText()
        {
            if (_userSession.CurrentUser != null)
            {
                WalletButtonText = $"Мій Гаманець ({_userSession.CurrentUser.WalletBalance:N2} ₴)";
            }
        }

        [RelayCommand]
        public async Task LoadCartAsync()
        {
            try
            {
                var games = await _cartService.GetCartGamesAsync();
                CartItems = new ObservableCollection<Game>(games);
                IsEmpty = CartItems.Count == 0;

                CalculateTotals();
                UpdateWalletButtonText();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження кошика: {ex.Message}", LogType.ERROR);
            }
        }

        public void CalculateTotals()
        {
            Subtotal = CartItems.Sum(g => g.Price);
            TotalDiscount = CartItems.Sum(g => g.Price - g.FinalPrice);
            TotalPrice = CartItems.Sum(g => g.FinalPrice);
        }

        [RelayCommand]
        public async Task RemoveItemAsync(Game? game)
        {
            if (game == null) return;

            bool removed = await _cartService.RemoveFromCartAsync(game.Id);
            if (removed)
            {
                CartItems.Remove(game);
                IsEmpty = CartItems.Count == 0;
                CalculateTotals();
            }
        }

        [RelayCommand]
        public async Task CheckoutAsync()
        {
            if (CartItems.Count == 0 || IsProcessing) return;

            IsProcessing = true;
            try
            {
                var request = new CheckoutRequest
                {
                    PaymentMethod = PaymentMethod,
                    CardNumber = CardNumber.Replace(" ", ""),
                    ExpiryDate = ExpiryDate,
                    Cvv = Cvv,
                    SaveCard = SaveCard
                };

                var (success, errorMsg, data) = await _cartService.CheckoutAsync(request);

                if (success && data != null)
                {
                    if (_userSession.CurrentUser != null && PaymentMethod == "Wallet")
                    {
                        _userSession.CurrentUser.WalletBalance = data.NewBalance;
                        _userSession.NotifyUserUpdated();
                    }

                    CartItems.Clear();
                    IsEmpty = true;
                    CalculateTotals();

                    CheckoutFinished?.Invoke((true, "Дякуємо за покупку! Ігри успішно додано до вашої бібліотеки."));
                }
                else
                {
                    CheckoutFinished?.Invoke((false, string.IsNullOrEmpty(errorMsg) ? "Помилка при оформленні замовлення." : errorMsg));
                }
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка оформлення замовлення: {ex.Message}", LogType.ERROR);
                CheckoutFinished?.Invoke((false, $"Помилка: {ex.Message}"));
            }
            finally
            {
                IsProcessing = false;
            }
        }

        [RelayCommand]
        public void GoToStore()
        {
            RequestNavigateToStore?.Invoke();
        }
    }
}
