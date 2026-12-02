using NovaGames.Core.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    public class CartApiService
    {
        public const string HttpClientName = "NovaGamesCartClient";

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly UserSession _userSession;

        // Кеш ідентифікаторів товарів у кошику (спільний для всіх вікон як Singleton)
        public HashSet<int> CartGameIds { get; private set; } = new HashSet<int>();

        // Подія для UI: сповіщає, коли кількість товарів змінилася
        public event Action<int>? CartCountChanged;

        public CartApiService(IHttpClientFactory httpClientFactory, UserSession userSession)
        {
            _httpClientFactory = httpClientFactory;
            _userSession = userSession;
        }

        private HttpClient CreateClient() => _httpClientFactory.CreateClient(HttpClientName);

        public void ClearLocalState()
        {
            CartGameIds.Clear();
            CartCountChanged?.Invoke(0);
        }

        public async Task LoadMyCartIdsAsync()
        {
            try
            {
                var response = await CreateClient().GetAsync("cart/my-cart-ids");
                if (response.IsSuccessStatusCode)
                {
                    var ids = await response.Content.ReadFromJsonAsync<List<int>>();
                    if (ids != null)
                    {
                        CartGameIds = new HashSet<int>(ids);
                        CartCountChanged?.Invoke(CartGameIds.Count);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження ID кошика: {ex.Message}");
            }
        }

        public async Task<List<Game>> GetCartGamesAsync()
        {
            try
            {
                var response = await CreateClient().GetAsync("cart/my-items");
                if (response.IsSuccessStatusCode)
                {
                    var games = await response.Content.ReadFromJsonAsync<List<Game>>();
                    if (games != null)
                    {
                        CartGameIds = new HashSet<int>(games.Select(g => g.Id));
                        CartCountChanged?.Invoke(CartGameIds.Count);
                        return games;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка завантаження товарів кошика: {ex.Message}");
            }

            return new List<Game>();
        }

        public async Task<bool> AddToCartAsync(int productId)
        {
            try
            {
                var response = await CreateClient().PostAsync($"cart/{productId}", null);
                if (response.IsSuccessStatusCode)
                {
                    CartGameIds.Add(productId);
                    CartCountChanged?.Invoke(CartGameIds.Count);
                    return true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка додавання до кошика: {ex.Message}");
            }

            return false;
        }

        public async Task<bool> RemoveFromCartAsync(int productId)
        {
            try
            {
                var response = await CreateClient().DeleteAsync($"cart/{productId}");
                if (response.IsSuccessStatusCode)
                {
                    CartGameIds.Remove(productId);
                    CartCountChanged?.Invoke(CartGameIds.Count);
                    return true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Помилка видалення з кошика: {ex.Message}");
            }

            return false;
        }

        public async Task<(bool Success, string ErrorMessage, CheckoutResponse? Data)> CheckoutAsync(CheckoutRequest request)
        {
            try
            {
                var response = await CreateClient().PostAsJsonAsync("cart/checkout", request);

                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<CheckoutResponse>();
                    CartGameIds.Clear();
                    CartCountChanged?.Invoke(0);
                    return (true, string.Empty, data);
                }
                else
                {
                    var errorMsg = await response.Content.ReadAsStringAsync();
                    return (false, errorMsg, null);
                }
            }
            catch (Exception ex)
            {
                return (false, $"Помилка з'єднання: {ex.Message}", null);
            }
        }
    }

    public class CheckoutResponse
    {
        public decimal NewBalance { get; set; }
        public List<int> AddedToLibraryIds { get; set; } = new();
    }

    public class CheckoutRequest
    {
        public string PaymentMethod { get; set; } = "Wallet"; // "Wallet" або "Card"
        public string CardNumber { get; set; } = string.Empty;
        public string ExpiryDate { get; set; } = string.Empty;
        public string Cvv { get; set; } = string.Empty;
        public bool SaveCard { get; set; }
    }
}
