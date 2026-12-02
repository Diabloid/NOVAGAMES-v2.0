using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using NovaGames.Core.Entities;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Models.DTOs;
using NovaGames.UI.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace NovaGames.UI.Views
{
    public class DeveloperGameCardItem
    {
        public Game SourceGame { get; }

        public int Id => SourceGame.Id;
        public string Title => SourceGame.Title;
        public string DeveloperNameDisplay => string.IsNullOrWhiteSpace(SourceGame.DeveloperName)
            ? "Студія не вказана"
            : SourceGame.DeveloperName;
        public string? DisplayCoverUrl => string.IsNullOrWhiteSpace(SourceGame.ImagePath) ? null : SourceGame.ImagePath;
        public string DisplayGenres => SourceGame.DisplayGenres;
        public string StatusLabel => AdminGameSubmissionDto.FormatGameStatusLabel(SourceGame.Status, SourceGame.IsPublished);
        public string StatusColorHex => AdminGameSubmissionDto.FormatGameStatusColor(SourceGame.Status, SourceGame.IsPublished);
        public string ProductTypeLabel => SourceGame switch
        {
            PhysicalGame => "Фізичне видання",
            SubscriptionGame => "Підписка Nova Pass",
            _ => "Цифрова гра"
        };
        public string PriceText => SourceGame.Discount > 0
            ? $"{SourceGame.FinalPrice:N2} ₴ (знижка {SourceGame.Discount:0}%)"
            : $"{SourceGame.Price:N2} ₴";

        public string BuildInfoText => SourceGame is DigitalGame dg
            ? (string.IsNullOrWhiteSpace(dg.GameZipUrl) ? "ZIP-білд не прикріплено" : $"Білд готовий ({dg.DownloadSize:0.##} ГБ)")
            : SourceGame is PhysicalGame pg
                ? $"На складі: {pg.StockQuantity?.ToString() ?? "∞"} шт."
                : SourceGame is SubscriptionGame sg
                    ? $"Термін: {sg.DurationMonths} міс."
                    : string.Empty;

        public bool CanEdit => SourceGame.CanDeveloperEdit();
        public bool CanSubmit => SourceGame.CanDeveloperSubmit();
        public bool CanDelete => SourceGame.CanDeveloperDelete();
        public bool IsPendingReview => SourceGame.Status == GameStatus.PendingReview;

        public string SubmitButtonText => SourceGame.Status == GameStatus.NeedsRevision
            ? "Подати повторно"
            : "Відправити на модерацію";

        public bool HasFeedback => !string.IsNullOrWhiteSpace(SourceGame.ModeratorFeedback);
        public string ModeratorFeedback => SourceGame.ModeratorFeedback ?? string.Empty;

        public string FeedbackHeaderText => SourceGame.Status switch
        {
            GameStatus.NeedsRevision => "ЗАУВАЖЕННЯ АДМІНІСТРАТОРА — ПОТРІБНІ ПРАВКИ",
            GameStatus.Rejected => "ПРИЧИНА ВІДХИЛЕННЯ ЗАЯВКИ",
            GameStatus.Removed => "ГРУ ВИДАЛЕНО АДМІНІСТРАТОРОМ — ПРИЧИНА",
            _ => "КОМЕНТАР АДМІНІСТРАТОРА"
        };

        public string FeedbackBgHex => SourceGame.Status == GameStatus.NeedsRevision ? "#2B2112" : "#2B1616";

        public DeveloperGameCardItem(Game game)
        {
            SourceGame = game;
        }
    }

    public partial class DeveloperPortalView : UserControl
    {
        private readonly DeveloperApiService _developerService;
        private readonly GameApiService _gameService;
        private readonly UserSession _userSession;
        private readonly ILogger? _logger;

        private List<Game> _myGames = new();
        public ObservableCollection<DeveloperGameCardItem> FilteredGames { get; } = new();

        private Game? _editingGame;
        private string? _pendingCoverPath;
        private string? _pendingIconPath;
        private string? _pendingZipPath;
        private List<string> _pendingScreenshotPaths = new();

        private string _currentCoverUrl = "/Assets/default_game.png";
        private string _currentIconUrl = "/Assets/default_icon.png";
        private List<string> _currentScreenshots = new();

        public DeveloperPortalView()
        {
            InitializeComponent();

            _developerService = App.AppHost!.Services.GetRequiredService<DeveloperApiService>();
            _gameService = App.AppHost!.Services.GetRequiredService<GameApiService>();
            _userSession = App.AppHost!.Services.GetRequiredService<UserSession>();
            _logger = App.AppHost.Services.GetService<ILogger>();

            listDeveloperGames.ItemsSource = FilteredGames;

            // Дозволяємо створювати підписки лише розробникам, які також є Admin/SuperAdmin
            var role = _userSession.CurrentUser?.Role;
            if (role == UserRole.Admin || role == UserRole.SuperAdmin)
            {
                cbiSubscription.Visibility = Visibility.Visible;
            }

            txtDeveloperName.Text = GetDefaultDeveloperName();

            this.Loaded += async (s, e) => await LoadMyGamesAsync();
        }

        private string GetDefaultDeveloperName()
        {
            var user = _userSession.CurrentUser;
            if (user == null) return string.Empty;
            return !string.IsNullOrWhiteSpace(user.DeveloperStudioName)
                ? user.DeveloperStudioName
                : user.Username;
        }

        public async Task LoadMyGamesAsync()
        {
            if (txtDevLoading == null) return;

            txtDevLoading.Visibility = Visibility.Visible;
            panelDevEmpty.Visibility = Visibility.Collapsed;

            try
            {
                _myGames = await _developerService.GetMyGamesAsync();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка завантаження ігор Порталу розробника: {ex.Message}", LogType.ERROR);
            }
            finally
            {
                txtDevLoading.Visibility = Visibility.Collapsed;
            }
        }

        private void ApplyFilter()
        {
            if (comboStatusFilter == null) return;

            string tag = (comboStatusFilter.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "All";
            IEnumerable<Game> query = _myGames;

            query = tag switch
            {
                "Draft" => query.Where(g => g.Status == GameStatus.Draft),
                "PendingReview" => query.Where(g => g.Status == GameStatus.PendingReview),
                "NeedsRevision" => query.Where(g => g.Status == GameStatus.NeedsRevision),
                "Published" => query.Where(g => g.Status == GameStatus.Published),
                "Closed" => query.Where(g => g.Status == GameStatus.Rejected || g.Status == GameStatus.Removed),
                _ => query
            };

            var items = query.Select(g => new DeveloperGameCardItem(g)).ToList();
            FilteredGames.Clear();
            foreach (var item in items)
                FilteredGames.Add(item);

            txtDevGamesCount.Text = $"({items.Count})";
            panelDevEmpty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ComboStatusFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ApplyFilter();
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadMyGamesAsync();
        }

        private void ComboProductType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (panelDigitalFields == null || panelPhysicalFields == null || panelSubscriptionFields == null) return;

            string tag = (comboProductType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Digital";
            panelDigitalFields.Visibility = tag == "Digital" ? Visibility.Visible : Visibility.Collapsed;
            panelPhysicalFields.Visibility = tag == "Physical" ? Visibility.Visible : Visibility.Collapsed;
            panelSubscriptionFields.Visibility = tag == "Subscription" ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnPickCover_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Title = "Оберіть обкладинку гри", Filter = "Зображення (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp" };
            if (dlg.ShowDialog() == true)
            {
                _pendingCoverPath = dlg.FileName;
                UpdateMediaSummary();
            }
        }

        private void BtnPickIcon_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Title = "Оберіть іконку гри", Filter = "Зображення (*.png;*.jpg;*.jpeg;*.ico)|*.png;*.jpg;*.jpeg;*.ico" };
            if (dlg.ShowDialog() == true)
            {
                _pendingIconPath = dlg.FileName;
                UpdateMediaSummary();
            }
        }

        private void BtnPickScreenshots_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Оберіть скріншоти гри",
                Filter = "Зображення (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp",
                Multiselect = true
            };
            if (dlg.ShowDialog() == true)
            {
                _pendingScreenshotPaths = dlg.FileNames.ToList();
                UpdateMediaSummary();
            }
        }

        private void BtnPickZip_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Title = "Оберіть ZIP-білд гри", Filter = "ZIP архів (*.zip)|*.zip" };
            if (dlg.ShowDialog() == true)
            {
                _pendingZipPath = dlg.FileName;
                txtZipUrl.Text = System.IO.Path.GetFileName(dlg.FileName);
            }
        }

        private void UpdateMediaSummary()
        {
            string coverState = !string.IsNullOrEmpty(_pendingCoverPath)
                ? "новий файл"
                : (_currentCoverUrl != "/Assets/default_game.png" ? "завантажено" : "за замовчуванням");

            string iconState = !string.IsNullOrEmpty(_pendingIconPath)
                ? "новий файл"
                : (_currentIconUrl != "/Assets/default_icon.png" ? "завантажено" : "за замовчуванням");

            int screenCount = _pendingScreenshotPaths.Count > 0 ? _pendingScreenshotPaths.Count : _currentScreenshots.Count;
            txtMediaSummary.Text = $"Обкладинка: {coverState} • Іконка: {iconState} • Скріншотів: {screenCount}";
        }

        private async void BtnSaveDraft_Click(object sender, RoutedEventArgs e)
        {
            string title = txtTitle.Text.Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                ShowDialog("ВАЛІДАЦІЯ", "Вкажіть назву продукту.", false);
                return;
            }

            if (!decimal.TryParse(txtPrice.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal price) || price < 0)
            {
                ShowDialog("ВАЛІДАЦІЯ", "Введіть коректну ціну (число >= 0).", false);
                return;
            }

            string developerName = string.IsNullOrWhiteSpace(txtDeveloperName.Text)
                ? GetDefaultDeveloperName()
                : txtDeveloperName.Text.Trim();

            var genres = txtGenres.Text
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            btnSaveDraft.IsEnabled = false;
            try
            {
                string coverUrl = _currentCoverUrl;
                string iconUrl = _currentIconUrl;
                var screenshots = new List<string>(_currentScreenshots);

                if (!string.IsNullOrEmpty(_pendingCoverPath))
                    coverUrl = await _gameService.UploadFileAsync(_pendingCoverPath, title, "cover");

                if (!string.IsNullOrEmpty(_pendingIconPath))
                    iconUrl = await _gameService.UploadFileAsync(_pendingIconPath, title, "icon");

                if (_pendingScreenshotPaths.Count > 0)
                {
                    screenshots.Clear();
                    foreach (var sPath in _pendingScreenshotPaths)
                    {
                        string uploaded = await _gameService.UploadFileAsync(sPath, title, "screenshot");
                        if (!string.IsNullOrWhiteSpace(uploaded))
                            screenshots.Add(uploaded);
                    }
                }

                string selectedType = (comboProductType.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Digital";
                Game model;

                if (selectedType == "Physical")
                {
                    double.TryParse(txtShippingWeight.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double weight);
                    int.TryParse(txtStockQuantity.Text, out int stock);
                    model = new PhysicalGame
                    {
                        ShippingWeight = weight > 0 ? weight : 0.5,
                        StockQuantity = Math.Max(0, stock)
                    };
                }
                else if (selectedType == "Subscription")
                {
                    int.TryParse(txtDurationMonths.Text, out int months);
                    model = new SubscriptionGame
                    {
                        DurationMonths = Math.Max(1, months),
                        IsAutoRenew = chkAutoRenew.IsChecked ?? true,
                        IncludesAllDigitalGames = chkIncludesAllDigital.IsChecked ?? true
                    };
                }
                else
                {
                    double.TryParse(txtDownloadSize.Text.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double sizeGb);
                    model = new DigitalGame
                    {
                        DownloadSize = Math.Max(0, sizeGb),
                        GameZipUrl = string.IsNullOrEmpty(_pendingZipPath) ? txtZipUrl.Text.Trim() : (_editingGame as DigitalGame)?.GameZipUrl ?? string.Empty,
                        Requirements = new GameRequirements
                        {
                            Minimum = new SystemRequirement
                            {
                                OS = txtMinOS.Text.Trim(),
                                Processor = txtMinCpu.Text.Trim(),
                                Memory = txtMinRam.Text.Trim(),
                                Graphics = txtMinGpu.Text.Trim(),
                                Storage = txtMinStorage.Text.Trim()
                            },
                            Recommended = new SystemRequirement
                            {
                                OS = txtRecOS.Text.Trim(),
                                Processor = txtRecCpu.Text.Trim(),
                                Memory = txtRecRam.Text.Trim(),
                                Graphics = txtRecGpu.Text.Trim(),
                                Storage = txtRecStorage.Text.Trim()
                            }
                        }
                    };
                }

                model.Title = title;
                model.DeveloperName = developerName;
                model.Description = txtDescription.Text.Trim();
                model.Price = price;
                model.Discount = _editingGame?.Discount ?? 0;
                model.Genres = genres;
                model.Media = new GameMedia
                {
                    CoverUrl = coverUrl,
                    IconUrl = iconUrl,
                    Screenshots = screenshots
                };

                bool success;
                Game? savedGame;
                string errorMsg;

                if (_editingGame == null)
                {
                    (success, savedGame, errorMsg) = await _developerService.CreateDraftGameAsync(model);
                }
                else
                {
                    model.Id = _editingGame.Id;
                    (success, savedGame, errorMsg) = await _developerService.UpdateDraftGameAsync(_editingGame.Id, model);
                }

                if (!success || savedGame == null)
                {
                    ShowDialog("ПОМИЛКА ЗБЕРЕЖЕННЯ", errorMsg, false);
                    return;
                }

                // Якщо обрано новий ZIP-архів для цифрової гри — завантажуємо його на сервер
                if (savedGame is DigitalGame && !string.IsNullOrEmpty(_pendingZipPath))
                {
                    await _gameService.UploadGameArchiveAsync(savedGame.Id, _pendingZipPath);
                }

                ShowDialog("ЗБЕРЕЖЕНО",
                    _editingGame == null
                        ? $"Чернетку «{savedGame.Title}» створено! Тепер ви можете відправити її на модерацію."
                        : $"Зміни для «{savedGame.Title}» збережено.",
                    true);

                ResetForm();
                await LoadMyGamesAsync();
            }
            catch (Exception ex)
            {
                _ = _logger?.LogAsync($"Помилка збереження гри в Порталі розробника: {ex.Message}", LogType.ERROR);
                ShowDialog("ПОМИЛКА", $"Не вдалося зберегти гру: {ex.Message}", false);
            }
            finally
            {
                btnSaveDraft.IsEnabled = true;
            }
        }

        private void BtnEditGame_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not DeveloperGameCardItem item) return;

            var g = item.SourceGame;
            if (!g.CanDeveloperEdit())
            {
                ShowDialog("РЕДАГУВАННЯ ЗАБЛОКОВАНО", "Ця гра зараз недоступна для редагування (на модерації або вже опублікована).", false);
                return;
            }
            _editingGame = g;
            _pendingCoverPath = null;
            _pendingIconPath = null;
            _pendingZipPath = null;
            _pendingScreenshotPaths.Clear();

            txtDevFormTitle.Text = $"РЕДАГУВАННЯ: {g.Title}";
            txtDevFormTitle.Foreground = new System.Windows.Media.SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FFB900"));
            btnSaveDraft.Content = "ЗБЕРЕГТИ ЗМІНИ";
            btnCancelEdit.Visibility = Visibility.Visible;

            txtTitle.Text = g.Title;
            txtDeveloperName.Text = string.IsNullOrWhiteSpace(g.DeveloperName) ? GetDefaultDeveloperName() : g.DeveloperName;
            txtPrice.Text = g.Price.ToString(CultureInfo.InvariantCulture);
            txtGenres.Text = string.Join(", ", g.Genres ?? new List<string>());
            txtDescription.Text = g.Description;

            _currentCoverUrl = g.Media?.CoverUrl ?? "/Assets/default_game.png";
            _currentIconUrl = g.Media?.IconUrl ?? "/Assets/default_icon.png";
            _currentScreenshots = g.Media?.Screenshots?.ToList() ?? new List<string>();
            UpdateMediaSummary();

            comboProductType.IsEnabled = false;
            if (g is PhysicalGame pg)
            {
                comboProductType.SelectedIndex = 1;
                txtShippingWeight.Text = pg.ShippingWeight.ToString(CultureInfo.InvariantCulture);
                txtStockQuantity.Text = (pg.StockQuantity ?? 0).ToString();
            }
            else if (g is SubscriptionGame sg)
            {
                comboProductType.SelectedIndex = 2;
                txtDurationMonths.Text = sg.DurationMonths.ToString();
                chkAutoRenew.IsChecked = sg.IsAutoRenew;
                chkIncludesAllDigital.IsChecked = sg.IncludesAllDigitalGames;
            }
            else if (g is DigitalGame dg)
            {
                comboProductType.SelectedIndex = 0;
                txtDownloadSize.Text = dg.DownloadSize.ToString(CultureInfo.InvariantCulture);
                txtZipUrl.Text = dg.GameZipUrl ?? string.Empty;

                var req = dg.Requirements ?? new GameRequirements();
                var min = req.Minimum ?? new SystemRequirement();
                var rec = req.Recommended ?? new SystemRequirement();
                txtMinOS.Text = min.OS;
                txtMinCpu.Text = min.Processor;
                txtMinRam.Text = min.Memory;
                txtMinGpu.Text = min.Graphics;
                txtMinStorage.Text = min.Storage;
                txtRecOS.Text = rec.OS;
                txtRecCpu.Text = rec.Processor;
                txtRecRam.Text = rec.Memory;
                txtRecGpu.Text = rec.Graphics;
                txtRecStorage.Text = rec.Storage;
            }
        }

        private void BtnCancelEdit_Click(object sender, RoutedEventArgs e)
        {
            ResetForm();
        }

        private async void BtnSubmitForReview_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not DeveloperGameCardItem item) return;

            var g = item.SourceGame;
            if (!g.CanDeveloperSubmit())
            {
                ShowDialog("НЕДОСТУПНО", "Подати на модерацію можна лише чернетку або гру після правок.", false);
                return;
            }

            // Попередня перевірка обов'язкових полів ще до вікна підтвердження
            var missingFields = new List<string>();
            if (string.IsNullOrWhiteSpace(g.Title)) missingFields.Add("назву гри");
            if (string.IsNullOrWhiteSpace(g.Description)) missingFields.Add("опис гри");
            if (g.Genres == null || g.Genres.Count == 0) missingFields.Add("хоча б один жанр");

            if (missingFields.Count > 0)
            {
                ShowDialog(
                    "НЕ ЗАПОВНЕНО ОБОВ'ЯЗКОВІ ПОЛЯ",
                    $"Перед відправкою на модерацію заповніть: {string.Join(", ", missingFields)}.\nНатисніть «Редагувати», доповніть дані та збережіть зміни.",
                    false);
                return;
            }

            var confirm = new ConfirmWindow(
                "ВІДПРАВКА НА МОДЕРАЦІЮ",
                $"Надіслати «{item.Title}» адміністратору на перевірку?",
                "ВІДПРАВИТИ",
                "Під час розгляду редагування буде тимчасово заблоковано. Після схвалення гра автоматично з'явиться в магазині.",
                true,
                "#00ADEF",
                "ModernButtonStyle")
            { Owner = Window.GetWindow(this) };

            if (confirm.ShowDialog() != true) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _developerService.SubmitGameForReviewAsync(item.Id);
                ShowDialog(result.Success ? "ВІДПРАВЛЕНО" : "ПОМИЛКА", result.Message, result.Success);

                if (result.Success)
                {
                    if (_editingGame?.Id == item.Id) ResetForm();
                    await LoadMyGamesAsync();
                }
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private async void BtnDeleteGame_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not DeveloperGameCardItem item) return;

            var confirm = new ConfirmWindow(
                "ВИДАЛЕННЯ ПРОДУКТУ",
                $"Ви дійсно хочете остаточно видалити «{item.Title}» зі свого списку?",
                "ВИДАЛИТИ")
            { Owner = Window.GetWindow(this) };

            if (confirm.ShowDialog() != true) return;

            btn.IsEnabled = false;
            try
            {
                var result = await _developerService.DeleteOwnDraftAsync(item.Id);
                ShowDialog(result.Success ? "ВИДАЛЕНО" : "ПОМИЛКА", result.Message, result.Success);

                if (result.Success)
                {
                    if (_editingGame?.Id == item.Id) ResetForm();
                    await LoadMyGamesAsync();
                }
            }
            finally
            {
                btn.IsEnabled = true;
            }
        }

        private void ResetForm()
        {
            _editingGame = null;
            _pendingCoverPath = null;
            _pendingIconPath = null;
            _pendingZipPath = null;
            _pendingScreenshotPaths.Clear();
            _currentCoverUrl = "/Assets/default_game.png";
            _currentIconUrl = "/Assets/default_icon.png";
            _currentScreenshots.Clear();

            txtDevFormTitle.Text = "НОВА ЧЕРНЕТКА ГРИ";
            txtDevFormTitle.Foreground = new System.Windows.Media.SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#00ADEF"));
            btnSaveDraft.Content = "ЗБЕРЕГТИ ЧЕРНЕТКУ";
            btnCancelEdit.Visibility = Visibility.Collapsed;

            comboProductType.IsEnabled = true;
            comboProductType.SelectedIndex = 0;

            txtTitle.Text = string.Empty;
            txtDeveloperName.Text = GetDefaultDeveloperName();
            txtPrice.Text = "0";
            txtGenres.Text = string.Empty;
            txtDescription.Text = string.Empty;
            txtDownloadSize.Text = "1.0";
            txtZipUrl.Text = string.Empty;
            txtShippingWeight.Text = "0.5";
            txtStockQuantity.Text = "10";
            txtDurationMonths.Text = "1";
            chkAutoRenew.IsChecked = true;
            chkIncludesAllDigital.IsChecked = true;

            txtMinOS.Text = txtMinCpu.Text = txtMinRam.Text = txtMinGpu.Text = txtMinStorage.Text = string.Empty;
            txtRecOS.Text = txtRecCpu.Text = txtRecRam.Text = txtRecGpu.Text = txtRecStorage.Text = string.Empty;
            UpdateMediaSummary();
        }

        private void ShowDialog(string header, string message, bool isSuccess)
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
