using NovaGames.Core.Entities;
using System.ComponentModel.DataAnnotations;

namespace NovaGames.API.DTOs
{
    public class RestrictionErrorDto
    {
        public string Code { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public bool IsPermanent { get; set; }
        public DateTime? UntilUtc { get; set; }
    }

    public class BanUserDto
    {
        public int? DurationDays { get; set; }
        public int? DurationHours { get; set; }

        [Required(ErrorMessage = "Причина блокування є обов'язковою.")]
        [MaxLength(500)]
        public string Reason { get; set; } = string.Empty;
    }

    public class MuteUserDto
    {
        public int? DurationDays { get; set; }
        public int? DurationHours { get; set; }

        [Required(ErrorMessage = "Причина муту є обов'язковою.")]
        [MaxLength(500)]
        public string Reason { get; set; } = string.Empty;
    }

    public class CreateReviewReportDto
    {
        [Required(ErrorMessage = "Вкажіть причину скарги.")]
        [MaxLength(500)]
        public string Reason { get; set; } = string.Empty;
    }

    public class ResolveReportDto
    {
        public bool DeleteReview { get; set; } = true;
        public bool MuteAuthor { get; set; } = false;
        public int? MuteDurationDays { get; set; }
        public int? MuteDurationHours { get; set; }

        [MaxLength(500)]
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
    }
}
