using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.DTOs;
using NovaGames.API.Helpers;
using NovaGames.API.Services;
using NovaGames.Core.Entities;
using System.Security.Claims;

namespace NovaGames.API.Controllers
{
    [Route("api/v1/[controller]")]
    [ApiController]
    [Authorize(Roles = "Moderator,Admin,SuperAdmin")]
    public class ModerationController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLog;

        public ModerationController(AppDbContext context, IAuditLogService auditLog)
        {
            _context = context;
            _auditLog = auditLog;
        }

        // GET: api/v1/moderation/users?search=ivan&status=banned
        [HttpGet("users")]
        public async Task<ActionResult<IEnumerable<ModerationUserDto>>> GetUsers(
            [FromQuery] string? search = null,
            [FromQuery] string? status = "all")
        {
            var (actor, errorResult) = await GetValidatedActorAsync();
            if (errorResult != null) return errorResult;

            var now = DateTime.UtcNow;
            var users = await _context.Users
                .AsNoTracking()
                .OrderBy(u => u.Username)
                .ToListAsync();

            IEnumerable<ModerationUserDto> mapped = users.Select(u => ToModerationUserDto(u, now));

            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                mapped = mapped.Where(u =>
                    u.Username.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(u.Email) && u.Email.Contains(term, StringComparison.OrdinalIgnoreCase)));
            }

            string normalizedStatus = (status ?? "all").Trim().ToLowerInvariant();
            mapped = normalizedStatus switch
            {
                "banned" => mapped.Where(u => u.IsBanned),
                "muted" => mapped.Where(u => u.IsMuted),
                "active" => mapped.Where(u => !u.IsBanned && !u.IsMuted),
                _ => mapped
            };

            return Ok(mapped.ToList());
        }

        // POST: api/v1/moderation/users/5/ban
        [HttpPost("users/{id}/ban")]
        public async Task<IActionResult> BanUser(int id, [FromBody] BanUserDto dto)
        {
            var (actor, errorResult) = await GetValidatedActorAsync();
            if (errorResult != null) return errorResult;

            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest(new { Message = "Причина блокування є обов'язковою." });

            var now = DateTime.UtcNow;
            if (!ModerationHelper.TryCalculateExpiryUtc(dto.DurationDays, dto.DurationHours, now, out DateTime? untilUtc, out string? durationError))
                return BadRequest(new { Message = durationError });

            var target = await _context.Users.FindAsync(id);
            if (target == null)
                return NotFound(new { Message = "Користувача не знайдено." });

            var hierarchyError = ValidateTargetHierarchy(actor!, target, "заблокувати");
            if (hierarchyError != null) return hierarchyError;

            target.IsBanned = true;
            target.BannedUntil = untilUtc;
            target.BanReason = dto.Reason.Trim();

            // Миттєво відкликаємо RefreshToken, щоб заблокований користувач не зміг оновити сесію
            target.RefreshToken = null;
            target.RefreshTokenExpiryTime = null;

            await _context.SaveChangesAsync();

            string durationLabel = untilUtc.HasValue ? $"до {untilUtc.Value:dd.MM.yyyy HH:mm} UTC" : "назавжди";
            await _auditLog.LogActionAsync(actor!.Id, "USER_BANNED",
                $"{actor.Role} {actor.Username} заблокував користувача {target.Username} (ID:{target.Id}) {durationLabel}. Причина: {target.BanReason}");

            return Ok(new
            {
                Message = $"Користувача {target.Username} заблоковано ({durationLabel}).",
                User = ToModerationUserDto(target, now)
            });
        }

        // POST: api/v1/moderation/users/5/unban
        [HttpPost("users/{id}/unban")]
        public async Task<IActionResult> UnbanUser(int id)
        {
            var (actor, errorResult) = await GetValidatedActorAsync();
            if (errorResult != null) return errorResult;

            var target = await _context.Users.FindAsync(id);
            if (target == null)
                return NotFound(new { Message = "Користувача не знайдено." });

            var hierarchyError = ValidateTargetHierarchy(actor!, target, "розблокувати");
            if (hierarchyError != null) return hierarchyError;

            if (!target.IsBanned)
                return BadRequest(new { Message = "Цей користувач не заблокований." });

            target.ClearBan();
            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(actor!.Id, "USER_UNBANNED",
                $"{actor.Role} {actor.Username} розблокував користувача {target.Username} (ID:{target.Id}).");

            return Ok(new
            {
                Message = $"Користувача {target.Username} розблоковано.",
                User = ToModerationUserDto(target, DateTime.UtcNow)
            });
        }

        // POST: api/v1/moderation/users/5/mute
        [HttpPost("users/{id}/mute")]
        public async Task<IActionResult> MuteUser(int id, [FromBody] MuteUserDto dto)
        {
            var (actor, errorResult) = await GetValidatedActorAsync();
            if (errorResult != null) return errorResult;

            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest(new { Message = "Причина муту є обов'язковою." });

            var now = DateTime.UtcNow;
            if (!ModerationHelper.TryCalculateExpiryUtc(dto.DurationDays, dto.DurationHours, now, out DateTime? untilUtc, out string? durationError))
                return BadRequest(new { Message = durationError });

            var target = await _context.Users.FindAsync(id);
            if (target == null)
                return NotFound(new { Message = "Користувача не знайдено." });

            var hierarchyError = ValidateTargetHierarchy(actor!, target, "замутити");
            if (hierarchyError != null) return hierarchyError;

            target.IsMuted = true;
            target.MutedUntil = untilUtc;
            target.MuteReason = dto.Reason.Trim();

            await _context.SaveChangesAsync();

            string durationLabel = untilUtc.HasValue ? $"до {untilUtc.Value:dd.MM.yyyy HH:mm} UTC" : "назавжди";
            await _auditLog.LogActionAsync(actor!.Id, "USER_MUTED",
                $"{actor.Role} {actor.Username} видав мут користувачу {target.Username} (ID:{target.Id}) {durationLabel}. Причина: {target.MuteReason}");

            return Ok(new
            {
                Message = $"Користувачу {target.Username} видано мут ({durationLabel}).",
                User = ToModerationUserDto(target, now)
            });
        }

        // POST: api/v1/moderation/users/5/unmute
        [HttpPost("users/{id}/unmute")]
        public async Task<IActionResult> UnmuteUser(int id)
        {
            var (actor, errorResult) = await GetValidatedActorAsync();
            if (errorResult != null) return errorResult;

            var target = await _context.Users.FindAsync(id);
            if (target == null)
                return NotFound(new { Message = "Користувача не знайдено." });

            var hierarchyError = ValidateTargetHierarchy(actor!, target, "розмутити");
            if (hierarchyError != null) return hierarchyError;

            if (!target.IsMuted)
                return BadRequest(new { Message = "Цей користувач не має активного муту." });

            target.ClearMute();
            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(actor!.Id, "USER_UNMUTED",
                $"{actor.Role} {actor.Username} зняв мут із користувача {target.Username} (ID:{target.Id}).");

            return Ok(new
            {
                Message = $"Мут користувача {target.Username} знято.",
                User = ToModerationUserDto(target, DateTime.UtcNow)
            });
        }

        // GET: api/v1/moderation/reports?status=Pending
        [HttpGet("reports")]
        public async Task<ActionResult<IEnumerable<ReviewReportResponseDto>>> GetReports([FromQuery] string? status = "Pending")
        {
            var (actor, errorResult) = await GetValidatedActorAsync();
            if (errorResult != null) return errorResult;

            var query = _context.ReviewReports
                .AsNoTracking()
                .Include(rr => rr.Review)
                    .ThenInclude(r => r!.Game)
                .Include(rr => rr.ReporterUser)
                .Include(rr => rr.ReportedUser)
                .Include(rr => rr.ResolvedByUser)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) && !status.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                if (!Enum.TryParse<ReportStatus>(status, ignoreCase: true, out var parsedStatus))
                    return BadRequest(new { Message = "Невідомий статус скарги. Доступні: Pending, Approved, Dismissed, All." });

                query = query.Where(rr => rr.Status == parsedStatus);
            }

            var reports = await query
                .OrderByDescending(rr => rr.CreatedAt)
                .ToListAsync();

            var reviewIds = reports
                .Where(r => r.ReviewId.HasValue)
                .Select(r => r.ReviewId!.Value)
                .Distinct()
                .ToList();

            var reportCountsByReview = reviewIds.Count > 0
                ? await _context.ReviewReports
                    .Where(rr => rr.ReviewId.HasValue && reviewIds.Contains(rr.ReviewId.Value))
                    .GroupBy(rr => rr.ReviewId!.Value)
                    .ToDictionaryAsync(g => g.Key, g => g.Count())
                : new Dictionary<int, int>();

            var result = reports.Select(rr => new ReviewReportResponseDto
            {
                Id = rr.Id,
                ReviewId = rr.ReviewId,
                ProductId = rr.Review?.ProductId,
                GameTitle = rr.Review?.Game?.Title,
                ReviewRating = rr.Review?.Rating,
                ReviewText = rr.Review?.Text ?? rr.ReviewTextSnapshot ?? string.Empty,
                ReportedUserId = rr.ReportedUserId ?? rr.Review?.UserId,
                ReportedUsername = rr.ReportedUser?.Username ?? "Невідомий",
                ReporterUserId = rr.ReporterUserId,
                ReporterUsername = rr.ReporterUser?.Username ?? "Невідомий",
                Reason = rr.Reason,
                CreatedAt = rr.CreatedAt,
                Status = rr.Status,
                ResolvedByUsername = rr.ResolvedByUser?.Username,
                ResolvedAt = rr.ResolvedAt,
                TotalReportsForReview = rr.ReviewId.HasValue && reportCountsByReview.TryGetValue(rr.ReviewId.Value, out int count) ? count : 1
            }).ToList();

            return Ok(result);
        }

        // POST: api/v1/moderation/reports/5/resolve
        [HttpPost("reports/{id}/resolve")]
        public async Task<IActionResult> ResolveReport(int id, [FromBody] ResolveReportDto? dto = null)
        {
            var (actor, errorResult) = await GetValidatedActorAsync();
            if (errorResult != null) return errorResult;

            dto ??= new ResolveReportDto();
            var now = DateTime.UtcNow;

            var report = await _context.ReviewReports
                .Include(rr => rr.Review)
                .Include(rr => rr.ReportedUser)
                .FirstOrDefaultAsync(rr => rr.Id == id);

            if (report == null)
                return NotFound(new { Message = "Скаргу не знайдено." });

            if (report.Status != ReportStatus.Pending)
                return BadRequest(new { Message = "Цю скаргу вже було розглянуто раніше." });

            User? author = report.ReportedUser;
            if (author == null && report.Review != null)
            {
                author = await _context.Users.FindAsync(report.Review.UserId);
            }

            // Перевіряємо ієрархію до внесення будь-яких змін (атомарність)
            if (author != null && (dto.MuteAuthor || dto.DeleteReview))
            {
                var hierarchyError = ValidateTargetHierarchy(actor!, author, "застосувати модерацію до");
                if (hierarchyError != null) return hierarchyError;
            }

            DateTime? muteUntilUtc = null;
            if (dto.MuteAuthor)
            {
                if (author == null)
                    return BadRequest(new { Message = "Неможливо замутити автора: користувача не знайдено." });

                if (!ModerationHelper.TryCalculateExpiryUtc(dto.MuteDurationDays, dto.MuteDurationHours, now, out muteUntilUtc, out string? durationError))
                    return BadRequest(new { Message = durationError });
            }

            int? affectedProductId = null;

            if (dto.DeleteReview && report.Review != null)
            {
                int reviewId = report.Review.Id;
                affectedProductId = report.Review.ProductId;
                string? reviewText = report.Review.Text;

                // Зберігаємо знімок тексту та закриваємо всі інші відкриті скарги на цей же відгук
                var relatedReports = await _context.ReviewReports
                    .Where(rr => rr.ReviewId == reviewId && rr.Status == ReportStatus.Pending)
                    .ToListAsync();

                foreach (var related in relatedReports)
                {
                    related.ReviewTextSnapshot ??= reviewText;
                    related.Status = ReportStatus.Approved;
                    related.ResolvedByUserId = actor!.Id;
                    related.ResolvedAt = now;
                    related.ReviewId = null;
                }

                _context.Reviews.Remove(report.Review);
            }
            else
            {
                report.ReviewTextSnapshot ??= report.Review?.Text;
                report.Status = ReportStatus.Approved;
                report.ResolvedByUserId = actor!.Id;
                report.ResolvedAt = now;
            }

            if (dto.MuteAuthor && author != null)
            {
                author.IsMuted = true;
                author.MutedUntil = muteUntilUtc;
                author.MuteReason = string.IsNullOrWhiteSpace(dto.MuteReason)
                    ? $"Порушення правил у відгуку: {report.Reason}"
                    : dto.MuteReason.Trim();
            }

            await _context.SaveChangesAsync();

            // Перераховуємо рейтинг гри після видалення відгуку
            if (affectedProductId.HasValue)
            {
                var product = await _context.Products
                    .Include(p => p.Reviews)
                    .FirstOrDefaultAsync(p => p.Id == affectedProductId.Value);

                if (product != null)
                {
                    product.TotalReviews = product.Reviews.Count;
                    product.AverageRating = product.Reviews.Any()
                        ? Math.Round(product.Reviews.Average(r => (double)r.Rating), 1)
                        : 0.0;
                    await _context.SaveChangesAsync();
                }
            }

            await _auditLog.LogActionAsync(actor!.Id, "REPORT_RESOLVED",
                $"{actor.Role} {actor.Username} задовольнив скаргу #{report.Id} (DeleteReview={dto.DeleteReview}, MuteAuthor={dto.MuteAuthor}).");

            return Ok(new { Message = "Скаргу успішно розглянуто." });
        }

        // POST: api/v1/moderation/reports/5/dismiss
        [HttpPost("reports/{id}/dismiss")]
        public async Task<IActionResult> DismissReport(int id)
        {
            var (actor, errorResult) = await GetValidatedActorAsync();
            if (errorResult != null) return errorResult;

            var report = await _context.ReviewReports.FindAsync(id);
            if (report == null)
                return NotFound(new { Message = "Скаргу не знайдено." });

            if (report.Status != ReportStatus.Pending)
                return BadRequest(new { Message = "Цю скаргу вже було розглянуто раніше." });

            report.Status = ReportStatus.Dismissed;
            report.ResolvedByUserId = actor!.Id;
            report.ResolvedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(actor!.Id, "REPORT_DISMISSED",
                $"{actor.Role} {actor.Username} відхилив скаргу #{report.Id}.");

            return Ok(new { Message = "Скаргу відхилено." });
        }

        private async Task<(User? Actor, ActionResult? Error)> GetValidatedActorAsync()
        {
            var userIdString = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdString, out int actorId))
                return (null, Unauthorized(new { Message = "Помилка авторизації." }));

            var actor = await _context.Users.FindAsync(actorId);
            if (actor == null)
                return (null, Unauthorized(new { Message = "Користувача не знайдено." }));

            if (actor.IsBanActive())
                return (null, StatusCode(StatusCodes.Status403Forbidden, ModerationHelper.CreateBanError(actor)));

            if (actor.Role < UserRole.Moderator)
                return (null, StatusCode(StatusCodes.Status403Forbidden, new { Message = "Недостатньо прав модератора." }));

            return (actor, null);
        }

        private ActionResult? ValidateTargetHierarchy(User actor, User target, string actionVerb)
        {
            if (actor.Id == target.Id)
                return BadRequest(new { Message = $"Ви не можете {actionVerb} власний акаунт." });

            if (!ModerationHelper.CanModerate(actor.Role, target.Role))
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = $"Недостатньо прав, щоб {actionVerb} користувача з роллю {target.Role}." });

            return null;
        }

        private static ModerationUserDto ToModerationUserDto(User user, DateTime utcNow)
        {
            bool activeBan = user.IsBanActive(utcNow);
            bool activeMute = user.IsMuteActive(utcNow);

            return new ModerationUserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                Role = user.Role,
                AvatarUrl = user.AvatarUrl,
                AvatarBorderColorHex = user.AvatarBorderColorHex,
                LastLoginDate = user.LastLoginDate,
                IsBanned = activeBan,
                BannedUntil = activeBan ? user.BannedUntil : null,
                BanReason = activeBan ? user.BanReason : null,
                IsMuted = activeMute,
                MutedUntil = activeMute ? user.MutedUntil : null,
                MuteReason = activeMute ? user.MuteReason : null
            };
        }
    }
}
