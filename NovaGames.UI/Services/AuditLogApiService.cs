using NovaGames.UI.Models.DTOs;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    // Типізований HTTP-клієнт для перегляду й експорту аудит-логів (api/v1/audit-logs) та перевірки стану сервера
    public class AuditLogApiService
    {
        private readonly HttpClient _httpClient;
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public AuditLogApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<PagedAuditLogsResponseDto> GetLogsAsync(
            string? actionType = null,
            int? userId = null,
            string? search = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null,
            int page = 1,
            int pageSize = 25)
        {
            try
            {
                string url = BuildUrl("audit-logs", actionType, userId, search, dateFrom, dateTo, page, pageSize);
                var response = await _httpClient.GetAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<PagedAuditLogsResponseDto>(JsonOptions);
                    if (result != null) return result;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження аудит-логів: {ex.Message}");
            }

            return new PagedAuditLogsResponseDto();
        }

        public async Task<(bool Success, byte[]? CsvBytes, string ErrorMessage)> ExportCsvAsync(
            string? actionType = null,
            int? userId = null,
            string? search = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null)
        {
            try
            {
                string url = BuildUrl("audit-logs/export", actionType, userId, search, dateFrom, dateTo, null, null);
                var response = await _httpClient.GetAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    var bytes = await response.Content.ReadAsByteArrayAsync();
                    return (true, bytes, string.Empty);
                }

                string err = await response.Content.ReadAsStringAsync();
                return (false, null, string.IsNullOrWhiteSpace(err) ? $"HTTP {(int)response.StatusCode}" : err);
            }
            catch (Exception ex)
            {
                return (false, null, $"Помилка з'єднання: {ex.Message}");
            }
        }

        public async Task<(bool IsOnline, string Version)> CheckServerHealthAsync()
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                var response = await _httpClient.GetAsync("health", cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<ServerHealthDto>(JsonOptions, cts.Token);
                    return (true, data?.Version ?? "2.0.0");
                }
            }
            catch
            {
                // Сервер недоступний або таймаут
            }

            return (false, string.Empty);
        }

        private static string BuildUrl(
            string basePath,
            string? actionType,
            int? userId,
            string? search,
            DateTime? dateFrom,
            DateTime? dateTo,
            int? page,
            int? pageSize)
        {
            var queryParts = new List<string>();

            if (!string.IsNullOrWhiteSpace(actionType) && !actionType.Equals("ALL", StringComparison.OrdinalIgnoreCase))
                queryParts.Add($"actionType={Uri.EscapeDataString(actionType.Trim())}");

            if (userId.HasValue)
                queryParts.Add($"userId={userId.Value}");

            if (!string.IsNullOrWhiteSpace(search))
                queryParts.Add($"search={Uri.EscapeDataString(search.Trim())}");

            if (dateFrom.HasValue)
                queryParts.Add($"dateFrom={dateFrom.Value:yyyy-MM-dd}");

            if (dateTo.HasValue)
                queryParts.Add($"dateTo={dateTo.Value:yyyy-MM-dd}");

            if (page.HasValue)
                queryParts.Add($"page={page.Value}");

            if (pageSize.HasValue)
                queryParts.Add($"pageSize={pageSize.Value}");

            return queryParts.Count > 0 ? $"{basePath}?{string.Join("&", queryParts)}" : basePath;
        }
    }
}
