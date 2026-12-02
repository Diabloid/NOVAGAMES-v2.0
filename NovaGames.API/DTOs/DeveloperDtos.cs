using NovaGames.Core.Entities;
using System;
using System.Collections.Generic;

namespace NovaGames.API.DTOs
{
    public class SubmitDeveloperApplicationDto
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
    }

    public class MyDeveloperStatusResponseDto
    {
        public bool IsDeveloper { get; set; }
        public string? StudioName { get; set; }
        public DeveloperApplicationResponseDto? LatestApplication { get; set; }
    }

    public class AdminReasonDto
    {
        public string Reason { get; set; } = string.Empty;
    }

    public class UpdateDiscountDto
    {
        public decimal Discount { get; set; }
    }

    public class UpdateDeveloperFlagDto
    {
        public bool IsDeveloper { get; set; }
        public string? StudioName { get; set; }
    }

    public class UpdateModeratorFlagDto
    {
        public bool IsModerator { get; set; }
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
    }
}
