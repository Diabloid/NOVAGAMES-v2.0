using NovaGames.Core.Entities;
using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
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
                var request = new LoginRequest { Username = username, Password = password };
                var response = await _httpClient.PostAsJsonAsync("auth/login", request);

                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<AuthResponse>();
                }

                return null;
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
                    var result = await response.Content.ReadFromJsonAsync<AuthResponse>();
                    if (result != null)
                    {
                        _userSession.Token = result.Token;
                        _userSession.RefreshToken = result.RefreshToken;
                        _userSession.CurrentUser = result.User;

                        _tokenStorage.SaveTokens(result.Token, result.RefreshToken);
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"RefreshTokensAsync error: {ex.Message}");
            }

            return false;
        }
    }
}
