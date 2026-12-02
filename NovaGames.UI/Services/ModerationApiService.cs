using NovaGames.UI.Models.DTOs;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    /// <summary>
    /// Типізований HTTP-клієнт для взаємодії з ModerationController (api/v1/moderation).
    /// </summary>
    public class ModerationApiService
    {
        private readonly HttpClient _httpClient;
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public ModerationApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        // Отримання списку користувачів з опційним пошуком та фільтром статусу (all/active/banned/muted)
        public async Task<List<ModerationUserDto>> GetUsersAsync(string? search = null, string status = "all")
        {
            try
            {
                var queryParts = new List<string> { $"status={Uri.EscapeDataString(status)}" };
                if (!string.IsNullOrWhiteSpace(search))
                {
                    queryParts.Add($"search={Uri.EscapeDataString(search.Trim())}");
                }

                string url = $"moderation/users?{string.Join("&", queryParts)}";
                var response = await _httpClient.GetAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<ModerationUserDto>>(JsonOptions) ?? new List<ModerationUserDto>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ModerationApiService.GetUsersAsync error: {ex.Message}");
            }

            return new List<ModerationUserDto>();
        }

        // Тимчасове або перманентне блокування користувача
        public async Task<ApiActionResult> BanUserAsync(int userId, int? durationDays, int? durationHours, string reason)
        {
            var payload = new BanUserRequest
            {
                DurationDays = durationDays,
                DurationHours = durationHours,
                Reason = reason
            };

            return await SendActionAsync(
                () => _httpClient.PostAsJsonAsync($"moderation/users/{userId}/ban", payload),
                "Користувача успішно заблоковано.");
        }

        // Зняття блокування користувача
        public async Task<ApiActionResult> UnbanUserAsync(int userId)
        {
            return await SendActionAsync(
                () => _httpClient.PostAsync($"moderation/users/{userId}/unban", null),
                "Користувача розблоковано.");
        }

        // Видача муту (обмеження публікації та редагування відгуків)
        public async Task<ApiActionResult> MuteUserAsync(int userId, int? durationDays, int? durationHours, string reason)
        {
            var payload = new MuteUserRequest
            {
                DurationDays = durationDays,
                DurationHours = durationHours,
                Reason = reason
            };

            return await SendActionAsync(
                () => _httpClient.PostAsJsonAsync($"moderation/users/{userId}/mute", payload),
                "Користувачу видано мут.");
        }

        // Зняття муту з користувача
        public async Task<ApiActionResult> UnmuteUserAsync(int userId)
        {
            return await SendActionAsync(
                () => _httpClient.PostAsync($"moderation/users/{userId}/unmute", null),
                "Мут користувача знято.");
        }

        // Отримання черги скарг на відгуки за статусом (Pending/Approved/Dismissed/All)
        public async Task<List<ReviewReportResponseDto>> GetReportsAsync(string status = "Pending")
        {
            try
            {
                string url = $"moderation/reports?status={Uri.EscapeDataString(status)}";
                var response = await _httpClient.GetAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<ReviewReportResponseDto>>(JsonOptions) ?? new List<ReviewReportResponseDto>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ModerationApiService.GetReportsAsync error: {ex.Message}");
            }

            return new List<ReviewReportResponseDto>();
        }

        // Задоволення скарги: видалення відгуку та опційний мут автора
        public async Task<ApiActionResult> ResolveReportAsync(int reportId, ResolveReportRequest request)
        {
            return await SendActionAsync(
                () => _httpClient.PostAsJsonAsync($"moderation/reports/{reportId}/resolve", request),
                "Скаргу успішно розглянуто.");
        }

        // Відхилення скарги без видалення відгуку
        public async Task<ApiActionResult> DismissReportAsync(int reportId)
        {
            return await SendActionAsync(
                () => _httpClient.PostAsync($"moderation/reports/{reportId}/dismiss", null),
                "Скаргу відхилено.");
        }

        private static async Task<ApiActionResult> SendActionAsync(Func<Task<HttpResponseMessage>> requestFactory, string defaultSuccessMessage)
        {
            try
            {
                using var response = await requestFactory();
                return await ParseActionResultAsync(response, defaultSuccessMessage);
            }
            catch (HttpRequestException)
            {
                return new ApiActionResult { Success = false, Message = "Не вдалося підключитися до сервера. Перевірте з'єднання." };
            }
            catch (TaskCanceledException)
            {
                return new ApiActionResult { Success = false, Message = "Час очікування відповіді від сервера вичерпано." };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ModerationApiService action error: {ex.Message}");
                return new ApiActionResult { Success = false, Message = "Сталася непередбачена помилка під час виконання запиту." };
            }
        }

        private static async Task<ApiActionResult> ParseActionResultAsync(HttpResponseMessage response, string defaultSuccessMessage)
        {
            string body = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                string msg = TryExtractMessage(body) ?? defaultSuccessMessage;
                return new ApiActionResult { Success = true, Message = msg };
            }

            RestrictionErrorDto? restriction = null;
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                try
                {
                    restriction = JsonSerializer.Deserialize<RestrictionErrorDto>(body, JsonOptions);
                }
                catch { }
            }

            string errorMsg = restriction?.Message ?? TryExtractMessage(body) ?? $"Помилка сервера ({(int)response.StatusCode}).";
            return new ApiActionResult
            {
                Success = false,
                Message = errorMsg,
                IsForbidden = response.StatusCode == HttpStatusCode.Forbidden,
                Restriction = restriction
            };
        }

        private static string? TryExtractMessage(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return null;
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (doc.RootElement.TryGetProperty("message", out var msgProp) ||
                        doc.RootElement.TryGetProperty("Message", out msgProp))
                    {
                        return msgProp.GetString();
                    }
                }
                else if (doc.RootElement.ValueKind == JsonValueKind.String)
                {
                    return doc.RootElement.GetString();
                }
            }
            catch
            {
                return body.Trim('"');
            }

            return null;
        }
    }
}
