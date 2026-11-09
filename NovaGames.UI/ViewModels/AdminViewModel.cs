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
    public partial class AdminViewModel : ViewModelBase
    {
        private readonly GameApiService _gameService;
        private readonly UserApiService _userService;
        private readonly UserSession _userSession;
        private readonly ILogger _logger;

        private List<Game> _allGames = new();
        private List<User> _allUsers = new();

        [ObservableProperty]
        private ObservableCollection<Game> _displayGames = new();

        [ObservableProperty]
        private ObservableCollection<User> _displayUsers = new();

        [ObservableProperty]
        private Game? _selectedGame;

        [ObservableProperty]
        private User? _selectedUser;

        [ObservableProperty]
        private string _searchGameText = string.Empty;

        [ObservableProperty]
        private string _searchUserText = string.Empty;

        [ObservableProperty]
        private bool _isGamesTabSelected = true;

        [ObservableProperty]
        private bool _isUsersTabSelected;

        [ObservableProperty]
        private bool _isLoading;

        public AdminViewModel(GameApiService gameService, UserApiService userService, UserSession userSession, ILogger logger)
        {
            _gameService = gameService;
            _userService = userService;
            _userSession = userSession;
            _logger = logger;
        }

        [RelayCommand]
        public async Task LoadGamesAsync()
        {
            IsLoading = true;
            try
            {
                _allGames = await _gameService.GetAllGamesAsync(forAdmin: true);
                FilterGames();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження ігор в адмінці: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        public async Task LoadUsersAsync()
        {
            IsLoading = true;
            try
            {
                _allUsers = await _userService.GetAllUsersAsync();
                FilterUsers();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження користувачів в адмінці: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                IsLoading = false;
            }
        }

        partial void OnSearchGameTextChanged(string value)
        {
            FilterGames();
        }

        partial void OnSearchUserTextChanged(string value)
        {
            FilterUsers();
        }

        private void FilterGames()
        {
            var filtered = _allGames.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(SearchGameText))
            {
                filtered = filtered.Where(g => g.Title.Contains(SearchGameText, StringComparison.OrdinalIgnoreCase));
            }
            DisplayGames = new ObservableCollection<Game>(filtered.OrderBy(g => g.Title));
        }

        private void FilterUsers()
        {
            var filtered = _allUsers.AsEnumerable();
            if (!string.IsNullOrWhiteSpace(SearchUserText))
            {
                filtered = filtered.Where(u => u.Username.Contains(SearchUserText, StringComparison.OrdinalIgnoreCase) ||
                                               (!string.IsNullOrEmpty(u.Email) && u.Email.Contains(SearchUserText, StringComparison.OrdinalIgnoreCase)));
            }
            DisplayUsers = new ObservableCollection<User>(filtered.OrderBy(u => u.Username));
        }

        [RelayCommand]
        public async Task UpdateRoleAsync((int UserId, UserRole NewRole) args)
        {
            try
            {
                await _userService.UpdateUserRoleAsync(args.UserId, args.NewRole);
                await LoadUsersAsync();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка оновлення ролі: {ex.Message}", LogType.ERROR);
            }
        }

        [RelayCommand]
        public async Task BlockUserAsync(int userId)
        {
            try
            {
                await _userService.BlockUserAsync(userId);
                await LoadUsersAsync();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка блокування: {ex.Message}", LogType.ERROR);
            }
        }

        [RelayCommand]
        public async Task DeleteGameAsync(int gameId)
        {
            try
            {
                await _gameService.DeleteGameAsync(gameId);
                await LoadGamesAsync();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка видалення гри: {ex.Message}", LogType.ERROR);
            }
        }
    }
}
