using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovaGames.Core.Entities;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace NovaGames.UI.ViewModels
{
    public partial class StoreViewModel : ViewModelBase
    {
        private readonly GameApiService _gameService;
        private readonly CartApiService _cartService;
        private readonly UserApiService _userService;
        private readonly ILogger _logger;

        private List<Game> _allGames = new();

        [ObservableProperty]
        private ObservableCollection<Game> _displayGames = new();

        [ObservableProperty]
        private string _currentCategory = "All";

        [ObservableProperty]
        private string _currentSort = "Default";

        [ObservableProperty]
        private string _searchText = string.Empty;

        [ObservableProperty]
        private string _resultsCountText = "0 товарів";

        [ObservableProperty]
        private bool _isLoading;

        public event Action<Game>? RequestNavigateToDetails;

        public StoreViewModel(GameApiService gameService, CartApiService cartService, UserApiService userService, ILogger logger)
        {
            _gameService = gameService;
            _cartService = cartService;
            _userService = userService;
            _logger = logger;
        }

        [RelayCommand]
        public async Task LoadGamesAsync()
        {
            IsLoading = true;
            try
            {
                _allGames = await _gameService.GetAllGamesAsync();
                await _cartService.LoadMyCartIdsAsync();
                var libraryGames = await _userService.GetLibraryGamesAsync();

                var ownedGameIds = libraryGames.Select(g => g.Id).ToHashSet();

                foreach (var game in _allGames)
                {
                    game.IsInCart = _cartService.CartGameIds.Contains(game.Id);
                    game.IsOwned = ownedGameIds.Contains(game.Id);
                }

                ApplyFiltersAndSort();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження вітрини: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        public void SetCategory(string category)
        {
            CurrentCategory = category;
            ApplyFiltersAndSort();
        }

        [RelayCommand]
        public void SetSort(string sort)
        {
            CurrentSort = sort;
            ApplyFiltersAndSort();
        }

        partial void OnSearchTextChanged(string value)
        {
            ApplyFiltersAndSort();
        }

        public void ApplyFiltersAndSort()
        {
            var filtered = _allGames.AsEnumerable();

            if (CurrentCategory != "All")
            {
                filtered = filtered.Where(g =>
                    (CurrentCategory == "Digital" && g is DigitalGame) ||
                    (CurrentCategory == "Physical" && g is PhysicalGame) ||
                    (CurrentCategory == "Subscription" && g is SubscriptionGame));
            }

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                filtered = filtered.Where(g => g.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
            }

            var sorted = SortGames(filtered.ToList());
            DisplayGames = new ObservableCollection<Game>(sorted);
            ResultsCountText = $"{sorted.Count} {GetGameDeclension(sorted.Count)}";
        }

        private List<Game> SortGames(List<Game> games)
        {
            return CurrentSort switch
            {
                "PriceAsc" => games.OrderBy(g => g.FinalPrice).ToList(),
                "PriceDesc" => games.OrderByDescending(g => g.FinalPrice).ToList(),
                "NameAsc" => games.OrderBy(g => g.Title).ToList(),
                "RatingDesc" => games.OrderByDescending(g => g.AverageRating).ToList(),
                _ => games
            };
        }

        private static string GetGameDeclension(int count)
        {
            int lastDigit = count % 10;
            int lastTwoDigits = count % 100;

            if (lastTwoDigits >= 11 && lastTwoDigits <= 19) return "товарів";
            if (lastDigit == 1) return "товар";
            if (lastDigit >= 2 && lastDigit <= 4) return "товари";
            return "товарів";
        }

        [RelayCommand]
        public async Task ToggleCartAsync(Game? game)
        {
            if (game == null) return;

            if (game.IsInCart)
            {
                bool removed = await _cartService.RemoveFromCartAsync(game.Id);
                if (removed) game.IsInCart = false;
            }
            else
            {
                bool added = await _cartService.AddToCartAsync(game.Id);
                if (added) game.IsInCart = true;
            }
        }

        [RelayCommand]
        public void OpenGameDetails(Game? game)
        {
            if (game != null)
            {
                RequestNavigateToDetails?.Invoke(game);
            }
        }
    }
}
