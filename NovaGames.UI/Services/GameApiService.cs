using NovaGames.Core.Entities;
using NovaGames.UI.Models.DTOs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    public class GameApiService
    {
        private readonly HttpClient _httpClient;

        public GameApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<Game>> GetAllGamesAsync(bool forAdmin = false)
        {
            try
            {
                string endpoint = forAdmin ? "games/admin/all" : "games";
                var response = await _httpClient.GetAsync(endpoint);
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<Game>>() ?? new List<Game>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка підключення до API ігор: {ex.Message}");
            }
            return new List<Game>();
        }

        public async Task<Game?> CreateGameAsync(Game game)
        {
            var response = await _httpClient.PostAsJsonAsync("games", game);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<Game>();
        }

        public async Task UpdateGameAsync(int id, Game game)
        {
            var response = await _httpClient.PutAsJsonAsync($"games/{id}", game);
            response.EnsureSuccessStatusCode();
        }

        public async Task DeleteGameAsync(int id)
        {
            var response = await _httpClient.DeleteAsync($"games/{id}");
            response.EnsureSuccessStatusCode();
        }

        public async Task<ApiActionResult> TogglePublishAsync(int gameId)
        {
            try
            {
                var response = await _httpClient.PostAsync($"games/{gameId}/toggle-publish", null);
                string raw = await response.Content.ReadAsStringAsync();
                if (response.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(raw);
                        if (doc.RootElement.TryGetProperty("message", out var msg))
                            return new ApiActionResult { Success = true, Message = msg.GetString() ?? "Статус публікації оновлено." };
                    }
                    catch { }
                    return new ApiActionResult { Success = true, Message = "Статус публікації оновлено." };
                }
                return new ApiActionResult { Success = false, Message = string.IsNullOrWhiteSpace(raw) ? "Помилка оновлення." : raw.Trim('"') };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<ApiActionResult> UpdateDiscountAsync(int gameId, decimal discount)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync($"games/{gameId}/discount", new { Discount = discount });
                string raw = await response.Content.ReadAsStringAsync();
                if (response.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(raw);
                        if (doc.RootElement.TryGetProperty("message", out var msg))
                            return new ApiActionResult { Success = true, Message = msg.GetString() ?? "Знижку оновлено." };
                    }
                    catch { }
                    return new ApiActionResult { Success = true, Message = "Знижку оновлено." };
                }
                return new ApiActionResult { Success = false, Message = string.IsNullOrWhiteSpace(raw) ? "Помилка зміни знижки." : raw.Trim('"') };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<ApiActionResult> RequestRevisionAsync(int gameId, string reason)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync($"games/{gameId}/request-revision", new { Reason = reason });
                string raw = await response.Content.ReadAsStringAsync();
                if (response.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(raw);
                        if (doc.RootElement.TryGetProperty("message", out var msg))
                            return new ApiActionResult { Success = true, Message = msg.GetString() ?? "Запит на правки надіслано." };
                    }
                    catch { }
                    return new ApiActionResult { Success = true, Message = "Запит на правки надіслано." };
                }
                return new ApiActionResult { Success = false, Message = string.IsNullOrWhiteSpace(raw) ? "Помилка запиту." : raw.Trim('"') };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<ApiActionResult> RemoveGameWithReasonAsync(int gameId, string reason)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync($"games/{gameId}/remove", new { Reason = reason });
                string raw = await response.Content.ReadAsStringAsync();
                if (response.IsSuccessStatusCode)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(raw);
                        if (doc.RootElement.TryGetProperty("message", out var msg))
                            return new ApiActionResult { Success = true, Message = msg.GetString() ?? "Гру видалено." };
                    }
                    catch { }
                    return new ApiActionResult { Success = true, Message = "Гру видалено." };
                }
                return new ApiActionResult { Success = false, Message = string.IsNullOrWhiteSpace(raw) ? "Помилка видалення." : raw.Trim('"') };
            }
            catch (Exception ex)
            {
                return new ApiActionResult { Success = false, Message = $"Помилка з'єднання: {ex.Message}" };
            }
        }

        public async Task<string> UploadFileAsync(string filePath, string gameTitle, string imageType)
        {
            var form = new MultipartFormDataContent();
            var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
            var fileContent = new StreamContent(fileStream);

            var ext = Path.GetExtension(filePath).ToLower();
            var mimeType = ext == ".png" ? "image/png" : ext == ".webp" ? "image/webp" : ext == ".ico" ? "image/x-icon" : "image/jpeg";
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(mimeType);

            form.Add(fileContent, "file", Path.GetFileName(filePath));
            form.Add(new StringContent(gameTitle), "gameTitle");
            form.Add(new StringContent(imageType), "imageType");

            var response = await _httpClient.PostAsync("upload/image", form);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<UploadResponse>();
            return result?.Url ?? string.Empty;
        }

        public async Task<Game?> GetGameByIdAsync(int id)
        {
            try
            {
                var response = await _httpClient.GetAsync($"games/{id}");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<Game>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження гри: {ex.Message}");
            }
            return null;
        }

        public async Task<string> UploadGameArchiveAsync(int gameId, string filePath)
        {
            try
            {
                var form = new MultipartFormDataContent();
                var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
                var fileContent = new StreamContent(fileStream);

                fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
                form.Add(fileContent, "file", Path.GetFileName(filePath));

                var response = await _httpClient.PostAsync($"games/{gameId}/upload-archive", form);
                response.EnsureSuccessStatusCode();

                var result = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
                return result?["path"] ?? string.Empty;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження архіву: {ex.Message}");
                return string.Empty;
            }
        }

        public async Task<bool> HasGameOwnersAsync(int gameId)
        {
            try
            {
                var response = await _httpClient.GetAsync($"games/{gameId}/has-owners");
                if (response.IsSuccessStatusCode)
                {
                    string rawJson = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(rawJson);
                    return doc.RootElement.GetProperty("hasOwners").GetBoolean();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Exception in HasGameOwnersAsync: {ex.Message}");
            }
            return true;
        }

        public async Task<List<ReviewResponseDto>> GetReviewsForGameAsync(int productId)
        {
            try
            {
                var response = await _httpClient.GetAsync($"reviews/product/{productId}");
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<List<ReviewResponseDto>>() ?? new List<ReviewResponseDto>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження відгуків: {ex.Message}");
            }
            return new List<ReviewResponseDto>();
        }

        public async Task<bool> AddReviewAsync(CreateReviewDto dto)
        {
            var result = await AddReviewWithResultAsync(dto);
            return result.Success;
        }

        public async Task<ApiActionResult> AddReviewWithResultAsync(CreateReviewDto dto)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("reviews", dto);
                return await ParseReviewActionResultAsync(response, "Відгук успішно додано!");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка додавання відгуку: {ex.Message}");
                return new ApiActionResult { Success = false, Message = "Помилка з'єднання з сервером." };
            }
        }

        public async Task<bool> UpdateReviewAsync(int reviewId, UpdateReviewDto dto)
        {
            var result = await UpdateReviewWithResultAsync(reviewId, dto);
            return result.Success;
        }

        public async Task<ApiActionResult> UpdateReviewWithResultAsync(int reviewId, UpdateReviewDto dto)
        {
            try
            {
                var response = await _httpClient.PutAsJsonAsync($"reviews/{reviewId}", dto);
                return await ParseReviewActionResultAsync(response, "Відгук успішно оновлено!");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка редагування відгуку: {ex.Message}");
                return new ApiActionResult { Success = false, Message = "Помилка з'єднання з сервером." };
            }
        }

        public async Task<ApiActionResult> ReportReviewAsync(int reviewId, string reason)
        {
            try
            {
                var payload = new CreateReviewReportRequest { Reason = reason };
                var response = await _httpClient.PostAsJsonAsync($"reviews/{reviewId}/report", payload);
                return await ParseReviewActionResultAsync(response, "Скаргу успішно надіслано модераторам.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка відправки скарги: {ex.Message}");
                return new ApiActionResult { Success = false, Message = "Не вдалося надіслати скаргу. Перевірте з'єднання." };
            }
        }

        private static async Task<ApiActionResult> ParseReviewActionResultAsync(HttpResponseMessage response, string defaultSuccessMessage)
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            string body = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                string msg = defaultSuccessMessage;
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                        (doc.RootElement.TryGetProperty("message", out var p) || doc.RootElement.TryGetProperty("Message", out p)))
                    {
                        msg = p.GetString() ?? defaultSuccessMessage;
                    }
                }
                catch { }
                return new ApiActionResult { Success = true, Message = msg };
            }

            RestrictionErrorDto? restriction = null;
            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                try
                {
                    restriction = JsonSerializer.Deserialize<RestrictionErrorDto>(body, options);
                }
                catch { }
            }

            string errorMsg = restriction?.Message ?? "Не вдалося виконати дію.";
            if (restriction == null && !string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                        (doc.RootElement.TryGetProperty("message", out var p) || doc.RootElement.TryGetProperty("Message", out p)))
                    {
                        errorMsg = p.GetString() ?? errorMsg;
                    }
                    else if (doc.RootElement.ValueKind == JsonValueKind.String)
                    {
                        errorMsg = doc.RootElement.GetString() ?? errorMsg;
                    }
                }
                catch
                {
                    errorMsg = body.Trim('"');
                }
            }

            return new ApiActionResult
            {
                Success = false,
                Message = errorMsg,
                IsForbidden = response.StatusCode == System.Net.HttpStatusCode.Forbidden,
                Restriction = restriction
            };
        }

        public async Task<bool> DeleteReviewAsync(int reviewId)
        {
            try
            {
                var response = await _httpClient.DeleteAsync($"reviews/{reviewId}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка видалення відгуку: {ex.Message}");
                return false;
            }
        }

        private class UploadResponse
        {
            public string Url { get; set; } = string.Empty;
        }
    }
}
