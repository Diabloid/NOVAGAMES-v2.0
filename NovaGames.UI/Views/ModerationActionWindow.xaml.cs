using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NovaGames.UI.Views
{
    public partial class ModerationActionWindow : Window
    {
        public int? SelectedDurationDays { get; private set; }
        public int? SelectedDurationHours { get; private set; }
        public string ReasonText { get; private set; } = string.Empty;

        public ModerationActionWindow(
            string header,
            string targetUsername,
            string confirmButtonText,
            string accentColorHex = "#FF5555",
            string defaultReason = "")
        {
            InitializeComponent();

            txtHeader.Text = header;
            txtSubtitle.Text = $"Користувач: {targetUsername}";
            btnConfirm.Content = confirmButtonText;
            txtReason.Text = defaultReason;

            try
            {
                var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accentColorHex));
                txtHeader.Foreground = brush;
                btnConfirm.Background = brush;
            }
            catch { }

            this.Loaded += (s, e) => txtReason.Focus();
            this.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
        }

        private void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            string reason = txtReason.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(reason))
            {
                txtValidationError.Text = "Будь ласка, вкажіть причину.";
                txtValidationError.Visibility = Visibility.Visible;
                txtReason.Focus();
                return;
            }

            ReasonText = reason;
            SelectedDurationDays = null;
            SelectedDurationHours = null;

            string? tag = null;
            if (rb1Hour.IsChecked == true) tag = rb1Hour.Tag?.ToString();
            else if (rb1Day.IsChecked == true) tag = rb1Day.Tag?.ToString();
            else if (rb7Days.IsChecked == true) tag = rb7Days.Tag?.ToString();
            else if (rb30Days.IsChecked == true) tag = rb30Days.Tag?.ToString();
            else if (rbPermanent.IsChecked == true) tag = rbPermanent.Tag?.ToString();

            if (!string.IsNullOrEmpty(tag) && tag != "PERM")
            {
                var parts = tag.Split(':');
                if (parts.Length == 2 && int.TryParse(parts[0], out int days) && int.TryParse(parts[1], out int hours))
                {
                    SelectedDurationDays = days > 0 ? days : null;
                    SelectedDurationHours = hours > 0 ? hours : null;
                }
            }

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
