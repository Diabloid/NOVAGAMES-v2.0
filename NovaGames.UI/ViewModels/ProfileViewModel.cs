using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NovaGames.Core.Entities;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.UI.Services;
using System;
using System.Threading.Tasks;

namespace NovaGames.UI.ViewModels
{
    public partial class ProfileViewModel : ViewModelBase
    {
        private readonly UserApiService _userService;
        private readonly UserSession _userSession;
        private readonly ILogger _logger;

        [ObservableProperty]
        private User? _currentUser;

        [ObservableProperty]
        private string _username = string.Empty;

        [ObservableProperty]
        private string _email = string.Empty;

        [ObservableProperty]
        private string _newEmail = string.Empty;

        [ObservableProperty]
        private string _emailVerificationCode = string.Empty;

        [ObservableProperty]
        private bool _isEmailCodeSent;

        [ObservableProperty]
        private string _newPassword = string.Empty;

        [ObservableProperty]
        private string _confirmPassword = string.Empty;

        [ObservableProperty]
        private string _passwordVerificationCode = string.Empty;

        [ObservableProperty]
        private bool _isPasswordCodeSent;

        [ObservableProperty]
        private string _selectedBorderColorHex = "#00ADEF";

        [ObservableProperty]
        private bool _isBusy;

        public event Action<(bool Success, string Message)>? OperationFinished;

        public ProfileViewModel(UserApiService userService, UserSession userSession, ILogger logger)
        {
            _userService = userService;
            _userSession = userSession;
            _logger = logger;

            LoadUserData();
            _userSession.CurrentUserUpdated += LoadUserData;
        }

        public void LoadUserData()
        {
            CurrentUser = _userSession.CurrentUser;
            if (CurrentUser != null)
            {
                Username = CurrentUser.Username;
                Email = CurrentUser.Email ?? "Пошта не прив'язана";
                SelectedBorderColorHex = string.IsNullOrEmpty(CurrentUser.AvatarBorderColorHex) ? "#00ADEF" : CurrentUser.AvatarBorderColorHex;
            }
        }

        [RelayCommand]
        public async Task SendEmailCodeAsync()
        {
            if (CurrentUser == null || string.IsNullOrWhiteSpace(NewEmail)) return;

            IsBusy = true;
            try
            {
                bool exists = await _userService.CheckEmailExistsAsync(NewEmail);
                if (exists)
                {
                    OperationFinished?.Invoke((false, "Ця пошта вже зайнята іншим користувачем."));
                    return;
                }

                await _userService.SendVerificationCodeAsync(CurrentUser.Id, NewEmail);
                IsEmailCodeSent = true;
                OperationFinished?.Invoke((true, "Код підтвердження відправлено на вашу нову пошту."));
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка надсилання коду пошти: {ex.Message}", LogType.ERROR);
                OperationFinished?.Invoke((false, $"Помилка: {ex.Message}"));
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        public async Task ConfirmEmailAsync()
        {
            if (CurrentUser == null || string.IsNullOrWhiteSpace(NewEmail) || string.IsNullOrWhiteSpace(EmailVerificationCode)) return;

            IsBusy = true;
            try
            {
                await _userService.UpdateEmailAsync(CurrentUser.Id, NewEmail, EmailVerificationCode);
                CurrentUser.Email = NewEmail;
                Email = NewEmail;
                _userSession.NotifyUserUpdated();
                IsEmailCodeSent = false;
                NewEmail = string.Empty;
                EmailVerificationCode = string.Empty;

                OperationFinished?.Invoke((true, "Пошту успішно оновлено!"));
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка оновлення пошти: {ex.Message}", LogType.ERROR);
                OperationFinished?.Invoke((false, $"Помилка: {ex.Message}"));
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        public async Task SendPasswordResetCodeAsync()
        {
            if (CurrentUser == null) return;

            IsBusy = true;
            try
            {
                await _userService.SendPasswordResetCodeAsync(CurrentUser.Id);
                IsPasswordCodeSent = true;
                OperationFinished?.Invoke((true, "Код для зміни пароля надіслано на вашу пошту."));
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка надсилання коду пароля: {ex.Message}", LogType.ERROR);
                OperationFinished?.Invoke((false, $"Помилка: {ex.Message}"));
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        public async Task ConfirmPasswordAsync()
        {
            if (CurrentUser == null || string.IsNullOrWhiteSpace(NewPassword) || string.IsNullOrWhiteSpace(PasswordVerificationCode)) return;

            if (NewPassword != ConfirmPassword)
            {
                OperationFinished?.Invoke((false, "Паролі не збігаються."));
                return;
            }

            IsBusy = true;
            try
            {
                await _userService.UpdatePasswordAsync(CurrentUser.Id, NewPassword, PasswordVerificationCode);
                IsPasswordCodeSent = false;
                NewPassword = string.Empty;
                ConfirmPassword = string.Empty;
                PasswordVerificationCode = string.Empty;

                OperationFinished?.Invoke((true, "Пароль успішно змінено!"));
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка зміни пароля: {ex.Message}", LogType.ERROR);
                OperationFinished?.Invoke((false, $"Помилка: {ex.Message}"));
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        public async Task SetBorderColorAsync(string hexColor)
        {
            if (CurrentUser == null || string.IsNullOrWhiteSpace(hexColor)) return;

            try
            {
                await _userService.UpdateAvatarColorAsync(CurrentUser.Id, hexColor);
                CurrentUser.AvatarBorderColorHex = hexColor;
                SelectedBorderColorHex = hexColor;
                _userSession.NotifyUserUpdated();
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка оновлення кольору рамки: {ex.Message}", LogType.ERROR);
            }
        }

        [RelayCommand]
        public async Task UploadAvatarAsync(string filePath)
        {
            if (CurrentUser == null || string.IsNullOrWhiteSpace(filePath)) return;

            IsBusy = true;
            try
            {
                string newUrl = await _userService.UploadAvatarFileAsync(CurrentUser.Id, filePath);
                CurrentUser.AvatarUrl = newUrl;
                _userSession.NotifyUserUpdated();
                OperationFinished?.Invoke((true, "Аватарку успішно оновлено!"));
            }
            catch (Exception ex)
            {
                _ = _logger.LogAsync($"Помилка завантаження аватарки: {ex.Message}", LogType.ERROR);
                OperationFinished?.Invoke((false, $"Помилка: {ex.Message}"));
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
