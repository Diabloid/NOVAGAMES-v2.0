using NovaGames.Core.Entities;
using NovaGames.UI.Models.DTOs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    public class UserApiService
    {
        private readonly HttpClient _httpClient;

        public UserApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<User>> GetAllUsersAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("users");
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadFromJsonAsync<List<User>>() ?? new List<User>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження користувачів: {ex.Message}");
                return new List<User>();
            }
        }

        public async Task UpdateUserRoleAsync(int userId, UserRole newRole)
        {
            var response = await _httpClient.PutAsJsonAsync($"users/{userId}/role", newRole);
            response.EnsureSuccessStatusCode();
        }

        public async Task UpdateDeveloperStatusAsync(int userId, bool isDeveloper, string? studioName = null)
        {
            var response = await _httpClient.PutAsJsonAsync($"users/{userId}/developer-status", new
            {
                IsDeveloper = isDeveloper,
                StudioName = studioName
            });
            response.EnsureSuccessStatusCode();
        }

        public async Task UpdateModeratorStatusAsync(int userId, bool isModerator)
        {
            var response = await _httpClient.PutAsJsonAsync($"users/{userId}/moderator-status", new
            {
                IsModerator = isModerator
            });
            response.EnsureSuccessStatusCode();
        }

        public async Task BlockUserAsync(int userId)
        {
            var response = await _httpClient.PostAsync($"users/{userId}/block", null);
            response.EnsureSuccessStatusCode();
        }

        public async Task<bool> CheckEmailExistsAsync(string email)
        {
            try
            {
                var response = await _httpClient.GetAsync($"users/check-email?email={Uri.EscapeDataString(email)}");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<bool>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка перевірки пошти: {ex.Message}");
            }
            return false;
        }

        public async Task SendVerificationCodeAsync(int userId, string email)
        {
            var response = await _httpClient.PostAsJsonAsync($"users/{userId}/send-email-code", new { Email = email });
            response.EnsureSuccessStatusCode();
        }

        public async Task UpdateEmailAsync(int userId, string newEmail, string code)
        {
            var response = await _httpClient.PutAsJsonAsync($"users/{userId}/email", new { Email = newEmail, Code = code });
            response.EnsureSuccessStatusCode();
        }

        public async Task SendPasswordResetCodeAsync(int userId)
        {
            var response = await _httpClient.PostAsync($"users/{userId}/send-password-code", null);
            response.EnsureSuccessStatusCode();
        }

        public async Task UpdatePasswordAsync(int userId, string newPassword, string code)
        {
            var response = await _httpClient.PutAsJsonAsync($"users/{userId}/password", new { NewPassword = newPassword, Code = code });
            response.EnsureSuccessStatusCode();
        }

        public async Task UpdateAvatarColorAsync(int userId, string hexColor)
        {
            var response = await _httpClient.PutAsJsonAsync($"users/{userId}/avatar-color", new { AvatarBorderColorHex = hexColor });
            response.EnsureSuccessStatusCode();
        }

        public async Task<bool> UpdateDeliveryInfoAsync(int userId, UpdateDeliveryProfileRequest request)
        {
            try
            {
                var response = await _httpClient.PutAsJsonAsync($"users/{userId}/delivery-info", request);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка оновлення даних доставки: {ex.Message}");
                return false;
            }
        }

        public async Task<string> UploadAvatarFileAsync(int userId, string filePath)
        {
            var form = new MultipartFormDataContent();
            var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            var fileContent = new StreamContent(fileStream);

            string ext = Path.GetExtension(filePath).TrimStart('.').ToLower();
            fileContent.Headers.ContentType = new MediaTypeHeaderValue($"image/{ext}");
            form.Add(fileContent, "file", Path.GetFileName(filePath));

            var response = await _httpClient.PostAsync($"users/{userId}/avatar-file", form);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<AvatarUploadResponse>();
            return result?.AvatarUrl ?? string.Empty;
        }

        public async Task<List<SavedCardDto>> GetSavedCardsAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("wallet/saved-cards");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<SavedCardDto>>() ?? new List<SavedCardDto>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження карток: {ex.Message}");
            }
            return new List<SavedCardDto>();
        }

        public async Task<decimal> TopUpWalletAsync(TopUpRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync("wallet/top-up", request);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<TopUpResponse>();
            return result?.NewBalance ?? 0;
        }

        public async Task<List<LibraryGameDto>> GetLibraryGamesAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("library/my-games");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<LibraryGameDto>>() ?? new List<LibraryGameDto>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження бібліотеки: {ex.Message}");
            }
            return new List<LibraryGameDto>();
        }

        public async Task<bool> ChangeGameCategoryAsync(int productId, string newCategory)
        {
            try
            {
                var requestBody = new { ProductId = productId, NewCategory = newCategory };
                var response = await _httpClient.PutAsJsonAsync("library/change-category", requestBody);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка зміни категорії: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> RenameCategoryAsync(string oldCategory, string newCategory)
        {
            try
            {
                var requestBody = new { OldCategory = oldCategory, NewCategory = newCategory };
                var response = await _httpClient.PutAsJsonAsync("library/rename-category", requestBody);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка перейменування категорії: {ex.Message}");
                return false;
            }
        }
    }

    public class AvatarUploadResponse
    {
        public string AvatarUrl { get; set; } = string.Empty;
    }

    public class TopUpRequest
    {
        public decimal Amount { get; set; }
        public string CardNumber { get; set; } = string.Empty;
        public string ExpiryDate { get; set; } = string.Empty;
        public string Cvv { get; set; } = string.Empty;
        public bool SaveCard { get; set; }
    }

    public class TopUpResponse
    {
        public decimal NewBalance { get; set; }
    }

    public class SavedCardDto
    {
        public int Id { get; set; }
        public string MaskedCardNumber { get; set; } = string.Empty;
        public string ExpiryDate { get; set; } = string.Empty;
        public string PaymentToken { get; set; } = string.Empty;
    }

    public class LibraryGameDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string IconUrl { get; set; } = string.Empty;
        public string Category { get; set; } = "Без категорії";
        public bool IsInstalled { get; set; } = false;
        public string DownloadUrl { get; set; } = string.Empty;
        public DateTime AcquiredAt { get; set; }
        public double SizeGB { get; set; }
        public DateTime? LastPlayedAt { get; set; }

        public string HeroImageUrl { get; set; } = string.Empty;
        public List<string> ScreenshotPaths { get; set; } = new List<string>();
        public long PlaytimeSeconds { get; set; } = 0;
        public bool IsFromSubscription { get; set; } = false;
        public bool IsSubscriptionLocked { get; set; } = false;

        public string SubscriptionListBadgeText => IsSubscriptionLocked ? "ЗАБЛ." : "PASS";
        public string SubscriptionBadgeColorHex => IsSubscriptionLocked ? "#FF5555" : "#00ADEF";
        public string SubscriptionHeroBadgeText => IsSubscriptionLocked
            ? "NOVA PASS • ПІДПИСКА ЗАВЕРШИЛАСЬ"
            : "NOVA PASS • ДОСТУП ПО ПІДПИСЦІ";

        public string DisplayPlaytime
        {
            get
            {
                if (PlaytimeSeconds == 0) return "Ще не запускалась";
                TimeSpan time = TimeSpan.FromSeconds(PlaytimeSeconds);
                if (time.TotalHours < 1) return $"{time.Minutes} хв.";
                return $"{(int)time.TotalHours} год. {time.Minutes} хв.";
            }
        }

        public string LastPlayedDate => LastPlayedAt.HasValue
            ? LastPlayedAt.Value.ToString("dd MMMM yyyy")
            : "Ніколи";
    }
}
