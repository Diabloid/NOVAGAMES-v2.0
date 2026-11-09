using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovaGames.Core.Entities;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Models.DTOs;
using NovaGames.UI.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace NovaGames.UI.ViewModels
{
    public partial class GameDetailsViewModel : ViewModelBase
    {
        private readonly GameApiService _gameService;
        private readonly CartApiService _cartService;
        private readonly UserApiService _userService;
        private readonly UserSession _userSession;
        private readonly ILogger _logger;

        [ObservableProperty]
        private Game? _currentGame;

        [ObservableProperty]
        private ObservableCollection<ReviewResponseDto> _reviews = new();

        [ObservableProperty]
        private bool _isOwned;

        [ObservableProperty]
        private bool _isInCart;

        [ObservableProperty]
        private bool _hasUserReviewed;

        [ObservableProperty]
        private int _userRating = 5;

        [ObservableProperty]
        private string _userReviewText = string.Empty;

        [ObservableProperty]
        private bool _isLoading;

        public event Action<(bool Success, string Message)>? ReviewSubmitted;

        public GameDetailsViewModel(GameApiService gameService, CartApiService cartService, UserApiService userService, UserSession userSession, ILogger logger)
        {
            _gameService = gameService;
            _cartService = cartService;
            _userService = userService;
            _userSession = userSession;
            _logger = logger;
        }

        [RelayCommand]
        public async Task LoadGameDataAsync(int gameId)
        {
            IsLoading = true;
            try
            {
                var game = await _gameService.GetGameByIdAsync(gameId);
                if (game != null)
                {
                    CurrentGame = game;

                    // Перевіряємо володіння грою
                    var myLibrary = await _userService.GetLibraryGamesAsync();
                    IsOwned = myLibrary.Any(l => l.Id == gameId);

                    // Перевіряємо кошик
                    await _cartService.LoadMyCartIdsAsync();
                    IsInCart = _cartService.CartGameIds.Contains(gameId);

                    // Завантажуємо відгуки
                    await LoadReviewsAsync(gameId);
                }
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження деталей гри: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                IsLoading = false;
            }
        }

        public async Task LoadReviewsAsync(int gameId)
        {
            try
            {
                var reviews = await _gameService.GetReviewsForGameAsync(gameId);
                Reviews = new ObservableCollection<ReviewResponseDto>(reviews);

                if (_userSession.CurrentUser != null)
                {
                    HasUserReviewed = reviews.Any(r => r.Username.Equals(_userSession.CurrentUser.Username, StringComparison.OrdinalIgnoreCase));
                }
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження відгуків: {ex.Message}", LogType.ERROR);
            }
        }

        [RelayCommand]
        public async Task ToggleCartAsync()
        {
            if (CurrentGame == null) return;

            if (IsInCart)
            {
                bool removed = await _cartService.RemoveFromCartAsync(CurrentGame.Id);
                if (removed) IsInCart = false;
            }
            else
            {
                bool added = await _cartService.AddToCartAsync(CurrentGame.Id);
                if (added) IsInCart = true;
            }
        }

        [RelayCommand]
        public async Task SubmitReviewAsync()
        {
            if (CurrentGame == null || string.IsNullOrWhiteSpace(UserReviewText)) return;

            try
            {
                var dto = new CreateReviewDto
                {
                    ProductId = CurrentGame.Id,
                    Rating = UserRating,
                    Text = UserReviewText.Trim()
                };

                bool success = await _gameService.AddReviewAsync(dto);
                if (success)
                {
                    UserReviewText = string.Empty;
                    await LoadReviewsAsync(CurrentGame.Id);

                    // Оновлюємо оновлений рейтинг гри
                    var updatedGame = await _gameService.GetGameByIdAsync(CurrentGame.Id);
                    if (updatedGame != null)
                    {
                        CurrentGame.AverageRating = updatedGame.AverageRating;
                        CurrentGame.TotalReviews = updatedGame.TotalReviews;
                    }

                    ReviewSubmitted?.Invoke((true, "Відгук успішно опубліковано!"));
                }
                else
                {
                    ReviewSubmitted?.Invoke((false, "Не вдалося додати відгук. Перевірте, чи ви придбали цю гру."));
                }
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка додавання відгуку: {ex.Message}", LogType.ERROR);
                ReviewSubmitted?.Invoke((false, $"Помилка: {ex.Message}"));
            }
        }

        [RelayCommand]
        public async Task DeleteReviewAsync(int reviewId)
        {
            if (CurrentGame == null) return;

            try
            {
                bool success = await _gameService.DeleteReviewAsync(reviewId);
                if (success)
                {
                    await LoadReviewsAsync(CurrentGame.Id);
                    var updatedGame = await _gameService.GetGameByIdAsync(CurrentGame.Id);
                    if (updatedGame != null)
                    {
                        CurrentGame.AverageRating = updatedGame.AverageRating;
                        CurrentGame.TotalReviews = updatedGame.TotalReviews;
                    }
                }
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка видалення відгуку: {ex.Message}", LogType.ERROR);
            }
        }
    }
}
