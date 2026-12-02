using NovaGames.Core.Interfaces;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace NovaGames.Core.Entities
{
    public class User : IEntity
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        [JsonIgnore]
        public string PasswordHash { get; set; } = string.Empty;
        public UserRole Role { get; set; } = UserRole.Client;
        public bool IsDeveloper { get; set; } = false;
        public bool IsModerator { get; set; } = false;
        public string? DeveloperStudioName { get; set; }
        public decimal WalletBalance { get; set; } = 0.0m;
        public DateTime LastLoginDate { get; set; } = DateTime.UtcNow;
        public string? AvatarUrl { get; set; }
        public string? RefreshToken { get; set; }
        public DateTime? RefreshTokenExpiryTime { get; set; }
        public string? Email { get; set; }
        public string AvatarBorderColorHex { get; set; } = "#00ADEF";
        public ICollection<SavedCard> SavedCards { get; set; } = new List<SavedCard>();

        // Поля блокування (бану) акаунта
        public bool IsBanned { get; set; } = false;
        public DateTime? BannedUntil { get; set; }
        public string? BanReason { get; set; }

        // Поля муту (заборона писати/редагувати відгуки)
        public bool IsMuted { get; set; } = false;
        public DateTime? MutedUntil { get; set; }
        public string? MuteReason { get; set; }

        // Дані доставки за замовчуванням (для фізичного мерчу)
        public string? RecipientName { get; set; }
        public string? DeliveryCity { get; set; }
        public string? DeliveryPostOffice { get; set; }
        public string? DeliveryZipCode { get; set; }
        public string? DeliveryPhone { get; set; }

        public bool HasCompleteDeliveryDetails()
        {
            return !string.IsNullOrWhiteSpace(DeliveryCity)
                && !string.IsNullOrWhiteSpace(DeliveryPostOffice)
                && !string.IsNullOrWhiteSpace(DeliveryPhone);
        }

        [NotMapped]
        [JsonIgnore]
        public bool IsCurrentlyBanned => IsBanActive();

        [NotMapped]
        [JsonIgnore]
        public bool IsCurrentlyMuted => IsMuteActive();

        [NotMapped]
        [JsonIgnore]
        public bool ShowModeratorBadge => IsModerator && Role != UserRole.Moderator;

        public bool HasModeratorAccess() => Role == UserRole.Moderator || IsModerator;

        public bool IsBanActive(DateTime? utcNow = null)
        {
            if (!IsBanned) return false;
            var now = utcNow ?? DateTime.UtcNow;
            return !BannedUntil.HasValue || BannedUntil.Value > now;
        }

        public bool IsMuteActive(DateTime? utcNow = null)
        {
            if (!IsMuted) return false;
            var now = utcNow ?? DateTime.UtcNow;
            return !MutedUntil.HasValue || MutedUntil.Value > now;
        }

        public void ClearBan()
        {
            IsBanned = false;
            BannedUntil = null;
            BanReason = null;
        }

        public void ClearMute()
        {
            IsMuted = false;
            MutedUntil = null;
            MuteReason = null;
        }
    }
}