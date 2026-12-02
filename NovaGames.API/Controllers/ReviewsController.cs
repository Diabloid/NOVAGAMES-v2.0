using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.DTOs;
using NovaGames.API.Helpers;
using NovaGames.API.Services;
using NovaGames.Core.Entities;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace NovaGames.API.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class ReviewsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLog;

        public ReviewsController(AppDbContext context, IAuditLogService auditLog)
        {
            _context = context;
            _auditLog = auditLog;
        }

        // 1. ОТРИМАТИ ВСІ ВІДГУКИ ДЛЯ КОНКРЕТНОЇ ГРИ
        [HttpGet("product/{productId}")]
        public async Task<IActionResult> GetReviews(int productId)
        {
            var reviews = await _context.Reviews
                .Include(r => r.User)
                .Where(r => r.ProductId == productId)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReviewResponseDto
                {
                    Id = r.Id,
                    Username = r.User != null ? r.User.Username : "Unknown",
                    AvatarUrl = r.User != null ? r.User.AvatarUrl : null,
                    AvatarBorderColorHex = r.User != null ? r.User.AvatarBorderColorHex : "#00ADEF",
                    Rating = r.Rating,
                    Text = r.Text,
                    CreatedAt = r.CreatedAt,
                    IsEdited = r.IsEdited
                })
                .ToListAsync();

            return Ok(reviews);
        }

        // 2. ДОДАТИ ВІДГУК
        [Authorize]
        [HttpPost]
        public async Task<IActionResult> AddReview([FromBody] CreateReviewDto dto)
        {
            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdString, out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
                return Unauthorized(new { Message = "Користувача не знайдено." });

            var restrictionResult = await CheckUserRestrictionsAsync(user, checkMute: true);
            if (restrictionResult != null)
                return restrictionResult;

            if (dto.Rating < 1 || dto.Rating > 5)
                return BadRequest(new { Message = "Оцінка має бути від 1 до 5." });

            // Чи володіє юзер цією грою?
            var ownsGame = await _context.UserLibraries
                .AnyAsync(ul => ul.UserId == userId && ul.ProductId == dto.ProductId);

            if (!ownsGame)
                return BadRequest(new { Message = "Ви повинні придбати цю гру, щоб залишити відгук." });

            // Чи не залишав він відгук раніше?
            var existingReview = await _context.Reviews
                .FirstOrDefaultAsync(r => r.UserId == userId && r.ProductId == dto.ProductId);

            if (existingReview != null)
                return BadRequest(new { Message = "Ви вже залишили відгук на цю гру." });

            var review = new Review
            {
                UserId = userId,
                ProductId = dto.ProductId,
                Rating = dto.Rating,
                Text = dto.Text,
                CreatedAt = DateTime.UtcNow
            };

            _context.Reviews.Add(review);

            await _context.SaveChangesAsync();

            var product = await _context.Products
                .Include(p => p.Reviews)
                .FirstOrDefaultAsync(p => p.Id == dto.ProductId);

            if (product != null && product.Reviews.Any())
            {
                product.TotalReviews = product.Reviews.Count;
                product.AverageRating = Math.Round(product.Reviews.Average(r => (double)r.Rating), 1);

                await _context.SaveChangesAsync();
            }

            return Ok(new { Message = "Відгук успішно додано!" });
        }

        // 3. РЕДАГУВАТИ ВІДГУК
        [Authorize]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateReview(int id, [FromBody] UpdateReviewDto dto)
        {
            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdString, out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
                return Unauthorized(new { Message = "Користувача не знайдено." });

            var restrictionResult = await CheckUserRestrictionsAsync(user, checkMute: true);
            if (restrictionResult != null)
                return restrictionResult;

            if (dto.Rating < 1 || dto.Rating > 5)
                return BadRequest(new { Message = "Оцінка має бути від 1 до 5." });

            // Шукаємо відгук, який належить саме цьому юзеру
            var review = await _context.Reviews
                .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

            if (review == null)
                return NotFound(new { Message = "Відгук не знайдено або у вас немає прав на його редагування." });

            review.Rating = dto.Rating;
            review.Text = dto.Text;
            review.IsEdited = true;

            await _context.SaveChangesAsync();

            // ОНОВЛЮЄМО СЕРЕДНЮ ОЦІНКУ ГРИ
            var product = await _context.Products
                .Include(p => p.Reviews)
                .FirstOrDefaultAsync(p => p.Id == review.ProductId);

            if (product != null && product.Reviews.Any())
            {
                product.AverageRating = Math.Round(product.Reviews.Average(r => (double)r.Rating), 1);
                await _context.SaveChangesAsync();
            }

            return Ok(new { Message = "Відгук успішно оновлено!" });
        }

        // 4. ВИДАЛИТИ ВІДГУК
        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteReview(int id)
        {
            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdString, out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var review = await _context.Reviews.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);
            if (review == null)
                return NotFound(new { Message = "Відгук не знайдено або у вас немає прав." });

            int productId = review.ProductId;

            _context.Reviews.Remove(review);
            await _context.SaveChangesAsync();

            var product = await _context.Products.Include(p => p.Reviews).FirstOrDefaultAsync(p => p.Id == productId);
            if (product != null)
            {
                product.TotalReviews = product.Reviews.Count;
                product.AverageRating = product.Reviews.Any() ? Math.Round(product.Reviews.Average(r => (double)r.Rating), 1) : 0.0;
                await _context.SaveChangesAsync();
            }

            return Ok(new { Message = "Відгук успішно видалено!" });
        }

        // 5. ПОСКАРЖИТИСЯ НА ВІДГУК
        [Authorize]
        [HttpPost("{reviewId}/report")]
        public async Task<IActionResult> ReportReview(int reviewId, [FromBody] CreateReviewReportDto dto)
        {
            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(userIdString, out int userId))
                return Unauthorized(new { Message = "Помилка авторизації." });

            var reporter = await _context.Users.FindAsync(userId);
            if (reporter == null)
                return Unauthorized(new { Message = "Користувача не знайдено." });

            var restrictionResult = await CheckUserRestrictionsAsync(reporter, checkMute: false);
            if (restrictionResult != null)
                return restrictionResult;

            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest(new { Message = "Вкажіть причину скарги." });

            var review = await _context.Reviews
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.Id == reviewId);

            if (review == null)
                return NotFound(new { Message = "Відгук не знайдено." });

            if (review.UserId == userId)
                return BadRequest(new { Message = "Ви не можете поскаржитися на власний відгук." });

            bool alreadyReported = await _context.ReviewReports.AnyAsync(rr =>
                rr.ReviewId == reviewId &&
                rr.ReporterUserId == userId &&
                rr.Status == ReportStatus.Pending);

            if (alreadyReported)
                return BadRequest(new { Message = "Ви вже надіслали скаргу на цей відгук. Вона очікує розгляду модератором." });

            var report = new ReviewReport
            {
                ReviewId = review.Id,
                ReporterUserId = userId,
                ReportedUserId = review.UserId,
                ReviewTextSnapshot = review.Text,
                Reason = dto.Reason.Trim(),
                Status = ReportStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.ReviewReports.Add(report);
            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "REVIEW_REPORTED",
                $"Користувач {reporter.Username} подав скаргу #{report.Id} на відгук #{review.Id} (автор: {review.User?.Username ?? review.UserId.ToString()}). Причина: {report.Reason}");

            return Ok(new { Message = "Скаргу успішно надіслано модераторам.", ReportId = report.Id });
        }

        private async Task<IActionResult?> CheckUserRestrictionsAsync(User user, bool checkMute)
        {
            bool changed = false;

            if (user.IsBanned)
            {
                if (user.IsBanActive())
                {
                    return StatusCode(StatusCodes.Status403Forbidden, ModerationHelper.CreateBanError(user));
                }

                user.ClearBan();
                changed = true;
            }

            if (checkMute && user.IsMuted)
            {
                if (user.IsMuteActive())
                {
                    return StatusCode(StatusCodes.Status403Forbidden, ModerationHelper.CreateMuteError(user));
                }

                user.ClearMute();
                changed = true;
            }

            if (changed)
            {
                await _context.SaveChangesAsync();
            }

            return null;
        }
    }
}