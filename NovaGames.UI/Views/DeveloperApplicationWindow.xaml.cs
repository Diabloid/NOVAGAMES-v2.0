using NovaGames.UI.Models.DTOs;
using System.Windows;

namespace NovaGames.UI.Views
{
    public partial class DeveloperApplicationWindow : Window
    {
        public SubmitDeveloperApplicationRequest? ResultRequest { get; private set; }

        public DeveloperApplicationWindow(string? defaultContact = null, string? defaultStudio = null)
        {
            InitializeComponent();
            if (!string.IsNullOrWhiteSpace(defaultContact))
                txtContactInfo.Text = defaultContact;
            if (!string.IsNullOrWhiteSpace(defaultStudio))
                txtStudioName.Text = defaultStudio;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnSubmit_Click(object sender, RoutedEventArgs e)
        {
            txtError.Visibility = Visibility.Collapsed;

            string studio = txtStudioName.Text.Trim();
            string contact = txtContactInfo.Text.Trim();
            string pitch = txtPitch.Text.Trim();

            if (studio.Length < 2)
            {
                txtError.Text = "Вкажіть назву студії або псевдонім (мінімум 2 символи).";
                txtError.Visibility = Visibility.Visible;
                return;
            }

            if (string.IsNullOrWhiteSpace(contact))
            {
                txtError.Text = "Вкажіть контакт для зв'язку (Email або Telegram).";
                txtError.Visibility = Visibility.Visible;
                return;
            }

            if (pitch.Length < 15)
            {
                txtError.Text = "Опишіть детальніше про себе та ігри, які плануєте публікувати (мінімум 15 символів).";
                txtError.Visibility = Visibility.Visible;
                return;
            }

            ResultRequest = new SubmitDeveloperApplicationRequest
            {
                StudioName = studio,
                ContactInfo = contact,
                Pitch = pitch,
                PortfolioUrl = string.IsNullOrWhiteSpace(txtPortfolioUrl.Text) ? null : txtPortfolioUrl.Text.Trim(),
                SampleGameInfo = string.IsNullOrWhiteSpace(txtSampleGameInfo.Text) ? null : txtSampleGameInfo.Text.Trim()
            };

            DialogResult = true;
            Close();
        }
    }
}
