using Microsoft.Extensions.DependencyInjection;
using NovaGames.Core.Entities;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Models.DTOs;
using NovaGames.UI.Services;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace NovaGames.UI.Views
{
    public partial class AdminView : UserControl
    {
        private readonly GameApiService _gameService;
        private readonly UserApiService _userService;
        private readonly AuditLogApiService _auditLogService;
        private readonly DeveloperApiService _developerService;
        private readonly AuthApiService _authService;
        private readonly UserSession _userSession;
        private readonly ILogger _logger;

        private List<AdminGameSubmissionDto> _allCatalogGames = new();
        private List<User> _allUsers = new();
        private User? _selectedUser = null;

        private int _auditCurrentPage = 1;
        private int _auditTotalPages = 1;
        private const int AuditPageSize = 25;
        private bool _isUpdatingAuditActionCombo = false;

        public AdminView()
        {
            InitializeComponent();
            _gameService = App.AppHost!.Services.GetRequiredService<GameApiService>();
            _userService = App.AppHost!.Services.GetRequiredService<UserApiService>();
            _auditLogService = App.AppHost!.Services.GetRequiredService<AuditLogApiService>();
            _developerService = App.AppHost!.Services.GetRequiredService<DeveloperApiService>();
            _authService = App.AppHost!.Services.GetRequiredService<AuthApiService>();
            _userSession = App.AppHost!.Services.GetRequiredService<UserSession>();
            _logger = App.AppHost!.Services.GetRequiredService<ILogger>();

            this.Loaded += (s, e) =>
            {
                if (rbTabGames.IsChecked == true) MoveIndicatorTo(rbTabGames);
                else if (rbTabRequests.IsChecked == true) MoveIndicatorTo(rbTabRequests);
                else if (rbTabUsers.IsChecked == true) MoveIndicatorTo(rbTabUsers);
                else if (rbTabAuditLogs.IsChecked == true) MoveIndicatorTo(rbTabAuditLogs);
            };

            this.IsVisibleChanged += (s, e) =>
            {
                if (this.IsVisible)
                {
                    if (rbTabGames.IsChecked == true) _ = LoadCatalogAsync();
                    else if (rbTabRequests.IsChecked == true) _ = LoadRequestsAsync();
                    else if (rbTabUsers.IsChecked == true) _ = LoadUsersAsync();
                    else if (rbTabAuditLogs.IsChecked == true) _ = LoadAuditLogsAsync();
                }
            };
        }

        // ================= ПЕРЕМИКАННЯ ВКЛАДОК =================

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            if (GamesContainer == null || RequestsContainer == null || UsersContainer == null || AuditLogsContainer == null) return;

            if (sender is RadioButton rb)
                MoveIndicatorTo(rb);

            GamesContainer.Visibility = Visibility.Collapsed;
            RequestsContainer.Visibility = Visibility.Collapsed;
            UsersContainer.Visibility = Visibility.Collapsed;
            AuditLogsContainer.Visibility = Visibility.Collapsed;

            UIElement? activePanel = null;

            if (rbTabGames.IsChecked == true)
            {
                GamesContainer.Visibility = Visibility.Visible;
                activePanel = GamesContainer;
                _ = LoadCatalogAsync();
            }
            else if (rbTabRequests.IsChecked == true)
            {
                RequestsContainer.Visibility = Visibility.Visible;
                activePanel = RequestsContainer;
                _ = LoadRequestsAsync();
            }
            else if (rbTabUsers.IsChecked == true)
            {
                UsersContainer.Visibility = Visibility.Visible;
                activePanel = UsersContainer;
                listAdminUsers.ItemsSource = null;
                _ = LoadUsersAsync();
            }
            else if (rbTabAuditLogs.IsChecked == true)
            {
                AuditLogsContainer.Visibility = Visibility.Visible;
                activePanel = AuditLogsContainer;
                _ = LoadAuditLogsAsync();
            }

            if (activePanel != null && IsLoaded)
            {
                activePanel.BeginAnimation(OpacityProperty,
                    new System.Windows.Media.Animation.DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(150))
                    {
                        EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
                    });
            }
        }

        // ================= ВКЛАДКА 1: КОНТРОЛЬ КАТАЛОГУ =================

        private async Task LoadCatalogAsync()
        {
            try
            {
                _allCatalogGames = await _developerService.GetAdminSubmissionsAsync("All");
                ApplyCatalogFilter();
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка завантаження каталогу для адмінки: {ex.Message}", LogType.ERROR);
            }
        }

        private void ApplyCatalogFilter()
        {
            if (listAdminGames == null || comboCatalogStatusFilter == null) return;

            string search = txtSearchGames?.Text?.Trim() ?? string.Empty;
            string statusTag = (comboCatalogStatusFilter.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";

            IEnumerable<AdminGameSubmissionDto> query = _allCatalogGames;

            query = statusTag switch
            {
                "Published" => query.Where(g => g.Status == GameStatus.Published && g.IsPublished),
                "Hidden" => query.Where(g => g.Status == GameStatus.Published && !g.IsPublished),
                "NeedsRevision" => query.Where(g => g.Status == GameStatus.NeedsRevision),
                "Removed" => query.Where(g => g.Status == GameStatus.Removed),
                _ => query
            };

            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(g =>
                    g.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    g.DeveloperDisplay.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    g.DisplayGenres.Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            var filtered = query.ToList();
            listAdminGames.ItemsSource = filtered;
            txtAdminCatalogCount.Text = $"({filtered.Count})";
            txtCatalogEmpty.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void TxtSearchGames_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyCatalogFilter();
        }

        private void ComboCatalogStatusFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyCatalogFilter();
        }

        private async void BtnRefreshCatalog_Click(object sender, RoutedEventArgs e)
        {
            await LoadCatalogAsync();
        }

        private void BtnPreviewGame_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not AdminGameSubmissionDto game) return;

            var preview = new AdminGamePreviewWindow(game)
            {
                Owner = Window.GetWindow(this)
            };

            if (preview.ShowDialog() == true && preview.RequestedOpenInStore)
            {
                var mainWindow = Window.GetWindow(this) as MainWindow;
                mainWindow?.NavigateToGameDetails(new DigitalGame { Id = game.Id });
            }
        }

        private async void BtnChangeDiscount_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not AdminGameSubmissionDto game) return;

            var input = new InputWindow(
                $"Введіть нову знижку у відсотках (0–99) для «{game.Title}»:",
                game.Discount.ToString("0"))
            { Owner = Window.GetWindow(this) };

            if (input.ShowDialog() != true) return;

            if (!decimal.TryParse(input.InputText?.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out decimal newDiscount) ||
                newDiscount < 0 || newDiscount > 99)
            {
                ShowInfoDialog("ВАЛІДАЦІЯ", "Введіть коректне число знижки від 0 до 99.", false);
                return;
            }

            btn.IsEnabled = false;
            try
            {
                var result = await _gameService.UpdateDiscountAsync(game.Id, newDiscount);
                ShowInfoDialog(result.Success ? "ЗНИЖКУ ОНОВЛЕНО" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadCatalogAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnTogglePublish_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not AdminGameSubmissionDto game) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _gameService.TogglePublishAsync(game.Id);
                ShowInfoDialog(result.Success ? "ПУБЛІКАЦІЮ ОНОВЛЕНО" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadCatalogAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnCatalogRequestRevision_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not AdminGameSubmissionDto game) return;

            var input = new InputWindow($"Вкажіть, що саме розробник має виправити в грі «{game.Title}»:", game.ModeratorFeedback ?? "")
            { Owner = Window.GetWindow(this) };

            if (input.ShowDialog() != true || string.IsNullOrWhiteSpace(input.InputText)) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _gameService.RequestRevisionAsync(game.Id, input.InputText.Trim());
                ShowInfoDialog(result.Success ? "ЗАПИТ НА ПРАВКИ НАДІСЛАНО" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadCatalogAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnRemoveGameWithReason_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not AdminGameSubmissionDto game) return;

            var input = new InputWindow($"Вкажіть причину видалення гри «{game.Title}» (її побачить розробник):", "")
            { Owner = Window.GetWindow(this) };

            if (input.ShowDialog() != true || string.IsNullOrWhiteSpace(input.InputText)) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _gameService.RemoveGameWithReasonAsync(game.Id, input.InputText.Trim());
                ShowInfoDialog(result.Success ? "ГРУ ВИДАЛЕНО З КАТАЛОГУ" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadCatalogAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        // ================= ВКЛАДКА 2: ЗАЯВКИ (ІГРИ + РОЗРОБНИКИ) =================

        private void RequestSubTab_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded || scrollGameSubmissions == null || scrollDevApps == null) return;

            bool isGames = rbSubTabGameSubmissions.IsChecked == true;
            scrollGameSubmissions.Visibility = isGames ? Visibility.Visible : Visibility.Collapsed;
            scrollDevApps.Visibility = isGames ? Visibility.Collapsed : Visibility.Visible;
            comboSubmissionStatusFilter.Visibility = isGames ? Visibility.Visible : Visibility.Collapsed;
            comboDevAppStatusFilter.Visibility = isGames ? Visibility.Collapsed : Visibility.Visible;

            _ = LoadRequestsAsync();
        }

        private void ComboRequestsFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || RequestsContainer.Visibility != Visibility.Visible) return;
            _ = LoadRequestsAsync();
        }

        private async void BtnRefreshRequests_Click(object sender, RoutedEventArgs e)
        {
            await LoadRequestsAsync();
        }

        private async Task LoadRequestsAsync()
        {
            if (txtRequestsLoading == null) return;

            txtRequestsLoading.Visibility = Visibility.Visible;
            txtRequestsEmpty.Visibility = Visibility.Collapsed;

            try
            {
                if (rbSubTabGameSubmissions.IsChecked == true)
                {
                    string statusTag = (comboSubmissionStatusFilter.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "PendingReview";
                    var submissions = await _developerService.GetAdminSubmissionsAsync(statusTag);
                    listGameSubmissions.ItemsSource = submissions;
                    txtRequestsCount.Text = $"({submissions.Count})";
                    txtRequestsEmpty.Visibility = submissions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                }
                else
                {
                    string statusTag = (comboDevAppStatusFilter.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Pending";
                    var apps = await _developerService.GetAdminApplicationsAsync(statusTag);
                    listDevApps.ItemsSource = apps;
                    txtRequestsCount.Text = $"({apps.Count})";
                    txtRequestsEmpty.Visibility = apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                }
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка завантаження заявок адмін-панелі: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                txtRequestsLoading.Visibility = Visibility.Collapsed;
            }
        }

        private async void BtnApproveSubmission_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not AdminGameSubmissionDto sub) return;

            var confirm = new ConfirmWindow(
                "СХВАЛЕННЯ ГРИ",
                $"Схвалити та опублікувати «{sub.Title}» у магазині NovaGames?",
                "ОПУБЛІКУВАТИ",
                "",
                true,
                "#00D26A",
                "ModernButtonStyle")
            { Owner = Window.GetWindow(this) };

            if (confirm.ShowDialog() != true) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _developerService.ApproveSubmissionAsync(sub.Id);
                ShowInfoDialog(result.Success ? "ГРУ ОПУБЛІКОВАНО" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadRequestsAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnSubmissionRevision_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not AdminGameSubmissionDto sub) return;

            var input = new InputWindow($"Вкажіть правки для розробника щодо гри «{sub.Title}»:", sub.ModeratorFeedback ?? "")
            { Owner = Window.GetWindow(this) };

            if (input.ShowDialog() != true || string.IsNullOrWhiteSpace(input.InputText)) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _developerService.RequestSubmissionRevisionAsync(sub.Id, input.InputText.Trim());
                ShowInfoDialog(result.Success ? "ПОВЕРНУТО НА ПРАВКИ" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadRequestsAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnRejectSubmission_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not AdminGameSubmissionDto sub) return;

            var input = new InputWindow($"Вкажіть причину відхилення гри «{sub.Title}» (напр. цензура, порушення правил):", "")
            { Owner = Window.GetWindow(this) };

            if (input.ShowDialog() != true || string.IsNullOrWhiteSpace(input.InputText)) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _developerService.RejectSubmissionAsync(sub.Id, input.InputText.Trim());
                ShowInfoDialog(result.Success ? "ЗАЯВКУ ВІДХИЛЕНО" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadRequestsAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnApproveDevApp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not DeveloperApplicationResponseDto app) return;

            var confirm = new ConfirmWindow(
                "СХВАЛЕННЯ РОЗРОБНИКА",
                $"Надати користувачу @{app.Username} (студія «{app.StudioName}») статус розробника?",
                "СХВАЛИТИ",
                "",
                true,
                "#00D26A",
                "ModernButtonStyle")
            { Owner = Window.GetWindow(this) };

            if (confirm.ShowDialog() != true) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _developerService.ApproveApplicationAsync(app.Id);
                ShowInfoDialog(result.Success ? "ЗАЯВКУ СХВАЛЕНО" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadRequestsAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnRejectDevApp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not DeveloperApplicationResponseDto app) return;

            var input = new InputWindow($"Вкажіть причину відхилення заявки від @{app.Username}:", "")
            { Owner = Window.GetWindow(this) };

            if (input.ShowDialog() != true || string.IsNullOrWhiteSpace(input.InputText)) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _developerService.RejectApplicationAsync(app.Id, input.InputText.Trim());
                ShowInfoDialog(result.Success ? "ЗАЯВКУ ВІДХИЛЕНО" : "ПОМИЛКА", result.Message, result.Success);
                if (result.Success)
                    await LoadRequestsAsync();
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        // ================= ВКЛАДКА 3: КОРИСТУВАЧІ (РОЛІ + МУЛЬТИ-РОЛЬ РОЗРОБНИКА) =================

        private async Task LoadUsersAsync()
        {
            try
            {
                var usersEnum = await _userService.GetAllUsersAsync();
                _allUsers = usersEnum.ToList();

                Application.Current.Dispatcher.Invoke(() =>
                {
                    ICollectionView view = CollectionViewSource.GetDefaultView(_allUsers);
                    view.Filter = AdminUsersFilter;
                    listAdminUsers.ItemsSource = view;
                });
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка завантаження користувачів: {ex.Message}", LogType.ERROR);
                MessageBox.Show($"Помилка завантаження користувачів: {ex.Message}", "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void TxtSearchUsers_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (listAdminUsers?.ItemsSource != null)
                CollectionViewSource.GetDefaultView(_allUsers).Refresh();
        }

        private void ComboAdminUserRoleFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || listAdminUsers?.ItemsSource == null) return;
            CollectionViewSource.GetDefaultView(_allUsers).Refresh();
        }

        private async void BtnRefreshUsers_Click(object sender, RoutedEventArgs e)
        {
            await LoadUsersAsync();
        }

        private bool AdminUsersFilter(object obj)
        {
            if (obj is User user)
            {
                string roleTag = (comboAdminUserRoleFilter?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";
                bool matchesRole = roleTag switch
                {
                    "Client" => user.Role == UserRole.Client,
                    "Moderator" => user.HasModeratorAccess(),
                    "Admin" => user.Role == UserRole.Admin || user.Role == UserRole.SuperAdmin,
                    "Developer" => user.IsDeveloper,
                    _ => true
                };

                if (!matchesRole) return false;

                string search = txtSearchUsers.Text?.Trim().ToLower() ?? string.Empty;
                if (string.IsNullOrEmpty(search)) return true;

                return user.Username.ToLower().Contains(search) ||
                       (!string.IsNullOrEmpty(user.Email) && user.Email.ToLower().Contains(search)) ||
                       user.Role.ToString().ToLower().Contains(search);
            }
            return false;
        }

        private void ListAdminUsers_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (listAdminUsers.SelectedItem is User selectedUser)
            {
                _selectedUser = selectedUser;

                txtNoUserSelected.Visibility = Visibility.Collapsed;
                panelUserActions.Visibility = Visibility.Visible;

                txtSelectedUsername.Text = selectedUser.Username;
                txtSelectedUserRole.Text = selectedUser.Role.ToString().ToUpper();

                // Мульти-роль розробника відображається і керується для будь-якого юзера
                UpdateSelectedUserDevUi(selectedUser);

                btnMakeAdmin.Visibility = Visibility.Collapsed;
                btnMakeModerator.Visibility = Visibility.Collapsed;
                btnRemovePrivileges.Visibility = Visibility.Collapsed;

                bool isSelf = _userSession.CurrentUser != null && selectedUser.Id == _userSession.CurrentUser.Id;
                bool isSuperAdmin = selectedUser.Role == UserRole.SuperAdmin;

                if (!isSelf && !isSuperAdmin)
                {
                    switch (selectedUser.Role)
                    {
                        case UserRole.Client:
                            btnMakeAdmin.Visibility = Visibility.Visible;
                            btnMakeModerator.Visibility = Visibility.Visible;
                            break;
                        case UserRole.Moderator:
                            btnMakeAdmin.Visibility = Visibility.Visible;
                            btnRemovePrivileges.Visibility = Visibility.Visible;
                            break;
                        case UserRole.Admin:
                            btnRemovePrivileges.Visibility = Visibility.Visible;
                            break;
                    }
                }
            }
            else
            {
                txtNoUserSelected.Text = "ОБЕРІТЬ КОРИСТУВАЧА ЗІ СПИСКУ";
                txtNoUserSelected.Visibility = Visibility.Visible;
                panelUserActions.Visibility = Visibility.Collapsed;
                _selectedUser = null;
            }
        }

        private void UpdateSelectedUserDevUi(User user)
        {
            if (user.IsDeveloper)
            {
                dotSelectedUserDev.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D26A"));
                txtSelectedUserDevStatus.Text = "Розробник: Активний";
                txtSelectedUserDevStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D26A"));
                borderSelectedUserDevBadge.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D26A"));

                btnToggleDeveloper.Content = "ЗАБРАТИ СТАТУС РОЗРОБНИКА";
                btnToggleDeveloper.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF5555"));
            }
            else
            {
                dotSelectedUserDev.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#777777"));
                txtSelectedUserDevStatus.Text = "Розробник: Ні";
                txtSelectedUserDevStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#AAAAAA"));
                borderSelectedUserDevBadge.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#333333"));

                btnToggleDeveloper.Content = "НАДАТИ СТАТУС РОЗРОБНИКА";
                btnToggleDeveloper.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00D26A"));
            }

            // Мульти-роль модератора керується для Admin та SuperAdmin
            bool canManageModFlag = user.Role == UserRole.Admin || user.Role == UserRole.SuperAdmin;
            borderSelectedUserModBadge.Visibility = canManageModFlag ? Visibility.Visible : Visibility.Collapsed;
            btnToggleModerator.Visibility = canManageModFlag ? Visibility.Visible : Visibility.Collapsed;

            if (canManageModFlag)
            {
                if (user.IsModerator)
                {
                    dotSelectedUserMod.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00ADEF"));
                    txtSelectedUserModStatus.Text = "Модератор: Активний";
                    txtSelectedUserModStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00ADEF"));
                    borderSelectedUserModBadge.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00ADEF"));

                    btnToggleModerator.Content = "ЗАБРАТИ ПРАВА МОДЕРАТОРА";
                    btnToggleModerator.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF5555"));
                }
                else
                {
                    dotSelectedUserMod.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#777777"));
                    txtSelectedUserModStatus.Text = "Модератор: Ні";
                    txtSelectedUserModStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#AAAAAA"));
                    borderSelectedUserModBadge.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#333333"));

                    btnToggleModerator.Content = "НАДАТИ ПРАВА МОДЕРАТОРА";
                    btnToggleModerator.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00ADEF"));
                }
            }
        }

        private async void BtnUserAction_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedUser == null) return;

            try
            {
                if (sender == btnMakeAdmin)
                {
                    await _userService.UpdateUserRoleAsync(_selectedUser.Id, UserRole.Admin);
                    _ = _logger?.LogAsync($"Адмін надав права Admin користувачу '{_selectedUser.Username}' (ID:{_selectedUser.Id})", LogType.INFO);
                }
                else if (sender == btnMakeModerator)
                {
                    await _userService.UpdateUserRoleAsync(_selectedUser.Id, UserRole.Moderator);
                    _ = _logger?.LogAsync($"Адмін надав права Moderator користувачу '{_selectedUser.Username}' (ID:{_selectedUser.Id})", LogType.INFO);
                }
                else if (sender == btnRemovePrivileges)
                {
                    await _userService.UpdateUserRoleAsync(_selectedUser.Id, UserRole.Client);
                    _ = _logger?.LogAsync($"Адмін забрав привілеї у '{_selectedUser.Username}' (ID:{_selectedUser.Id})", LogType.WARNING);
                }

                await LoadUsersAsync();
                panelUserActions.Visibility = Visibility.Collapsed;
                txtNoUserSelected.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка зміни ролі користувача ID:{_selectedUser.Id}: {ex.Message}", LogType.ERROR);
                ShowInfoDialog("ПОМИЛКА", ex.Message, false);
            }
        }

        private async void BtnToggleDeveloper_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedUser == null) return;

            bool newFlag = !_selectedUser.IsDeveloper;
            int targetUserId = _selectedUser.Id;
            string targetUsername = _selectedUser.Username;

            btnToggleDeveloper.IsEnabled = false;
            try
            {
                await _userService.UpdateDeveloperStatusAsync(targetUserId, newFlag);

                // Якщо адмін змінив статус розробника самому собі — оновлюємо JWT і вкладку в хедері одразу
                if (_userSession.CurrentUser != null && _userSession.CurrentUser.Id == targetUserId)
                {
                    await _authService.RefreshTokensAsync();
                    _userSession.NotifyUserUpdated();
                }

                ShowInfoDialog("СТАТУС РОЗРОБНИКА ОНОВЛЕНО",
                    newFlag
                        ? $"Користувачу {targetUsername} надано мульти-роль розробника."
                        : $"У користувача {targetUsername} вимкнено статус розробника.",
                    true);

                await LoadUsersAsync();
                var refreshed = _allUsers.FirstOrDefault(u => u.Id == targetUserId);
                if (refreshed != null)
                {
                    _selectedUser = refreshed;
                    UpdateSelectedUserDevUi(refreshed);
                }
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка зміни статусу розробника ID:{targetUserId}: {ex.Message}", LogType.ERROR);
                ShowInfoDialog("ПОМИЛКА", ex.Message, false);
            }
            finally
            {
                btnToggleDeveloper.IsEnabled = true;
            }
        }

        private async void BtnToggleModerator_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedUser == null) return;

            bool newFlag = !_selectedUser.IsModerator;
            int targetUserId = _selectedUser.Id;
            string targetUsername = _selectedUser.Username;

            btnToggleModerator.IsEnabled = false;
            try
            {
                await _userService.UpdateModeratorStatusAsync(targetUserId, newFlag);

                // Якщо адмін змінив права модератора самому собі — оновлюємо JWT і вкладку в хедері одразу
                if (_userSession.CurrentUser != null && _userSession.CurrentUser.Id == targetUserId)
                {
                    await _authService.RefreshTokensAsync();
                    _userSession.NotifyUserUpdated();
                }

                ShowInfoDialog("ПРАВА МОДЕРАТОРА ОНОВЛЕНО",
                    newFlag
                        ? $"Адміністратору {targetUsername} надано доступ до вкладки модерації."
                        : $"У адміністратора {targetUsername} знято права модератора.",
                    true);

                await LoadUsersAsync();
                var refreshed = _allUsers.FirstOrDefault(u => u.Id == targetUserId);
                if (refreshed != null)
                {
                    _selectedUser = refreshed;
                    UpdateSelectedUserDevUi(refreshed);
                }
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка зміни прав модератора ID:{targetUserId}: {ex.Message}", LogType.ERROR);
                ShowInfoDialog("ПОМИЛКА", ex.Message, false);
            }
            finally
            {
                btnToggleModerator.IsEnabled = true;
            }
        }

        // ================= ВКЛАДКА 4: АУДИТ-ЛОГИ =================

        private (string? ActionType, int? UserId, string? Search, DateTime? DateFrom, DateTime? DateTo) ReadAuditFilters()
        {
            string? selectedAction = null;
            if (comboAuditAction?.SelectedItem is ComboBoxItem cbi && cbi.Tag is string tag && tag != "ALL")
                selectedAction = tag;

            int? parsedUserId = null;
            if (!string.IsNullOrWhiteSpace(txtAuditUserId?.Text) && int.TryParse(txtAuditUserId.Text.Trim(), out int uid))
                parsedUserId = uid;

            string? search = string.IsNullOrWhiteSpace(txtAuditSearch?.Text) ? null : txtAuditSearch.Text.Trim();
            DateTime? dateFrom = dpAuditFrom?.SelectedDate;
            DateTime? dateTo = dpAuditTo?.SelectedDate;

            return (selectedAction, parsedUserId, search, dateFrom, dateTo);
        }

        private async Task LoadAuditLogsAsync()
        {
            if (gridAuditLogs == null) return;

            txtAuditLoading.Visibility = Visibility.Visible;
            txtAuditEmpty.Visibility = Visibility.Collapsed;

            try
            {
                var (actionType, userId, search, dateFrom, dateTo) = ReadAuditFilters();
                var response = await _auditLogService.GetLogsAsync(
                    actionType, userId, search, dateFrom, dateTo, _auditCurrentPage, AuditPageSize);

                _auditCurrentPage = response.Page;
                _auditTotalPages = Math.Max(1, response.TotalPages);

                PopulateAuditActionCombo(response.AvailableActionTypes, actionType);

                gridAuditLogs.ItemsSource = response.Items;
                txtAuditTotalBadge.Text = $"({response.TotalCount})";

                if (response.TotalCount == 0)
                {
                    txtAuditRangeInfo.Text = "Показано 0 із 0 записів";
                    txtAuditEmpty.Visibility = Visibility.Visible;
                }
                else
                {
                    int fromIdx = ((_auditCurrentPage - 1) * AuditPageSize) + 1;
                    int toIdx = Math.Min(_auditCurrentPage * AuditPageSize, response.TotalCount);
                    txtAuditRangeInfo.Text = $"Показано {fromIdx}–{toIdx} із {response.TotalCount} записів";
                }

                txtAuditPageInfo.Text = $"Сторінка {_auditCurrentPage} з {_auditTotalPages}";
                btnAuditPrev.IsEnabled = _auditCurrentPage > 1;
                btnAuditNext.IsEnabled = _auditCurrentPage < _auditTotalPages;
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка завантаження аудит-логів: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                txtAuditLoading.Visibility = Visibility.Collapsed;
            }
        }

        private void PopulateAuditActionCombo(List<string> actionTypes, string? currentSelectedTag)
        {
            if (comboAuditAction == null) return;

            _isUpdatingAuditActionCombo = true;
            try
            {
                comboAuditAction.Items.Clear();
                var allItem = new ComboBoxItem { Content = "Усі події", Tag = "ALL" };
                comboAuditAction.Items.Add(allItem);

                ComboBoxItem toSelect = allItem;
                foreach (var code in actionTypes)
                {
                    string label = AuditLogItemDto.FormatActionLabel(code);
                    string display = label.Equals(code, StringComparison.OrdinalIgnoreCase)
                        ? code
                        : $"{label} ({code})";

                    var item = new ComboBoxItem { Content = display, Tag = code };
                    comboAuditAction.Items.Add(item);

                    if (!string.IsNullOrEmpty(currentSelectedTag) &&
                        code.Equals(currentSelectedTag, StringComparison.OrdinalIgnoreCase))
                    {
                        toSelect = item;
                    }
                }

                comboAuditAction.SelectedItem = toSelect;
            }
            finally
            {
                _isUpdatingAuditActionCombo = false;
            }
        }

        private async void BtnRefreshAuditLogs_Click(object sender, RoutedEventArgs e)
        {
            await LoadAuditLogsAsync();
        }

        private async void BtnApplyAuditFilter_Click(object sender, RoutedEventArgs e)
        {
            _auditCurrentPage = 1;
            await LoadAuditLogsAsync();
        }

        private async void BtnResetAuditFilter_Click(object sender, RoutedEventArgs e)
        {
            txtAuditSearch.Text = string.Empty;
            txtAuditUserId.Text = string.Empty;
            dpAuditFrom.SelectedDate = null;
            dpAuditTo.SelectedDate = null;

            _isUpdatingAuditActionCombo = true;
            if (comboAuditAction.Items.Count > 0)
                comboAuditAction.SelectedIndex = 0;
            _isUpdatingAuditActionCombo = false;

            _auditCurrentPage = 1;
            await LoadAuditLogsAsync();
        }

        private async void ComboAuditAction_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingAuditActionCombo || !IsLoaded || AuditLogsContainer.Visibility != Visibility.Visible)
                return;

            _auditCurrentPage = 1;
            await LoadAuditLogsAsync();
        }

        private async void AuditFilter_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                _auditCurrentPage = 1;
                await LoadAuditLogsAsync();
            }
        }

        private async void BtnAuditPrev_Click(object sender, RoutedEventArgs e)
        {
            if (_auditCurrentPage <= 1) return;
            _auditCurrentPage--;
            await LoadAuditLogsAsync();
        }

        private async void BtnAuditNext_Click(object sender, RoutedEventArgs e)
        {
            if (_auditCurrentPage >= _auditTotalPages) return;
            _auditCurrentPage++;
            await LoadAuditLogsAsync();
        }

        private async void BtnExportAuditCsv_Click(object sender, RoutedEventArgs e)
        {
            var saveDialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Експорт аудит-логів",
                Filter = "CSV файли (*.csv)|*.csv",
                FileName = $"novagames_audit_logs_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };

            if (saveDialog.ShowDialog() != true) return;

            btnExportAuditCsv.IsEnabled = false;
            try
            {
                var (actionType, userId, search, dateFrom, dateTo) = ReadAuditFilters();
                var (success, bytes, errorMessage) = await _auditLogService.ExportCsvAsync(
                    actionType, userId, search, dateFrom, dateTo);

                if (success && bytes != null)
                {
                    await File.WriteAllBytesAsync(saveDialog.FileName, bytes);
                    ShowInfoDialog("ЕКСПОРТ ЗАВЕРШЕНО", $"Аудит-логи успішно збережено у файл:\n{saveDialog.FileName}", true);
                }
                else
                {
                    ShowInfoDialog("ПОМИЛКА ЕКСПОРТУ",
                        string.IsNullOrWhiteSpace(errorMessage) ? "Не вдалося експортувати логи." : errorMessage,
                        false);
                }
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка експорту CSV аудит-логів: {ex.Message}", LogType.ERROR);
                MessageBox.Show($"Помилка збереження файлу: {ex.Message}", "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnExportAuditCsv.IsEnabled = true;
            }
        }

        // ================= АНІМАЦІЯ ТА ДІАЛОГИ =================

        private void MoveIndicatorTo(UIElement target)
        {
            if (target == null || !target.IsVisible || !this.IsLoaded) return;

            double targetWidth = target.RenderSize.Width;
            Point relativeLocation = target.TranslatePoint(new Point(0, 0), AdminNavGrid);

            var moveAnimation = new System.Windows.Media.Animation.DoubleAnimation()
            {
                To = relativeLocation.X,
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new System.Windows.Media.Animation.CubicEase() { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };

            var resizeAnimation = new System.Windows.Media.Animation.DoubleAnimation()
            {
                To = targetWidth,
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new System.Windows.Media.Animation.CubicEase() { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };

            AdminIndicatorTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, moveAnimation);
            AdminSlidingIndicator.BeginAnimation(FrameworkElement.WidthProperty, resizeAnimation);
        }

        private void ShowInfoDialog(string header, string message, bool isSuccess)
        {
            var dlg = new ConfirmWindow(
                header,
                message,
                "ЗРОЗУМІЛО",
                "",
                false,
                isSuccess ? "#00ADEF" : "#FF5555",
                isSuccess ? "ModernButtonStyle" : "DialogRedButtonStyle")
            { Owner = Window.GetWindow(this) };
            dlg.ShowDialog();
        }
    }
}
