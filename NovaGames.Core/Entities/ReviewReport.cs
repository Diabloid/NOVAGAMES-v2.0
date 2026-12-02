using NovaGames.Core.Interfaces;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NovaGames.Core.Entities
{
    public class ReviewReport : IEntity
    {
        public int Id { get; set; }

        // Посилання на відгук (nullable, щоб після видалення відгуку історія скарги зберігалася)
        public int? ReviewId { get; set; }

        [ForeignKey(nameof(ReviewId))]
        public Review? Review { get; set; }

        // Хто надіслав скаргу
        public int ReporterUserId { get; set; }

        [ForeignKey(nameof(ReporterUserId))]
        public User? ReporterUser { get; set; }

        // Автор відгуку, на якого подано скаргу
        public int? ReportedUserId { get; set; }

        [ForeignKey(nameof(ReportedUserId))]
        public User? ReportedUser { get; set; }

        // Збережений текст відгуку на момент подачі скарги
        public string? ReviewTextSnapshot { get; set; }

        [Required]
        [MaxLength(500)]
        public string Reason { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ReportStatus Status { get; set; } = ReportStatus.Pending;

        // Хто та коли розглянув скаргу
        public int? ResolvedByUserId { get; set; }

        [ForeignKey(nameof(ResolvedByUserId))]
        public User? ResolvedByUser { get; set; }

        public DateTime? ResolvedAt { get; set; }
    }
}
