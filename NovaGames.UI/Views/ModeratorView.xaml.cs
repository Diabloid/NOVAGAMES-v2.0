using Microsoft.Extensions.DependencyInjection;
using NovaGames.Core.Entities;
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
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NovaGames.UI.Views
{
    public partial class ModeratorView : UserControl
    {
        private readonly ModerationApiService _moderationService;
        private readonly UserSession _userSession;
        private readonly ILogger _logger;

        private List<ModerationUserDto> _allUsers = new();
        private ModerationUserDto? _selectedUser;
        private string _currentUserStatusFilter = "all";
        private string _currentReportStatusFilter = "Pending";

        public ModeratorView()
        {
            InitializeComponent();

            _moderationService = App.AppHost!.Services.GetRequiredService<ModerationApiService>();
            _userSession = App.AppHost!.Services.GetRequiredService<UserSession>();
            _logger = App.AppHost!.Services.GetRequiredService<ILogger>();

            this.Loaded += async (s, e) =>
            {
                if (rbTabUsers.IsChecked == true) MoveIndicatorTo(rbTabUsers);
                else if (rbTabReports.IsChecked == true) MoveIndicatorTo(rbTabReports);

                await RefreshCurrentTabAsync();
            };
        }

        public async Task RefreshCurrentTabAsync()
        {
            if (rbTabReports?.IsChecked == true)
            {
                await LoadReportsAsync();
            }
            else
            {
                await LoadUsersAsync();
            }
        }

        private async void Tab_Checked(object sender, RoutedEventArgs e)
        {
            if (UsersContainer == null || ReportsContainer == null) return;

            if (sender is RadioButton btn)
            {
                MoveIndicatorTo(btn);

                if (btn == rbTabUsers)
                {
                    UsersContainer.Visibility = Visibility.Visible;
                    ReportsContainer.Visibility = Visibility.Collapsed;
                    if (IsLoaded)
                        UsersContainer.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                    await LoadUsersAsync();
                }
                else if (btn == rbTabReports)
                {
                    UsersContainer.Visibility = Visibility.Collapsed;
                    ReportsContainer.Visibility = Visibility.Visible;
                    if (IsLoaded)
                        ReportsContainer.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                    await LoadReportsAsync();
                }
            }
        }

        private void MoveIndicatorTo(UIElement target)
        {
            if (target == null || !IsLoaded) return;

            double targetWidth = target.RenderSize.Width;
            if (targetWidth <= 0) return;

            Point relativeLocation = target.TranslatePoint(new Point(0, 0), ModNavGrid);

            var moveAnimation = new DoubleAnimation
            {
                To = relativeLocation.X,
                Duration = TimeSpan.FromMilliseconds(250),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            var resizeAnimation = new DoubleAnimation
            {
                To = targetWidth,
                Duration = TimeSpan.FromMilliseconds(250),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };

            ModIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, moveAnimation);
            ModSlidingIndicator.BeginAnimation(FrameworkElement.WidthProperty, resizeAnimation);
        }

        // ================= КОРИСТУВАЧІ =================

        private async Task LoadUsersAsync()
        {
            try
            {
                int? selectedId = _selectedUser?.Id;
                _allUsers = await _moderationService.GetUsersAsync(null, _currentUserStatusFilter);
                ApplyLocalUserSearch(selectedId);
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження користувачів у ModeratorView: {ex.Message}", LogType.ERROR);
            }
        }

        private void ApplyLocalUserSearch(int? preserveSelectedId = null)
        {
            if (listModUsers == null) return;

            string query = txtSearchUsers?.Text?.Trim() ?? string.Empty;
            var filtered = string.IsNullOrEmpty(query)
                ? _allUsers
                : _allUsers.Where(u =>
                    u.Username.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(u.Email) && u.Email.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            listModUsers.ItemsSource = filtered;

            if (preserveSelectedId.HasValue)
            {
                var found = filtered.FirstOrDefault(u => u.Id == preserveSelectedId.Value);
                if (found != null)
                {
                    listModUsers.SelectedItem = found;
                    UpdateSelectedUserPanel(found);
                    return;
                }
            }

            if (listModUsers.SelectedItem == null)
            {
                UpdateSelectedUserPanel(null);
            }
        }

        private void TxtSearchUsers_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyLocalUserSearch(_selectedUser?.Id);
        }

        private async void ComboUserStatusFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            if (comboUserStatusFilter.SelectedItem is ComboBoxItem item && item.Tag is string statusTag)
            {
                _currentUserStatusFilter = statusTag;
                await LoadUsersAsync();
            }
        }

        private async void BtnRefreshUsers_Click(object sender, RoutedEventArgs e)
        {
            await LoadUsersAsync();
        }

        private void ListModUsers_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (listModUsers.SelectedItem is ModerationUserDto user)
            {
                UpdateSelectedUserPanel(user);
            }
            else
            {
                UpdateSelectedUserPanel(null);
            }
        }

        private void UpdateSelectedUserPanel(ModerationUserDto? user)
        {
            _selectedUser = user;

            if (user == null)
            {
                panelNoUserSelected.Visibility = Visibility.Visible;
                panelUserActions.Visibility = Visibility.Collapsed;
                return;
            }

            panelNoUserSelected.Visibility = Visibility.Collapsed;
            panelUserActions.Visibility = Visibility.Visible;

            txtSelectedUsername.Text = user.Username;
            txtSelectedUserRole.Text = user.RoleLabel;
            try
            {
                txtSelectedUserRole.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(user.RoleColorHex));
            }
            catch { }

            // Інформація про активний бан
            if (user.IsBanned)
            {
                borderBanInfo.Visibility = Visibility.Visible;
                txtBanStatusHeader.Text = user.BanStatusText;
                txtBanReasonDetail.Text = $"Причина: {user.BanReason ?? "—"}";
            }
            else
            {
                borderBanInfo.Visibility = Visibility.Collapsed;
            }

            // Інформація про активний мут
            if (user.IsMuted)
            {
                borderMuteInfo.Visibility = Visibility.Visible;
                txtMuteStatusHeader.Text = user.MuteStatusText;
                txtMuteReasonDetail.Text = $"Причина: {user.MuteReason ?? "—"}";
            }
            else
            {
                borderMuteInfo.Visibility = Visibility.Collapsed;
            }

            var currentActor = _userSession.CurrentUser;
            bool canModerate = currentActor != null
                && currentActor.Id != user.Id
                && user.Role != UserRole.SuperAdmin
                && (int)currentActor.Role > (int)user.Role;

            txtHierarchyWarning.Visibility = canModerate ? Visibility.Collapsed : Visibility.Visible;

            btnBanUser.Visibility = user.IsBanned ? Visibility.Collapsed : Visibility.Visible;
            btnUnbanUser.Visibility = user.IsBanned ? Visibility.Visible : Visibility.Collapsed;
            btnMuteUser.Visibility = user.IsMuted ? Visibility.Collapsed : Visibility.Visible;
            btnUnmuteUser.Visibility = user.IsMuted ? Visibility.Visible : Visibility.Collapsed;

            btnBanUser.IsEnabled = canModerate;
            btnUnbanUser.IsEnabled = canModerate;
            btnMuteUser.IsEnabled = canModerate;
            btnUnmuteUser.IsEnabled = canModerate;
        }

        private async void BtnBanUser_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedUser == null) return;

            var dialog = new ModerationActionWindow(
                header: "БЛОКУВАННЯ КОРИСТУВАЧА",
                targetUsername: _selectedUser.Username,
                confirmButtonText: "ЗАБЛОКУВАТИ",
                accentColorHex: "#FF5555")
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() != true) return;

            var result = await _moderationService.BanUserAsync(
                _selectedUser.Id,
                dialog.SelectedDurationDays,
                dialog.SelectedDurationHours,
                dialog.ReasonText);

            ShowFeedbackDialog(result.Success ? "УСПІХ" : "ПОМИЛКА", result.Message, result.Success);

            if (result.Success)
            {
                await LoadUsersAsync();
            }
        }

        private async void BtnUnbanUser_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedUser == null) return;

            var confirm = new ConfirmWindow(
                header: "РОЗБЛОКУВАННЯ",
                message: $"Зняти блокування з акаунта {_selectedUser.Username}?",
                confirmBtnText: "РОЗБЛОКУВАТИ",
                warningText: "Користувач знову зможе увійти в систему.",
                showCancelButton: true,
                headerColorHex: "#00D26A",
                confirmBtnStyle: "ModernButtonStyle")
            {
                Owner = Window.GetWindow(this)
            };

            if (confirm.ShowDialog() != true) return;

            var result = await _moderationService.UnbanUserAsync(_selectedUser.Id);
            ShowFeedbackDialog(result.Success ? "УСПІХ" : "ПОМИЛКА", result.Message, result.Success);

            if (result.Success)
            {
                await LoadUsersAsync();
            }
        }

        private async void BtnMuteUser_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedUser == null) return;

            var dialog = new ModerationActionWindow(
                header: "МУТ КОРИСТУВАЧА",
                targetUsername: _selectedUser.Username,
                confirmButtonText: "ВИДАТИ МУТ",
                accentColorHex: "#D99100")
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() != true) return;

            var result = await _moderationService.MuteUserAsync(
                _selectedUser.Id,
                dialog.SelectedDurationDays,
                dialog.SelectedDurationHours,
                dialog.ReasonText);

            ShowFeedbackDialog(result.Success ? "УСПІХ" : "ПОМИЛКА", result.Message, result.Success);

            if (result.Success)
            {
                await LoadUsersAsync();
            }
        }

        private async void BtnUnmuteUser_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedUser == null) return;

            var confirm = new ConfirmWindow(
                header: "ЗНЯТТЯ МУТУ",
                message: $"Зняти обмеження відгуків для {_selectedUser.Username}?",
                confirmBtnText: "ЗНЯТИ МУТ",
                warningText: "Користувач знову зможе залишати відгуки.",
                showCancelButton: true,
                headerColorHex: "#00ADEF",
                confirmBtnStyle: "ModernButtonStyle")
            {
                Owner = Window.GetWindow(this)
            };

            if (confirm.ShowDialog() != true) return;

            var result = await _moderationService.UnmuteUserAsync(_selectedUser.Id);
            ShowFeedbackDialog(result.Success ? "УСПІХ" : "ПОМИЛКА", result.Message, result.Success);

            if (result.Success)
            {
                await LoadUsersAsync();
            }
        }

        // ================= СКАРГИ НА ВІДГУКИ =================

        private async Task LoadReportsAsync()
        {
            try
            {
                var reports = await _moderationService.GetReportsAsync(_currentReportStatusFilter);
                listReports.ItemsSource = reports;
                txtReportsCount.Text = $"({reports.Count})";

                bool isEmpty = reports.Count == 0;
                panelNoReports.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
                scrollReports.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження скарг у ModeratorView: {ex.Message}", LogType.ERROR);
            }
        }

        private async void ComboReportStatusFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            if (comboReportStatusFilter.SelectedItem is ComboBoxItem item && item.Tag is string statusTag)
            {
                _currentReportStatusFilter = statusTag;
                await LoadReportsAsync();
            }
        }

        private async void BtnRefreshReports_Click(object sender, RoutedEventArgs e)
        {
            await LoadReportsAsync();
        }

        private async void BtnDeleteReviewOnly_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not ReviewReportResponseDto report) return;

            var confirm = new ConfirmWindow(
                header: "ВИДАЛИТИ ВІДГУК",
                message: $"Видалити відгук користувача {report.ReportedUsername} та задовольнити скаргу?",
                confirmBtnText: "ВИДАЛИТИ",
                warningText: "Рейтинг гри буде перераховано автоматично.",
                showCancelButton: true,
                headerColorHex: "#00ADEF")
            {
                Owner = Window.GetWindow(this)
            };

            if (confirm.ShowDialog() != true) return;

            var result = await _moderationService.ResolveReportAsync(report.Id, new ResolveReportRequest
            {
                DeleteReview = true,
                MuteAuthor = false
            });

            ShowFeedbackDialog(result.Success ? "УСПІХ" : "ПОМИЛКА", result.Message, result.Success);
            if (result.Success) await LoadReportsAsync();
        }

        private async void BtnResolveAndMute_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not ReviewReportResponseDto report) return;

            var dialog = new ModerationActionWindow(
                header: "ВИДАЛИТИ ВІДГУК + МУТ АВТОРА",
                targetUsername: report.ReportedUsername,
                confirmButtonText: "ЗАСТОСУВАТИ",
                accentColorHex: "#FF5555",
                defaultReason: $"Порушення правил у відгуку: {report.Reason}")
            {
                Owner = Window.GetWindow(this)
            };

            if (dialog.ShowDialog() != true) return;

            var result = await _moderationService.ResolveReportAsync(report.Id, new ResolveReportRequest
            {
                DeleteReview = true,
                MuteAuthor = true,
                MuteDurationDays = dialog.SelectedDurationDays,
                MuteDurationHours = dialog.SelectedDurationHours,
                MuteReason = dialog.ReasonText
            });

            ShowFeedbackDialog(result.Success ? "УСПІХ" : "ПОМИЛКА", result.Message, result.Success);
            if (result.Success) await LoadReportsAsync();
        }

        private async void BtnDismissReport_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not ReviewReportResponseDto report) return;

            var confirm = new ConfirmWindow(
                header: "ВІДХИЛИТИ СКАРГУ",
                message: $"Відхилити скаргу #{report.Id} без видалення відгуку?",
                confirmBtnText: "ВІДХИЛИТИ",
                warningText: "Відгук залишиться на сторінці гри.",
                showCancelButton: true,
                headerColorHex: "#888888")
            {
                Owner = Window.GetWindow(this)
            };

            if (confirm.ShowDialog() != true) return;

            var result = await _moderationService.DismissReportAsync(report.Id);
            ShowFeedbackDialog(result.Success ? "УСПІХ" : "ПОМИЛКА", result.Message, result.Success);
            if (result.Success) await LoadReportsAsync();
        }

        private void ShowFeedbackDialog(string header, string message, bool isSuccess)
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
