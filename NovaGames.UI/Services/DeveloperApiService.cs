using NovaGames.Core.Entities;
using NovaGames.UI.Models.DTOs;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    // Типізований HTTP-клієнт для заявок розробника, Порталу розробника та модерації заявок ігор (api/v1/developer)
    public class DeveloperApiService
    {
        private readonly HttpClient _httpClient;
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public DeveloperApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<MyDeveloperStatusResponseDto?> GetMyDeveloperStatusAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("developer/application/my");
                if (response.IsSuccessStatusCode)
                    return await response.Content.ReadFromJsonAsync<MyDeveloperStatusResponseDto>(JsonOptions);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка отримання статусу розробника: {ex.Message}");
            }
            return null;
        }

        public async Task<ApiActionResult> SubmitDeveloperApplicationAsync(SubmitDeveloperApplicationRequest request)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("developer/application", request);
                if (response.IsSuccessStatusCode)
                    return new ApiActionResult { Success = true, Message = "Заявку успішно надіслано адміністраторам на розгляд." };

                return new ApiActionResult { Success = false, Message = await ReadErrorAsync(response) };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<List<Game>> GetMyGamesAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("developer/my-games");
                if (response.IsSuccessStatusCode)
                    return await response.Content.ReadFromJsonAsync<List<Game>>(JsonOptions) ?? new List<Game>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження ігор розробника: {ex.Message}");
            }
            return new List<Game>();
        }

        public async Task<(bool Success, Game? Game, string ErrorMessage)> CreateDraftGameAsync(Game game)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("developer/games", game);
                if (response.IsSuccessStatusCode)
                {
                    var created = await response.Content.ReadFromJsonAsync<Game>(JsonOptions);
                    return (true, created, string.Empty);
                }
                return (false, null, await ReadErrorAsync(response));
            }
            catch (Exception ex)
            {
                return (false, null, $"Помилка з'єднання: {ex.Message}");
            }
        }

        public async Task<(bool Success, Game? Game, string ErrorMessage)> UpdateDraftGameAsync(int gameId, Game game)
        {
            try
            {
                var response = await _httpClient.PutAsJsonAsync($"developer/games/{gameId}", game);
                if (response.IsSuccessStatusCode)
                {
                    var updated = await response.Content.ReadFromJsonAsync<Game>(JsonOptions);
                    return (true, updated, string.Empty);
                }
                return (false, null, await ReadErrorAsync(response));
            }
            catch (Exception ex)
            {
                return (false, null, $"Помилка з'єднання: {ex.Message}");
            }
        }

        public async Task<ApiActionResult> SubmitGameForReviewAsync(int gameId)
        {
            try
            {
                var response = await _httpClient.PostAsync($"developer/games/{gameId}/submit", null);
                if (response.IsSuccessStatusCode)
                    return new ApiActionResult { Success = true, Message = await ReadMessageAsync(response, "Гру відправлено на модерацію.") };

                return new ApiActionResult { Success = false, Message = await ReadErrorAsync(response) };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<ApiActionResult> DeleteOwnDraftAsync(int gameId)
        {
            try
            {
                var response = await _httpClient.DeleteAsync($"developer/games/{gameId}");
                if (response.IsSuccessStatusCode)
                    return new ApiActionResult { Success = true, Message = "Гру видалено." };

                return new ApiActionResult { Success = false, Message = await ReadErrorAsync(response) };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        // Адмін: заявки на розробника
        public async Task<List<DeveloperApplicationResponseDto>> GetAdminApplicationsAsync(string status = "Pending")
        {
            try
            {
                var response = await _httpClient.GetAsync($"developer/admin/applications?status={Uri.EscapeDataString(status)}");
                if (response.IsSuccessStatusCode)
                    return await response.Content.ReadFromJsonAsync<List<DeveloperApplicationResponseDto>>(JsonOptions) ?? new();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження заявок на розробника: {ex.Message}");
            }
            return new();
        }

        public async Task<ApiActionResult> ApproveApplicationAsync(int applicationId)
        {
            try
            {
                var response = await _httpClient.PostAsync($"developer/admin/applications/{applicationId}/approve", null);
                if (response.IsSuccessStatusCode)
                    return new ApiActionResult { Success = true, Message = await ReadMessageAsync(response, "Заявку схвалено.") };

                return new ApiActionResult { Success = false, Message = await ReadErrorAsync(response) };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<ApiActionResult> RejectApplicationAsync(int applicationId, string reason)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync($"developer/admin/applications/{applicationId}/reject", new { Reason = reason });
                if (response.IsSuccessStatusCode)
                    return new ApiActionResult { Success = true, Message = await ReadMessageAsync(response, "Заявку відхилено.") };

                return new ApiActionResult { Success = false, Message = await ReadErrorAsync(response) };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        // Адмін: модерація заявок ігор
        public async Task<List<AdminGameSubmissionDto>> GetAdminSubmissionsAsync(string status = "PendingReview")
        {
            try
            {
                var response = await _httpClient.GetAsync($"developer/admin/submissions?status={Uri.EscapeDataString(status)}");
                if (response.IsSuccessStatusCode)
                    return await response.Content.ReadFromJsonAsync<List<AdminGameSubmissionDto>>(JsonOptions) ?? new();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження заявок ігор: {ex.Message}");
            }
            return new();
        }

        public async Task<ApiActionResult> ApproveSubmissionAsync(int gameId)
        {
            try
            {
                var response = await _httpClient.PostAsync($"developer/admin/submissions/{gameId}/approve", null);
                if (response.IsSuccessStatusCode)
                    return new ApiActionResult { Success = true, Message = await ReadMessageAsync(response, "Гру схвалено й опубліковано.") };

                return new ApiActionResult { Success = false, Message = await ReadErrorAsync(response) };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<ApiActionResult> RequestSubmissionRevisionAsync(int gameId, string feedback)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync($"developer/admin/submissions/{gameId}/request-revision", new { Reason = feedback });
                if (response.IsSuccessStatusCode)
                    return new ApiActionResult { Success = true, Message = await ReadMessageAsync(response, "Гру повернуто на доопрацювання.") };

                return new ApiActionResult { Success = false, Message = await ReadErrorAsync(response) };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<ApiActionResult> RejectSubmissionAsync(int gameId, string reason)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync($"developer/admin/submissions/{gameId}/reject", new { Reason = reason });
                if (response.IsSuccessStatusCode)
                    return new ApiActionResult { Success = true, Message = await ReadMessageAsync(response, "Заявку на гру відхилено.") };

                return new ApiActionResult { Success = false, Message = await ReadErrorAsync(response) };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        private static async Task<string> ReadMessageAsync(HttpResponseMessage response, string fallback)
        {
            try
            {
                string raw = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(raw);
                if (doc.RootElement.TryGetProperty("message", out var msg))
                    return msg.GetString() ?? fallback;
            }
            catch { }
            return fallback;
        }

        private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
        {
            try
            {
                string raw = (await response.Content.ReadAsStringAsync()).Trim().Trim('"');
                if (!string.IsNullOrWhiteSpace(raw)) return raw;
            }
            catch { }
            return $"Помилка сервера (HTTP {(int)response.StatusCode}).";
        }
    }
}
