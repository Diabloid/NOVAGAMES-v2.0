using NovaGames.API.DTOs;
using NovaGames.Core.Entities;

namespace NovaGames.API.Helpers
{
    public static class ModerationHelper
    {
        public const string DefaultBanReason = "Порушення правил платформи";
        public const string DefaultMuteReason = "Порушення правил спільноти";

        public static bool CanModerate(UserRole actorRole, UserRole targetRole)
        {
            if (targetRole == UserRole.SuperAdmin)
                return false;

            return (int)actorRole > (int)targetRole;
        }

        public static string FormatBanMessage(User user)
        {
            string reason = string.IsNullOrWhiteSpace(user.BanReason) ? DefaultBanReason : user.BanReason;

            if (!user.BannedUntil.HasValue)
            {
                return $"Ваш акаунт заблоковано назавжди. Причина: {reason}";
            }

            return $"Ваш акаунт заблоковано до {user.BannedUntil.Value:dd.MM.yyyy HH:mm} UTC. Причина: {reason}";
        }

        public static RestrictionErrorDto CreateBanError(User user)
        {
            string reason = string.IsNullOrWhiteSpace(user.BanReason) ? DefaultBanReason : user.BanReason;

            return new RestrictionErrorDto
            {
                Code = "USER_BANNED",
                Message = FormatBanMessage(user),
                Reason = reason,
                IsPermanent = !user.BannedUntil.HasValue,
                UntilUtc = user.BannedUntil
            };
        }

        public static string FormatMuteMessage(User user)
        {
            string reason = string.IsNullOrWhiteSpace(user.MuteReason) ? DefaultMuteReason : user.MuteReason;

            if (!user.MutedUntil.HasValue)
            {
                return $"Вам назавжди заборонено залишати та редагувати відгуки. Причина: {reason}";
            }

            return $"Вам заборонено залишати та редагувати відгуки до {user.MutedUntil.Value:dd.MM.yyyy HH:mm} UTC. Причина: {reason}";
        }

        public static RestrictionErrorDto CreateMuteError(User user)
        {
            string reason = string.IsNullOrWhiteSpace(user.MuteReason) ? DefaultMuteReason : user.MuteReason;

            return new RestrictionErrorDto
            {
                Code = "USER_MUTED",
                Message = FormatMuteMessage(user),
                Reason = reason,
                IsPermanent = !user.MutedUntil.HasValue,
                UntilUtc = user.MutedUntil
            };
        }

        public static bool TryCalculateExpiryUtc(int? durationDays, int? durationHours, DateTime utcNow, out DateTime? untilUtc, out string? error)
        {
            untilUtc = null;
            error = null;

            if (!durationDays.HasValue && !durationHours.HasValue)
            {
                // Перманентне обмеження
                return true;
            }

            int days = durationDays ?? 0;
            int hours = durationHours ?? 0;

            if (days < 0 || hours < 0)
            {
                error = "Тривалість не може бути від'ємною.";
                return false;
            }

            if (days == 0 && hours == 0)
            {
                error = "Вкажіть тривалість більше нуля або залиште поля порожніми для перманентного обмеження.";
                return false;
            }

            untilUtc = utcNow.AddDays(days).AddHours(hours);
            return true;
        }
    }
}
