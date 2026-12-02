using NovaGames.Core.Entities;
using NovaGames.UI.Models.DTOs;
using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    public class AccountBannedException : Exception
    {
        public RestrictionErrorDto? Restriction { get; }

        public AccountBannedException(string message, RestrictionErrorDto? restriction = null) : base(message)
        {
            Restriction = restriction;
        }
    }

    public class LoginRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class RefreshRequest
    {
        public string Token { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
    }

    public class AuthResponse
    {
        public User User { get; set; } = null!;
        public string Token { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
    }

    public class AuthApiService
    {
        private readonly HttpClient _httpClient;
        private readonly UserSession _userSession;
        private readonly TokenStorageService _tokenStorage;
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public string? LastBanMessage { get; private set; }

        public AuthApiService(HttpClient httpClient, UserSession userSession, TokenStorageService tokenStorage)
        {
            _httpClient = httpClient;
            _userSession = userSession;
            _tokenStorage = tokenStorage;
        }

        public async Task<AuthResponse?> AuthenticateAsync(string username, string password)
        {
            try
            {
                LastBanMessage = null;
                var request = new LoginRequest { Username = username, Password = password };
                var response = await _httpClient.PostAsJsonAsync("auth/login", request);

                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    var (message, restriction) = await ParseBanErrorAsync(response);
                    LastBanMessage = message;
                    throw new AccountBannedException(message, restriction);
                }

                return null;
            }
            catch (AccountBannedException)
            {
                throw;
            }
            catch (HttpRequestException)
            {
                throw new Exception("Не вдалося підключитися до сервера. Перевірте підключення.");
            }
        }

        public async Task<bool> RegisterAsync(string username, string password)
        {
            try
            {
                var request = new RegisterRequest { Username = username, Password = password };
                var response = await _httpClient.PostAsJsonAsync("auth/register", request);
                return response.IsSuccessStatusCode;
            }
            catch (HttpRequestException)
            {
                throw new Exception("Не вдалося підключитися до сервера. Перевірте підключення.");
            }
        }

        public async Task<bool> RefreshTokensAsync()
        {
            LastBanMessage = null;
            if (string.IsNullOrEmpty(_userSession.Token) || string.IsNullOrEmpty(_userSession.RefreshToken))
                return false;

            var request = new RefreshRequest
            {
                Token = _userSession.Token,
                RefreshToken = _userSession.RefreshToken
            };

            try
            {
                var response = await _httpClient.PostAsJsonAsync("auth/refresh", request);

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
                    if (result != null)
                    {
                        _userSession.Token = result.Token;
                        _userSession.RefreshToken = result.RefreshToken;
                        _userSession.CurrentUser = result.User;

                        _tokenStorage.SaveTokens(result.Token, result.RefreshToken);
                        return true;
                    }
                }
                else if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    var (message, _) = await ParseBanErrorAsync(response);
                    LastBanMessage = message;
                    _tokenStorage.ClearToken();
                    _userSession.Clear();
                    return false;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"RefreshTokensAsync error: {ex.Message}");
            }

            return false;
        }

        private static async Task<(string Message, RestrictionErrorDto? Restriction)> ParseBanErrorAsync(HttpResponseMessage response)
        {
            string body = await response.Content.ReadAsStringAsync();
            try
            {
                var restriction = JsonSerializer.Deserialize<RestrictionErrorDto>(body, JsonOptions);
                if (restriction != null)
                {
                    string reason = string.IsNullOrWhiteSpace(restriction.Reason) ? "Порушення правил платформи" : restriction.Reason;
                    string formatted = restriction.IsPermanent || !restriction.UntilUtc.HasValue
                        ? $"Ваш акаунт заблоковано назавжди.\nПричина: {reason}"
                        : $"Ваш акаунт заблоковано до {restriction.UntilUtc.Value.ToLocalTime():dd.MM.yyyy HH:mm}.\nПричина: {reason}";
                    return (formatted, restriction);
                }
            }
            catch { }

            return (string.IsNullOrWhiteSpace(body) ? "Ваш акаунт заблоковано." : body.Trim('"'), null);
        }
    }
}
