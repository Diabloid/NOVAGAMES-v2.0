using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Services;
using NovaGames.Core.Models;
using NovaGames.UI.Services;
using NovaGames.UI.Views;
using System.Windows;

namespace NovaGames.UI
{
    public partial class App : Application
    {
        // Головний контейнер програми (DI Container)
        public static IHost? AppHost { get; private set; }

        // Зберігаємо логер окремо для обробки аварійних помилок
        private ILogger? _appLogger;

        public App()
        {
            // Налаштування DI контейнера
            AppHost = Host.CreateDefaultBuilder()
                .ConfigureServices((hostContext, services) =>
                {
                    // 1. РЕЄСТРУЄМО БАЗОВІ СЕРВІСИ
                    services.AddSingleton<ILogger, JsonLogger>();
                    services.AddSingleton<UserSession>();
                    services.AddSingleton<TokenStorageService>();
                    services.AddSingleton<INavigationService, WindowNavigationService>();
                    services.AddSingleton<GameInstallerService>();

                    // 2. МЕРЕЖЕВИЙ ШАР (IHttpClientFactory + AuthHeaderHandler)
                    services.AddTransient<AuthHeaderHandler>();

                    string GetApiBase(IServiceProvider sp)
                    {
                        var config = sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
                        var baseUrl = config["ApiSettings:BaseUrl"] ?? "https://localhost:7232";
                        return baseUrl.TrimEnd('/') + "/api/v1/";
                    }

                    services.AddHttpClient<AuthApiService>((sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    });

                    services.AddHttpClient<GameApiService>((sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    }).AddHttpMessageHandler<AuthHeaderHandler>();

                    services.AddHttpClient<UserApiService>((sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    }).AddHttpMessageHandler<AuthHeaderHandler>();

                    services.AddHttpClient(CartApiService.HttpClientName, (sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    }).AddHttpMessageHandler<AuthHeaderHandler>();
                    services.AddSingleton<CartApiService>();

                    services.AddHttpClient<ModerationApiService>((sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    }).AddHttpMessageHandler<AuthHeaderHandler>();

                    services.AddHttpClient<OrderApiService>((sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    }).AddHttpMessageHandler<AuthHeaderHandler>();

                    services.AddHttpClient<SubscriptionApiService>((sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    }).AddHttpMessageHandler<AuthHeaderHandler>();

                    services.AddHttpClient<AuditLogApiService>((sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    }).AddHttpMessageHandler<AuthHeaderHandler>();

                    services.AddHttpClient<DeveloperApiService>((sp, client) =>
                    {
                        client.BaseAddress = new Uri(GetApiBase(sp));
                    }).AddHttpMessageHandler<AuthHeaderHandler>();

                    // 3. РЕЄСТРУЄМО VIEWMODELS (MVVM)
                    services.AddTransient<NovaGames.UI.ViewModels.MainWindowViewModel>();
                    services.AddTransient<NovaGames.UI.ViewModels.StoreViewModel>();
                    services.AddTransient<NovaGames.UI.ViewModels.CartViewModel>();
                    services.AddTransient<NovaGames.UI.ViewModels.LibraryViewModel>();
                    services.AddTransient<NovaGames.UI.ViewModels.AdminViewModel>();
                    services.AddTransient<NovaGames.UI.ViewModels.ModeratorViewModel>();
                    services.AddTransient<NovaGames.UI.ViewModels.ProfileViewModel>();
                    services.AddTransient<NovaGames.UI.ViewModels.GameDetailsViewModel>();

                    // 4. РЕЄСТРУЄМО ВІКНА ТА ПРЕДСТАВЛЕННЯ
                    services.AddTransient<LoginWindow>();
                    services.AddTransient<RegisterWindow>();
                    services.AddTransient<MainWindow>();
                    services.AddTransient<StoreView>();
                    services.AddTransient<LibraryView>();
                    services.AddTransient<AdminView>();
                    services.AddTransient<ModeratorView>();
                    services.AddTransient<DeveloperPortalView>();
                    services.AddTransient<CartView>();
                    services.AddTransient<ProfileView>();
                    services.AddTransient<GameDetailsView>();
                })
                .Build();
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Вмикаємо глобальний плавний інерційний скрол (VSync) для всіх ScrollViewer
            NovaGames.UI.Helpers.SmoothScrollHelper.RegisterGlobally();

            // 1. Глобальний перехоплювач помилок
            this.DispatcherUnhandledException += App_DispatcherUnhandledException;

            // Запускаємо хост
            await AppHost!.StartAsync();

            try
            {
                _appLogger = AppHost.Services.GetRequiredService<ILogger>();
                await _appLogger.LogAsync("Application Host started successfully.", LogType.INFO);

                // 1. Дістаємо сервіси для перевірки токенів
                var tokenStorage = AppHost.Services.GetRequiredService<TokenStorageService>();
                var authService = AppHost.Services.GetRequiredService<AuthApiService>();
                var userSession = AppHost.Services.GetRequiredService<UserSession>();
                var navigationService = AppHost.Services.GetRequiredService<INavigationService>();

                // 2. Отримуємо збережені токени
                var (savedToken, savedRefreshToken) = tokenStorage.GetTokens();

                if (!string.IsNullOrEmpty(savedToken) && !string.IsNullOrEmpty(savedRefreshToken))
                {
                    await _appLogger.LogAsync("Found saved tokens. Attempting auto-login...", LogType.INFO);

                    // Метод RefreshTokensAsync читає токени з сесії, тому ми спочатку кладемо зашифровані токени з диску в сесію:
                    userSession.Token = savedToken;
                    userSession.RefreshToken = savedRefreshToken;

                    // Тепер викликаємо метод (БЕЗ АРГУМЕНТІВ), і він поверне true або false
                    bool isSuccess = await authService.RefreshTokensAsync();

                    if (isSuccess)
                    {
                        await _appLogger.LogAsync($"Auto-login successful for user: {userSession.CurrentUser?.Username}", LogType.INFO);

                        // Відкриваємо MainWindow одразу в максимізованому стані
                        var mainWindow = AppHost.Services.GetRequiredService<MainWindow>();
                        mainWindow.WindowState = WindowState.Maximized;
                        mainWindow.Show();
                        return; // Виходимо, щоб не відкривати LoginWindow
                    }
                    else
                    {
                        // Якщо токен прострочений або сервер відхилив - чистимо сесію
                        userSession.Token = null;
                        userSession.RefreshToken = null;

                        if (!string.IsNullOrEmpty(authService.LastBanMessage))
                        {
                            MessageBox.Show(authService.LastBanMessage, "Акаунт заблоковано", MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                    }
                }

                // 3. Якщо автологін не вдався або токенів немає — відкриваємо LoginWindow
                await _appLogger.LogAsync("Auto-login skipped or failed. Showing LoginWindow.", LogType.INFO);
                var loginWindow = AppHost.Services.GetRequiredService<LoginWindow>();
                loginWindow.Show();
            }
            catch (Exception ex)
            {
                if (_appLogger != null)
                {
                    await _appLogger.LogAsync($"CRITICAL STARTUP ERROR: {ex.Message}", LogType.ERROR);
                }
                MessageBox.Show($"Критична помилка під час запуску: {ex.Message}", "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }

        protected override async void OnExit(ExitEventArgs e)
        {
            if (AppHost != null)
            {
                await AppHost.StopAsync();
            }
            base.OnExit(e);
        }

        // Цей метод ловить ВСІ помилки, які ми забули огорнути в try-catch
        private void App_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            if (_appLogger != null)
            {
                _ = _appLogger.LogAsync($"UNHANDLED EXCEPTION: {e.Exception.Message}\nStack Trace: {e.Exception.StackTrace}", LogType.ERROR);
            }

            MessageBox.Show($"Сталася неочікувана помилка: {e.Exception.Message}", "Ауч!", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }
    }
}