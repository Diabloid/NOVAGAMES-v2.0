using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace NovaGames.API.Services
{
    /// <summary>
    /// Фонова служба перевірки та автоподовження прострочених підписок Nova Pass.
    /// Виконується через 10 секунд після старту API і далі щогодини.
    /// </summary>
    public class SubscriptionBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<SubscriptionBackgroundService> _logger;
        private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

        public SubscriptionBackgroundService(
            IServiceScopeFactory scopeFactory,
            ILogger<SubscriptionBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Невелика пауза після запуску хоста, щоб не гальмувати ініціалізацію API
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await RunCheckSafeAsync(stoppingToken);

            using var timer = new PeriodicTimer(CheckInterval);
            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunCheckSafeAsync(stoppingToken);
            }
        }

        private async Task RunCheckSafeAsync(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var subscriptionService = scope.ServiceProvider.GetRequiredService<ISubscriptionService>();
                int count = await subscriptionService.ProcessAllExpiredSubscriptionsAsync(stoppingToken);

                if (count > 0)
                {
                    _logger.LogInformation("SubscriptionBackgroundService обробив {Count} прострочених підписок.", count);
                }
            }
            catch (OperationCanceledException)
            {
                // Нормальне завершення при зупинці сервера
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Помилка під час фонової перевірки підписок.");
            }
        }
    }
}
