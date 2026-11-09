using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
    public partial class LibraryViewModel : ViewModelBase
    {
        private readonly UserApiService _userService;
        private readonly GameInstallerService _installerService;
        private readonly ILogger _logger;

        private List<LibraryGameDto> _allGames = new();

        [ObservableProperty]
        private ObservableCollection<LibraryGameDto> _displayGames = new();

        [ObservableProperty]
        private ObservableCollection<string> _categories = new();

        [ObservableProperty]
        private LibraryGameDto? _selectedGame;

        [ObservableProperty]
        private string _selectedCategory = "Всі ігри";

        [ObservableProperty]
        private string _searchText = string.Empty;

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private bool _isGameRunning;

        public event Action<LibraryGameDto>? RequestOpenGameInStore;

        public LibraryViewModel(UserApiService userService, GameInstallerService installerService, ILogger logger)
        {
            _userService = userService;
            _installerService = installerService;
            _logger = logger;
        }

        [RelayCommand]
        public async Task LoadLibraryAsync()
        {
            IsLoading = true;
            try
            {
                _allGames = await _userService.GetLibraryGamesAsync();

                // Оновлюємо стан інсталяції для кожної гри
                foreach (var g in _allGames)
                {
                    g.IsInstalled = _installerService.IsGameInstalled(g.Title);
                }

                // Витягуємо унікальні категорії
                var cats = new List<string> { "Всі ігри" };
                var distinctCats = _allGames
                    .Select(g => string.IsNullOrWhiteSpace(g.Category) ? "Без категорії" : g.Category)
                    .Distinct()
                    .OrderBy(c => c);

                cats.AddRange(distinctCats);
                Categories = new ObservableCollection<string>(cats);

                ApplyFilter();

                if (SelectedGame == null && DisplayGames.Any())
                {
                    SelectedGame = DisplayGames.First();
                }
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження бібліотеки: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                IsLoading = false;
            }
        }

        partial void OnSearchTextChanged(string value)
        {
            ApplyFilter();
        }

        partial void OnSelectedCategoryChanged(string value)
        {
            ApplyFilter();
        }

        public void ApplyFilter()
        {
            var filtered = _allGames.AsEnumerable();

            if (SelectedCategory != "Всі ігри")
            {
                filtered = filtered.Where(g =>
                    (string.IsNullOrWhiteSpace(g.Category) ? "Без категорії" : g.Category) == SelectedCategory);
            }

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                filtered = filtered.Where(g => g.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
            }

            DisplayGames = new ObservableCollection<LibraryGameDto>(filtered.OrderBy(g => g.Title));
        }

        [RelayCommand]
        public async Task ChangeCategoryAsync((int ProductId, string NewCategory) args)
        {
            bool success = await _userService.ChangeGameCategoryAsync(args.ProductId, args.NewCategory);
            if (success)
            {
                var game = _allGames.FirstOrDefault(g => g.Id == args.ProductId);
                if (game != null) game.Category = args.NewCategory;
                await LoadLibraryAsync();
            }
        }

        [RelayCommand]
        public async Task RenameCategoryAsync((string OldCategory, string NewCategory) args)
        {
            bool success = await _userService.RenameCategoryAsync(args.OldCategory, args.NewCategory);
            if (success)
            {
                foreach (var g in _allGames.Where(g => g.Category == args.OldCategory))
                {
                    g.Category = args.NewCategory;
                }
                await LoadLibraryAsync();
            }
        }
    }
}
