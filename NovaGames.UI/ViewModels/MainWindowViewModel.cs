using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovaGames.Core.Entities;
using NovaGames.Core.Interfaces;
using NovaGames.UI.Services;
using System;

namespace NovaGames.UI.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        private readonly UserSession _userSession;
        private readonly CartApiService _cartService;
        private readonly UserApiService _userService;
        private readonly ILogger _logger;

        [ObservableProperty]
        private User? _currentUser;

        [ObservableProperty]
        private string _username = string.Empty;

        [ObservableProperty]
        private decimal _walletBalance;

        [ObservableProperty]
        private string _walletBalanceText = "0.00 ₴";

        [ObservableProperty]
        private string? _avatarUrl;

        [ObservableProperty]
        private string _avatarBorderColorHex = "#00ADEF";

        [ObservableProperty]
        private int _cartItemCount;

        [ObservableProperty]
        private bool _hasCartItems;

        [ObservableProperty]
        private bool _isAdminOrSuperAdmin;

        [ObservableProperty]
        private string _activeTab = "Store";

        public event Action? RequestOpenStore;
        public event Action? RequestOpenLibrary;
        public event Action? RequestOpenAdmin;
        public event Action? RequestOpenCart;
        public event Action? RequestOpenProfile;
        public event Action? RequestLogout;

        public MainWindowViewModel(UserSession userSession, CartApiService cartService, UserApiService userService, ILogger logger)
        {
            _userSession = userSession;
            _cartService = cartService;
            _userService = userService;
            _logger = logger;

            UpdateUserData();

            _userSession.CurrentUserUpdated += UpdateUserData;
            _cartService.CartCountChanged += OnCartCountChanged;
        }

        public void UpdateUserData()
        {
            CurrentUser = _userSession.CurrentUser;
            if (CurrentUser != null)
            {
                Username = CurrentUser.Username;
                WalletBalance = CurrentUser.WalletBalance;
                WalletBalanceText = $"{CurrentUser.WalletBalance:N2} ₴";
                AvatarUrl = CurrentUser.AvatarUrl;
                AvatarBorderColorHex = string.IsNullOrEmpty(CurrentUser.AvatarBorderColorHex) ? "#00ADEF" : CurrentUser.AvatarBorderColorHex;
                IsAdminOrSuperAdmin = CurrentUser.Role == UserRole.Admin || CurrentUser.Role == UserRole.SuperAdmin;
            }
        }

        private void OnCartCountChanged(int count)
        {
            CartItemCount = count;
            HasCartItems = count > 0;
        }

        [RelayCommand]
        public void OpenStore()
        {
            ActiveTab = "Store";
            RequestOpenStore?.Invoke();
        }

        [RelayCommand]
        public void OpenLibrary()
        {
            ActiveTab = "Library";
            RequestOpenLibrary?.Invoke();
        }

        [RelayCommand]
        public void OpenAdmin()
        {
            ActiveTab = "Admin";
            RequestOpenAdmin?.Invoke();
        }

        [RelayCommand]
        public void OpenCart()
        {
            ActiveTab = "Cart";
            RequestOpenCart?.Invoke();
        }

        [RelayCommand]
        public void OpenProfile()
        {
            ActiveTab = "Profile";
            RequestOpenProfile?.Invoke();
        }

        [RelayCommand]
        public void Logout()
        {
            _userSession.Clear();
            RequestLogout?.Invoke();
        }
    }
}
