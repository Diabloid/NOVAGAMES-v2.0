using NovaGames.Core.Entities;
using NovaGames.UI.Models.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NovaGames.UI.Views
{
    public partial class AdminGamePreviewWindow : Window
    {
        private readonly AdminGameSubmissionDto _item;
        public bool RequestedOpenInStore { get; private set; }

        public AdminGamePreviewWindow(AdminGameSubmissionDto item)
        {
            InitializeComponent();
            _item = item;

            txtTitle.Text = item.Title;

            var statusBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(item.StatusColorHex));
            borderStatus.BorderBrush = statusBrush;
            dotStatus.Fill = statusBrush;
            txtStatus.Foreground = statusBrush;
            txtStatus.Text = item.StatusLabel;

            txtDeveloper.Text = $"Розробник: {item.DeveloperDisplay}";
            txtTypeAndGenres.Text = $"{item.ProductTypeLabel} • {item.DisplayGenres}";
            txtPriceInfo.Text = item.Discount > 0
                ? $"Ціна: {item.Price:N2} ₴  •  Знижка: {item.Discount:0}%  •  Фінальна: {item.FinalPrice:N2} ₴"
                : $"Ціна: {item.Price:N2} ₴  •  Знижка: 0%";

            if (item.ProductType == "Digital")
            {
                txtExtraMeta.Text = item.ZipStatusText;
                if (item.Requirements != null)
                {
                    string minText = FormatReq(item.Requirements.Minimum);
                    string recText = FormatReq(item.Requirements.Recommended);
                    if (!string.IsNullOrWhiteSpace(minText) || !string.IsNullOrWhiteSpace(recText))
                    {
                        txtMinReqs.Text = string.IsNullOrWhiteSpace(minText) ? "Не вказано" : minText;
                        txtRecReqs.Text = string.IsNullOrWhiteSpace(recText) ? "Не вказано" : recText;
                        panelRequirements.Visibility = Visibility.Visible;
                    }
                }
            }
            else if (item.ProductType == "Physical")
            {
                txtExtraMeta.Text = $"Вага: {item.ShippingWeightKg:0.##} кг  •  На складі: {(item.StockQuantity.HasValue ? item.StockQuantity.Value + " шт." : "Не обмежено")}";
            }
            else if (item.ProductType == "Subscription")
            {
                string scope = item.IncludesAllDigitalGames ? "весь цифровий каталог" : "вибраний пул ігор";
                txtExtraMeta.Text = $"Тривалість: {item.DurationMonths} міс.  •  Охоплення: {scope}";
            }

            txtDescription.Text = string.IsNullOrWhiteSpace(item.Description) ? "Опис не вказано." : item.Description;

            if (!string.IsNullOrWhiteSpace(item.DisplayCoverUrl))
            {
                try
                {
                    imgCoverBrush.ImageSource = new BitmapImage(new Uri(item.DisplayCoverUrl, UriKind.RelativeOrAbsolute));
                }
                catch { }
            }

            if (item.Screenshots != null && item.Screenshots.Any())
            {
                listScreenshots.ItemsSource = item.Screenshots;
                panelScreenshots.Visibility = Visibility.Visible;
            }

            if (item.HasFeedback)
            {
                txtFeedback.Text = item.ModeratorFeedback;
                panelFeedback.Visibility = Visibility.Visible;
            }

            if (item.Status == GameStatus.Published && item.IsPublished)
            {
                btnOpenInStore.Visibility = Visibility.Visible;
            }
        }

        private static string FormatReq(SystemRequirement? req)
        {
            if (req == null) return string.Empty;
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(req.OS)) lines.Add($"ОС: {req.OS}");
            if (!string.IsNullOrWhiteSpace(req.Processor)) lines.Add($"CPU: {req.Processor}");
            if (!string.IsNullOrWhiteSpace(req.Memory)) lines.Add($"RAM: {req.Memory}");
            if (!string.IsNullOrWhiteSpace(req.Graphics)) lines.Add($"GPU: {req.Graphics}");
            if (!string.IsNullOrWhiteSpace(req.Storage)) lines.Add($"Диск: {req.Storage}");
            return string.Join("\n", lines);
        }

        private void BtnOpenInStore_Click(object sender, RoutedEventArgs e)
        {
            RequestedOpenInStore = true;
            DialogResult = true;
            Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
