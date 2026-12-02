using NovaGames.UI.Models.DTOs;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    /// <summary>
    /// Типізований HTTP-клієнт для роботи із замовленнями та доставкою фізичного мерчу (api/v1/orders).
    /// </summary>
    public class OrderApiService
    {
        private readonly HttpClient _httpClient;
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public OrderApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<OrderResponseDto>> GetMyOrdersAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync("orders/my-orders");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<OrderResponseDto>>(JsonOptions) ?? new List<OrderResponseDto>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"OrderApiService.GetMyOrdersAsync error: {ex.Message}");
            }

            return new List<OrderResponseDto>();
        }

        public async Task<ApiActionResult> UpdateOrderShippingInfoAsync(int orderId, UpdateOrderShippingRequest request)
        {
            return await SendActionAsync(
                () => _httpClient.PutAsJsonAsync($"orders/{orderId}/shipping-info", request),
                "Дані доставки збережено!");
        }

        public async Task<ApiActionResult> SimulateNextShippingStatusAsync(int orderId)
        {
            return await SendActionAsync(
                () => _httpClient.PostAsync($"orders/{orderId}/simulate-status", null),
                "Статус доставки оновлено.");
        }

        public async Task<ApiActionResult> ConfirmDeliveryAsync(int orderId, bool isReceived, string? note = null)
        {
            var payload = new ConfirmDeliveryRequest { IsReceived = isReceived, Note = note };
            return await SendActionAsync(
                () => _httpClient.PostAsJsonAsync($"orders/{orderId}/confirm-delivery", payload),
                isReceived ? "Отримання замовлення підтверджено!" : "Позначено як «Не забрав».");
        }

        private static async Task<ApiActionResult> SendActionAsync(Func<Task<HttpResponseMessage>> requestFactory, string defaultSuccessMessage)
        {
            try
            {
                using var response = await requestFactory();
                string body = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    return new ApiActionResult
                    {
                        Success = true,
                        Message = TryExtractMessage(body) ?? defaultSuccessMessage
                    };
                }

                return new ApiActionResult
                {
                    Success = false,
                    Message = TryExtractMessage(body) ?? $"Помилка сервера ({(int)response.StatusCode})."
                };
            }
            catch (HttpRequestException)
            {
                return new ApiActionResult { Success = false, Message = "Не вдалося підключитися до сервера." };
            }
            catch (TaskCanceledException)
            {
                return new ApiActionResult { Success = false, Message = "Час очікування відповіді вичерпано." };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"OrderApiService error: {ex.Message}");
                return new ApiActionResult { Success = false, Message = "Сталася непередбачена помилка." };
            }
        }

        private static string? TryExtractMessage(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return null;
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (doc.RootElement.TryGetProperty("message", out var p) ||
                        doc.RootElement.TryGetProperty("Message", out p))
                    {
                        return p.GetString();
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
