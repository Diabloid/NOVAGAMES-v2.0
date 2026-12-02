using NovaGames.Core.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace NovaGames.UI.Models.DTOs
{
    public class SubmitDeveloperApplicationRequest
    {
        public string StudioName { get; set; } = string.Empty;
        public string ContactInfo { get; set; } = string.Empty;
        public string Pitch { get; set; } = string.Empty;
        public string? PortfolioUrl { get; set; }
        public string? SampleGameInfo { get; set; }
    }

    public class DeveloperApplicationResponseDto
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string UserEmail { get; set; } = string.Empty;
        public string UserRole { get; set; } = string.Empty;

        public string StudioName { get; set; } = string.Empty;
        public string ContactInfo { get; set; } = string.Empty;
        public string Pitch { get; set; } = string.Empty;
        public string? PortfolioUrl { get; set; }
        public string? SampleGameInfo { get; set; }

        public DeveloperApplicationStatus Status { get; set; }
        public string? AdminComment { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }

        [JsonIgnore]
        public DateTime CreatedAtLocal => CreatedAt.Kind == DateTimeKind.Utc ? CreatedAt.ToLocalTime() : CreatedAt;

        [JsonIgnore]
        public string StatusLabel => Status switch
        {
            DeveloperApplicationStatus.Pending => "На розгляді",
            DeveloperApplicationStatus.Approved => "Схвалено",
            DeveloperApplicationStatus.Rejected => "Відхилено",
            _ => Status.ToString()
        };

        [JsonIgnore]
        public string StatusColorHex => Status switch
        {
            DeveloperApplicationStatus.Pending => "#FFB900",
            DeveloperApplicationStatus.Approved => "#00D26A",
            DeveloperApplicationStatus.Rejected => "#FF5555",
            _ => "#AAAAAA"
        };

        [JsonIgnore]
        public bool IsPending => Status == DeveloperApplicationStatus.Pending;

        [JsonIgnore]
        public bool HasPortfolio => !string.IsNullOrWhiteSpace(PortfolioUrl);

        [JsonIgnore]
        public bool HasSampleGame => !string.IsNullOrWhiteSpace(SampleGameInfo);

        [JsonIgnore]
        public bool HasAdminComment => !string.IsNullOrWhiteSpace(AdminComment);
    }

    public class MyDeveloperStatusResponseDto
    {
        public bool IsDeveloper { get; set; }
        public string? StudioName { get; set; }
        public DeveloperApplicationResponseDto? LatestApplication { get; set; }
    }

    public class AdminGameSubmissionDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal Discount { get; set; }
        public decimal FinalPrice { get; set; }
        public string ProductType { get; set; } = "Digital";
        public List<string> Genres { get; set; } = new();
        public string CoverUrl { get; set; } = string.Empty;
        public string IconUrl { get; set; } = string.Empty;
        public List<string> Screenshots { get; set; } = new();
        public bool HasZipBuild { get; set; }
        public double DownloadSizeGb { get; set; }
        public bool IsPublished { get; set; }
        public GameStatus Status { get; set; }
        public string? ModeratorFeedback { get; set; }
        public int? DeveloperId { get; set; }
        public string DeveloperName { get; set; } = string.Empty;
        public string DeveloperUsername { get; set; } = string.Empty;
        public string DeveloperStudioName { get; set; } = string.Empty;
        public double ShippingWeightKg { get; set; }
        public int? StockQuantity { get; set; }
        public int DurationMonths { get; set; }
        public bool IncludesAllDigitalGames { get; set; }
        public GameRequirements? Requirements { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public DateTime? ReviewedAt { get; set; }

        [JsonIgnore]
        public string? DisplayCoverUrl => string.IsNullOrWhiteSpace(CoverUrl) ? null : CoverUrl;

        [JsonIgnore]
        public string DisplayGenres => Genres != null && Genres.Any() ? string.Join(", ", Genres) : "Без жанру";

        [JsonIgnore]
        public string ProductTypeLabel => ProductType switch
        {
            "Physical" => "Фізичне видання",
            "Subscription" => "Підписка",
            _ => "Цифрова гра"
        };

        [JsonIgnore]
        public string StatusLabel => FormatGameStatusLabel(Status, IsPublished);

        [JsonIgnore]
        public string StatusColorHex => FormatGameStatusColor(Status, IsPublished);

        [JsonIgnore]
        public string DeveloperDisplay
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(DeveloperName))
                    return string.IsNullOrWhiteSpace(DeveloperUsername) || DeveloperUsername == "Платформа" || DeveloperName.Equals(DeveloperUsername, StringComparison.OrdinalIgnoreCase)
                        ? DeveloperName
                        : $"{DeveloperName} (@{DeveloperUsername})";
                return string.IsNullOrWhiteSpace(DeveloperStudioName)
                    ? DeveloperUsername
                    : $"{DeveloperStudioName} (@{DeveloperUsername})";
            }
        }

        [JsonIgnore]
        public bool HasFeedback => !string.IsNullOrWhiteSpace(ModeratorFeedback);

        [JsonIgnore]
        public bool CanApproveSubmission => Status == GameStatus.PendingReview || Status == GameStatus.NeedsRevision || Status == GameStatus.Rejected;

        [JsonIgnore]
        public bool CanTogglePublish => Status == GameStatus.Published;

        [JsonIgnore]
        public string TogglePublishButtonText => IsPublished ? "Зняти з публікації" : "Опублікувати";

        [JsonIgnore]
        public bool CanRequestRevision => Status != GameStatus.Removed;

        [JsonIgnore]
        public bool CanRemove => Status != GameStatus.Removed;

        [JsonIgnore]
        public string ZipStatusText => ProductType != "Digital"
            ? "Не потрібен"
            : HasZipBuild
                ? $"Білд завантажено ({DownloadSizeGb:0.##} ГБ)"
                : "Білд ще не завантажено";

        public static string FormatGameStatusLabel(GameStatus status, bool isPublished) => status switch
        {
            GameStatus.Draft => "Чернетка",
            GameStatus.PendingReview => "На модерації",
            GameStatus.NeedsRevision => "Потребує правок",
            GameStatus.Published => isPublished ? "Опубліковано" : "Приховано адміном",
            GameStatus.Rejected => "Відхилено",
            GameStatus.Removed => "Видалено адміном",
            _ => status.ToString()
        };

        public static string FormatGameStatusColor(GameStatus status, bool isPublished) => status switch
        {
            GameStatus.Draft => "#888888",
            GameStatus.PendingReview => "#00ADEF",
            GameStatus.NeedsRevision => "#FFB900",
            GameStatus.Published => isPublished ? "#00D26A" : "#AAAAAA",
            GameStatus.Rejected => "#FF5555",
            GameStatus.Removed => "#FF5555",
            _ => "#AAAAAA"
        };
    }
}
