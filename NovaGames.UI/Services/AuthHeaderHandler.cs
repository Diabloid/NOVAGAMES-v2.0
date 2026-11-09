using Microsoft.Extensions.DependencyInjection;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace NovaGames.UI.Services
{
    public class AuthHeaderHandler : DelegatingHandler
    {
        private readonly UserSession _userSession;
        private readonly IServiceProvider _serviceProvider;
        private static readonly SemaphoreSlim _refreshLock = new(1, 1);

        public AuthHeaderHandler(UserSession userSession, IServiceProvider serviceProvider)
        {
            _userSession = userSession;
            _serviceProvider = serviceProvider;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // 1. Якщо у сесії є токен і в запиті ще не задано Authorization — підставляємо його
            if (!string.IsNullOrEmpty(_userSession.Token) && request.Headers.Authorization == null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userSession.Token);
            }

            var response = await base.SendAsync(request, cancellationToken);

            // 2. Якщо сервер повернув 401 Unauthorized і у нас є RefreshToken — спробуємо оновити
            if (response.StatusCode == HttpStatusCode.Unauthorized && !string.IsNullOrEmpty(_userSession.RefreshToken))
            {
                await _refreshLock.WaitAsync(cancellationToken);
                try
                {
                    // Перевіряємо, чи інший потік уже не оновив токен поки ми чекали на семафор
                    if (!string.IsNullOrEmpty(_userSession.Token) &&
                        request.Headers.Authorization?.Parameter != _userSession.Token)
                    {
                        var retryRequest = await CloneHttpRequestMessageAsync(request);
                        retryRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userSession.Token);
                        return await base.SendAsync(retryRequest, cancellationToken);
                    }

                    var authService = _serviceProvider.GetRequiredService<AuthApiService>();
                    bool refreshed = await authService.RefreshTokensAsync();

                    if (refreshed && !string.IsNullOrEmpty(_userSession.Token))
                    {
                        var retryRequest = await CloneHttpRequestMessageAsync(request);
                        retryRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _userSession.Token);
                        return await base.SendAsync(retryRequest, cancellationToken);
                    }
                    else
                    {
                        _userSession.Clear();
                    }
                }
                finally
                {
                    _refreshLock.Release();
                }
            }

            return response;
        }

        private static async Task<HttpRequestMessage> CloneHttpRequestMessageAsync(HttpRequestMessage req)
        {
            var clone = new HttpRequestMessage(req.Method, req.RequestUri);

            if (req.Content != null)
            {
                var ms = new MemoryStream();
                await req.Content.CopyToAsync(ms);
                ms.Position = 0;
                clone.Content = new StreamContent(ms);

                if (req.Content.Headers != null)
                {
                    foreach (var header in req.Content.Headers)
                    {
                        clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                    }
                }
            }

            clone.Version = req.Version;

            foreach (var option in req.Options)
            {
                clone.Options.Set(new HttpRequestOptionsKey<object?>(option.Key), option.Value);
            }

            foreach (var header in req.Headers)
            {
                clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            return clone;
        }
    }
}
