using NovaGames.API.DTOs;
using NovaGames.Core.Entities;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NovaGames.API.Services
{
    public interface ISubscriptionService
    {
        Task<List<DigitalGame>> GetPoolGamesForSubscriptionAsync(SubscriptionGame subGame);

        Task<HashSet<int>> GetActiveCoveredGameIdsAsync(int userId, DateTime? utcNow = null);

        Task<(UserSubscription Subscription, List<int> AddedLibraryGameIds)> ActivateOrExtendSubscriptionAsync(
            int userId,
            SubscriptionGame subGame,
            string paymentMethod,
            string paymentStatus,
            bool? enableAutoRenew = null,
            DateTime? utcNow = null);

        Task<SubscriptionRenewalResult> ProcessSingleExpiredSubscriptionAsync(
            UserSubscription subscription,
            bool forceExpireNow = false);

        Task<int> ProcessAllExpiredSubscriptionsAsync(CancellationToken cancellationToken = default);
    }
}
