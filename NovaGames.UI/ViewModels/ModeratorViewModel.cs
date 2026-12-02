using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Models.DTOs;
using NovaGames.UI.Services;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace NovaGames.UI.ViewModels
{
    public partial class ModeratorViewModel : ViewModelBase
    {
        private readonly ModerationApiService _moderationService;
        private readonly UserSession _userSession;
        private readonly ILogger _logger;

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private ObservableCollection<ModerationUserDto> _users = new();

        [ObservableProperty]
        private ModerationUserDto? _selectedUser;

        [ObservableProperty]
        private string _userSearchText = string.Empty;

        [ObservableProperty]
        private string _userStatusFilter = "all";

        [ObservableProperty]
        private ObservableCollection<ReviewReportResponseDto> _reports = new();

        [ObservableProperty]
        private string _reportStatusFilter = "Pending";

        public ModeratorViewModel(ModerationApiService moderationService, UserSession userSession, ILogger logger)
        {
            _moderationService = moderationService;
            _userSession = userSession;
            _logger = logger;
        }

        [RelayCommand]
        public async Task LoadUsersAsync()
        {
            try
            {
                IsLoading = true;
                var list = await _moderationService.GetUsersAsync(UserSearchText, UserStatusFilter);
                Users = new ObservableCollection<ModerationUserDto>(list);
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження користувачів модератором: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        public async Task LoadReportsAsync()
        {
            try
            {
                IsLoading = true;
                var list = await _moderationService.GetReportsAsync(ReportStatusFilter);
                Reports = new ObservableCollection<ReviewReportResponseDto>(list);
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження скарг модератором: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                IsLoading = false;
            }
        }
    }
}
