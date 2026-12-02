using NovaGames.Core.Entities;
using System;
using System.Text.Json.Serialization;

namespace NovaGames.UI.Models.DTOs
{
    public class RestrictionErrorDto
    {
        public string Code { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public bool IsPermanent { get; set; }
        public DateTime? UntilUtc { get; set; }
    }

    public class ApiActionResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public bool IsForbidden { get; set; }
        public RestrictionErrorDto? Restriction { get; set; }
    }

    public class BanUserRequest
    {
        public int? DurationDays { get; set; }
        public int? DurationHours { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class MuteUserRequest
    {
        public int? DurationDays { get; set; }
        public int? DurationHours { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class CreateReviewReportRequest
    {
        public string Reason { get; set; } = string.Empty;
    }

    public class ResolveReportRequest
    {
        public bool DeleteReview { get; set; } = true;
        public bool MuteAuthor { get; set; } = false;
        public int? MuteDurationDays { get; set; }
        public int? MuteDurationHours { get; set; }
        public string? MuteReason { get; set; }
    }

    public class ModerationUserDto
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string? Email { get; set; }
        public UserRole Role { get; set; }
        public string? AvatarUrl { get; set; }
        public string AvatarBorderColorHex { get; set; } = "#00ADEF";
        public DateTime LastLoginDate { get; set; }

        public bool IsBanned { get; set; }
        public DateTime? BannedUntil { get; set; }
        public string? BanReason { get; set; }

        public bool IsMuted { get; set; }
        public DateTime? MutedUntil { get; set; }
        public string? MuteReason { get; set; }

        [JsonIgnore]
        public string RoleLabel => Role switch
        {
            UserRole.SuperAdmin => "🌟 SUPER ADMIN",
            UserRole.Admin => "🛡️ ADMIN",
            UserRole.Moderator => "🛠️ MODERATOR",
            _ => "🎮 CLIENT"
        };

        [JsonIgnore]
        public string RoleColorHex => Role switch
        {
            UserRole.SuperAdmin => "#FFB900",
            UserRole.Admin => "#FF5555",
            UserRole.Moderator => "#00D26A",
            _ => "#AAAAAA"
        };

        [JsonIgnore]
        public string BanStatusText => !IsBanned
            ? string.Empty
            : BannedUntil.HasValue
                ? $"ЗАБЛОКОВАНО до {BannedUntil.Value.ToLocalTime():dd.MM.yyyy HH:mm}"
                : "ЗАБЛОКОВАНО НАЗАВЖДИ";

        [JsonIgnore]
        public string MuteStatusText => !IsMuted
            ? string.Empty
            : MutedUntil.HasValue
                ? $"МУТ до {MutedUntil.Value.ToLocalTime():dd.MM.yyyy HH:mm}"
                : "МУТ НАЗАВЖДИ";

        [JsonIgnore]
        public bool HasAnyRestriction => IsBanned || IsMuted;
    }

    public class ReviewReportResponseDto
    {
        public int Id { get; set; }
        public int? ReviewId { get; set; }
        public int? ProductId { get; set; }
        public string? GameTitle { get; set; }
        public int? ReviewRating { get; set; }
        public string ReviewText { get; set; } = string.Empty;

        public int? ReportedUserId { get; set; }
        public string ReportedUsername { get; set; } = string.Empty;

        public int ReporterUserId { get; set; }
        public string ReporterUsername { get; set; } = string.Empty;

        public string Reason { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public ReportStatus Status { get; set; }

        public string? ResolvedByUsername { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public int TotalReportsForReview { get; set; }

        [JsonIgnore]
        public DateTime CreatedAtLocal => CreatedAt.Kind == DateTimeKind.Utc ? CreatedAt.ToLocalTime() : CreatedAt;

        [JsonIgnore]
        public bool IsPending => Status == ReportStatus.Pending;

        [JsonIgnore]
        public bool IsResolved => Status != ReportStatus.Pending;

        [JsonIgnore]
        public bool HasMultipleReports => TotalReportsForReview > 1;

        [JsonIgnore]
        public string MultipleReportsLabel => $"⚠ {TotalReportsForReview} скарг на цей відгук";

        [JsonIgnore]
        public string GameTitleDisplay => string.IsNullOrWhiteSpace(GameTitle) ? "Відгук видалено з каталогу" : GameTitle;

        [JsonIgnore]
        public string RatingDisplay => ReviewRating.HasValue ? $"★ {ReviewRating.Value} / 5" : "—";

        [JsonIgnore]
        public string StatusLabel => Status switch
        {
            ReportStatus.Pending => "ОЧІКУЄ",
            ReportStatus.Approved => "ЗАДОВОЛЕНО",
            ReportStatus.Dismissed => "ВІДХИЛЕНО",
            _ => Status.ToString()
        };

        [JsonIgnore]
        public string StatusColorHex => Status switch
        {
            ReportStatus.Pending => "#FFB900",
            ReportStatus.Approved => "#00D26A",
            ReportStatus.Dismissed => "#888888",
            _ => "#AAAAAA"
        };

        [JsonIgnore]
        public string ResolvedSummary => !IsResolved
            ? string.Empty
            : $"Розглянув: {ResolvedByUsername ?? "Модератор"} • {ResolvedAt?.ToLocalTime():dd.MM.yyyy HH:mm}";
    }
}
