using NovaGames.UI.Models.DTOs;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    // Типізований HTTP-клієнт для керування підписками Nova Pass (api/v1/subscriptions)
    public class SubscriptionApiService
    {
        private readonly HttpClient _httpClient;
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public SubscriptionApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<SubscriptionPoolGameDto>> GetPlanIncludedGamesAsync(int subscriptionProductId)
        {
            try
            {
                var response = await _httpClient.GetAsync($"subscriptions/plans/{subscriptionProductId}/games");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<SubscriptionPoolGameDto>>(JsonOptions)
                        ?? new List<SubscriptionPoolGameDto>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SubscriptionApiService.GetPlanIncludedGamesAsync error: {ex.Message}");
            }

            return new List<SubscriptionPoolGameDto>();
        }

        public async Task<List<UserSubscriptionResponseDto>> GetMySubscriptionsAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("subscriptions/my");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<UserSubscriptionResponseDto>>(JsonOptions)
                        ?? new List<UserSubscriptionResponseDto>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SubscriptionApiService.GetMySubscriptionsAsync error: {ex.Message}");
            }

            return new List<UserSubscriptionResponseDto>();
        }

        public async Task<SubscriptionActionResult> ToggleAutoRenewAsync(int subscriptionId)
        {
            return await SendActionAsync(
                () => _httpClient.PostAsync($"subscriptions/{subscriptionId}/toggle-autorenew", null),
                "Налаштування автоподовження оновлено.");
        }

        public async Task<SubscriptionActionResult> RenewNowAsync(int subscriptionId, RenewSubscriptionRequest request)
        {
            return await SendActionAsync(
                () => _httpClient.PostAsJsonAsync($"subscriptions/{subscriptionId}/renew-now", request),
                "Підписку успішно подовжено!");
        }

        public async Task<SubscriptionActionResult> SimulateExpireAsync(int subscriptionId)
        {
            return await SendActionAsync(
                () => _httpClient.PostAsync($"subscriptions/{subscriptionId}/simulate-expire", null),
                "Перевірку терміну підписки виконано.");
        }

        private static async Task<SubscriptionActionResult> SendActionAsync(
            Func<Task<HttpResponseMessage>> requestFactory,
            string defaultSuccessMessage)
        {
            try
            {
                using var response = await requestFactory();
                string body = await response.Content.ReadAsStringAsync();

                decimal? newBalance = null;
                bool? renewed = null;
                bool? expired = null;
                string? extractedMsg = null;

                if (!string.IsNullOrWhiteSpace(body))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(body);
                        if (doc.RootElement.ValueKind == JsonValueKind.Object)
                        {
                            if (doc.RootElement.TryGetProperty("message", out var m) ||
                                doc.RootElement.TryGetProperty("Message", out m))
                            {
                                extractedMsg = m.GetString();
                            }

                            if ((doc.RootElement.TryGetProperty("newBalance", out var b) ||
                                 doc.RootElement.TryGetProperty("NewBalance", out b)) &&
                                b.ValueKind == JsonValueKind.Number)
                            {
                                newBalance = b.GetDecimal();
                            }

                            if ((doc.RootElement.TryGetProperty("renewed", out var r) ||
                                 doc.RootElement.TryGetProperty("Renewed", out r)) &&
                                (r.ValueKind == JsonValueKind.True || r.ValueKind == JsonValueKind.False))
                            {
                                renewed = r.GetBoolean();
                            }

                            if ((doc.RootElement.TryGetProperty("expired", out var e) ||
                                 doc.RootElement.TryGetProperty("Expired", out e)) &&
                                (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False))
                            {
                                expired = e.GetBoolean();
                            }
                        }
                        else if (doc.RootElement.ValueKind == JsonValueKind.String)
                        {
                            extractedMsg = doc.RootElement.GetString();
                        }
                    }
                    catch
                    {
                        extractedMsg = body.Trim('"');
                    }
                }

                if (response.IsSuccessStatusCode)
                {
                    return new SubscriptionActionResult
                    {
                        Success = true,
                        Message = extractedMsg ?? defaultSuccessMessage,
                        NewBalance = newBalance,
                        Renewed = renewed,
                        Expired = expired
                    };
                }

                return new SubscriptionActionResult
                {
                    Success = false,
                    Message = extractedMsg ?? $"Помилка сервера ({(int)response.StatusCode})."
                };
            }
            catch (HttpRequestException)
            {
                return new SubscriptionActionResult { Success = false, Message = "Не вдалося підключитися до сервера." };
            }
            catch (TaskCanceledException)
            {
                return new SubscriptionActionResult { Success = false, Message = "Час очікування відповіді вичерпано." };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SubscriptionApiService error: {ex.Message}");
                return new SubscriptionActionResult { Success = false, Message = "Сталася непередбачена помилка." };
            }
        }
    }
}
