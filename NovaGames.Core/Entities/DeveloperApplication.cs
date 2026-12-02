using NovaGames.Core.Interfaces;
using System;

namespace NovaGames.Core.Entities
{
    public class DeveloperApplication : IEntity
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public User? User { get; set; }

        public string StudioName { get; set; } = string.Empty;
        public string ContactInfo { get; set; } = string.Empty;
        public string Pitch { get; set; } = string.Empty;
        public string? PortfolioUrl { get; set; }
        public string? SampleGameInfo { get; set; }

        public DeveloperApplicationStatus Status { get; set; } = DeveloperApplicationStatus.Pending;
        public string? AdminComment { get; set; }
        public int? ReviewedByAdminId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
    }
}
