using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NovaGames.Core.Interfaces;
using NovaGames.Core.Services;
using NovaGames.UI.Services;
using NovaGames.UI.ViewModels;
using System;
using System.Collections.Generic;
using Xunit;

namespace NovaGames.Testing
{
    public class DependencyInjectionTests
    {
        private readonly IServiceProvider _serviceProvider;

        public DependencyInjectionTests()
        {
            var inMemoryConfig = new Dictionary<string, string?>
            {
                { "ApiSettings:BaseUrl", "https://localhost:7232" }
            };

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(inMemoryConfig)
                .Build();

            var services = new ServiceCollection();

            services.AddSingleton<IConfiguration>(configuration);
            services.AddSingleton<ILogger, JsonLogger>();
            services.AddSingleton<UserSession>();
            services.AddSingleton<TokenStorageService>();
            services.AddSingleton<INavigationService, WindowNavigationService>();
            services.AddSingleton<GameInstallerService>();

            services.AddTransient<AuthHeaderHandler>();

            string GetApiBase(IServiceProvider sp)
            {
                var config = sp.GetRequiredService<IConfiguration>();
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

            // ViewModels
            services.AddTransient<MainWindowViewModel>();
            services.AddTransient<StoreViewModel>();
            services.AddTransient<CartViewModel>();
            services.AddTransient<LibraryViewModel>();
            services.AddTransient<AdminViewModel>();
            services.AddTransient<ModeratorViewModel>();
            services.AddTransient<ProfileViewModel>();
            services.AddTransient<GameDetailsViewModel>();

            _serviceProvider = services.BuildServiceProvider();
        }

        [Theory]
        [InlineData(typeof(ILogger))]
        [InlineData(typeof(UserSession))]
        [InlineData(typeof(TokenStorageService))]
        [InlineData(typeof(INavigationService))]
        [InlineData(typeof(GameInstallerService))]
        [InlineData(typeof(AuthHeaderHandler))]
        [InlineData(typeof(AuthApiService))]
        [InlineData(typeof(GameApiService))]
        [InlineData(typeof(UserApiService))]
        [InlineData(typeof(CartApiService))]
        [InlineData(typeof(ModerationApiService))]
        [InlineData(typeof(OrderApiService))]
        [InlineData(typeof(SubscriptionApiService))]
        [InlineData(typeof(AuditLogApiService))]
        [InlineData(typeof(DeveloperApiService))]
        public void Service_CanBeResolved_FromDI(Type serviceType)
        {
            var service = _serviceProvider.GetRequiredService(serviceType);
            Assert.NotNull(service);
        }

        [Theory]
        [InlineData(typeof(MainWindowViewModel))]
        [InlineData(typeof(StoreViewModel))]
        [InlineData(typeof(CartViewModel))]
        [InlineData(typeof(LibraryViewModel))]
        [InlineData(typeof(AdminViewModel))]
        [InlineData(typeof(ModeratorViewModel))]
        [InlineData(typeof(ProfileViewModel))]
        [InlineData(typeof(GameDetailsViewModel))]
        public void ViewModel_CanBeResolved_FromDI(Type viewModelType)
        {
            var vm = _serviceProvider.GetRequiredService(viewModelType);
            Assert.NotNull(vm);
        }

        [Fact]
        public void CartApiService_IsSingleton_SoCartEventsAreSharedAcrossViews()
        {
            var first = _serviceProvider.GetRequiredService<CartApiService>();
            var second = _serviceProvider.GetRequiredService<CartApiService>();

            Assert.Same(first, second);
        }
    }
}
