using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.DTOs;
using NovaGames.API.Services;
using NovaGames.Core.Entities;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace NovaGames.API.Controllers
{
    [Route("api/v1/developer")]
    [ApiController]
    [Authorize]
    public class DeveloperController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IAuditLogService _auditLog;
        private readonly IWebHostEnvironment _env;

        public DeveloperController(AppDbContext context, IAuditLogService auditLog, IWebHostEnvironment env)
        {
            _context = context;
            _auditLog = auditLog;
            _env = env;
        }

        // ================= ЗАЯВКИ НА СТАТУС РОЗРОБНИКА (БУДЬ-ЯКИЙ АВТОРИЗОВАНИЙ ЮЗЕР) =================

        [HttpGet("application/my")]
        public async Task<ActionResult<MyDeveloperStatusResponseDto>> GetMyDeveloperStatus()
        {
            int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Unauthorized();

            var latestApp = await _context.DeveloperApplications
                .AsNoTracking()
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();

            return Ok(new MyDeveloperStatusResponseDto
            {
                IsDeveloper = user.IsDeveloper,
                StudioName = user.DeveloperStudioName,
                LatestApplication = latestApp == null ? null : MapApplication(latestApp, user)
            });
        }

        [HttpPost("application")]
        public async Task<ActionResult<DeveloperApplicationResponseDto>> SubmitDeveloperApplication([FromBody] SubmitDeveloperApplicationDto dto)
        {
            int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Unauthorized();

            if (user.IsDeveloper)
                return BadRequest("Ви вже маєте статус розробника.");

            bool hasPending = await _context.DeveloperApplications
                .AnyAsync(a => a.UserId == userId && a.Status == DeveloperApplicationStatus.Pending);
            if (hasPending)
                return BadRequest("У вас вже є активна заявка на розгляді.");

            if (string.IsNullOrWhiteSpace(dto.StudioName) || dto.StudioName.Trim().Length < 2)
                return BadRequest("Вкажіть назву студії або псевдонім розробника (мін. 2 символи).");

            if (string.IsNullOrWhiteSpace(dto.ContactInfo))
                return BadRequest("Вкажіть контакт для зв'язку (Email або Telegram).");

            if (string.IsNullOrWhiteSpace(dto.Pitch) || dto.Pitch.Trim().Length < 15)
                return BadRequest("Опишіть детальніше свій досвід та які ігри плануєте публікувати (мін. 15 символів).");

            var application = new DeveloperApplication
            {
                UserId = userId,
                StudioName = dto.StudioName.Trim(),
                ContactInfo = dto.ContactInfo.Trim(),
                Pitch = dto.Pitch.Trim(),
                PortfolioUrl = string.IsNullOrWhiteSpace(dto.PortfolioUrl) ? null : dto.PortfolioUrl.Trim(),
                SampleGameInfo = string.IsNullOrWhiteSpace(dto.SampleGameInfo) ? null : dto.SampleGameInfo.Trim(),
                Status = DeveloperApplicationStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.DeveloperApplications.Add(application);
            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "DEVELOPER_APP_SUBMITTED",
                $"Користувач {user.Username} подав заявку на статус розробника (студія: '{application.StudioName}').");

            return Ok(MapApplication(application, user));
        }

        // ================= ПОРТАЛ РОЗРОБНИКА (ТІЛЬКИ IsDeveloper == true) =================

        [HttpGet("my-games")]
        [Authorize(Policy = "DeveloperAccess")]
        public async Task<ActionResult<List<Game>>> GetMyGames()
        {
            int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var games = await _context.Products
                .AsNoTracking()
                .Where(g => g.DeveloperId == userId)
                .OrderByDescending(g => g.Id)
                .ToListAsync();

            return games;
        }

        [HttpPost("games")]
        [Authorize(Policy = "DeveloperAccess")]
        public async Task<ActionResult<Game>> CreateDraftGame([FromBody] Game game)
        {
            int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Unauthorized();

            // Підписки можуть створювати лише розробники, які також є Admin/SuperAdmin
            if (game is SubscriptionGame && user.Role != UserRole.Admin && user.Role != UserRole.SuperAdmin)
                return StatusCode(StatusCodes.Status403Forbidden, "Тарифи підписок можуть створювати лише адміністратори платформи.");

            if (string.IsNullOrWhiteSpace(game.Title))
                return BadRequest("Назва продукту обов'язкова.");

            if (game.Price < 0)
                return BadRequest("Ціна не може бути від'ємною.");

            game.Id = 0;
            game.DeveloperId = userId;
            game.DeveloperName = string.IsNullOrWhiteSpace(game.DeveloperName)
                ? (!string.IsNullOrWhiteSpace(user.DeveloperStudioName) ? user.DeveloperStudioName : user.Username)
                : game.DeveloperName.Trim();
            game.Discount = 0; // Знижками керує адміністратор у каталозі
            game.Status = GameStatus.Draft;
            game.IsPublished = false;
            game.ModeratorFeedback = null;
            game.SubmittedAt = null;
            game.ReviewedAt = null;

            _context.Products.Add(game);
            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "DEV_GAME_DRAFT_CREATE",
                $"Розробник {user.Username} створив чернетку '{game.Title}' (ID:{game.Id}).");

            // Повертаємо напряму як ActionResult<Game>, щоб System.Text.Json завжди додавав $type
            return game;
        }

        [HttpPut("games/{id}")]
        [Authorize(Policy = "DeveloperAccess")]
        public async Task<ActionResult<Game>> UpdateDeveloperGame(int id, [FromBody] Game updatedGame)
        {
            int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            var existing = await _context.Products.FindAsync(id);
            if (existing == null) return NotFound("Гру не знайдено.");

            if (existing.DeveloperId != userId)
                return StatusCode(StatusCodes.Status403Forbidden, "Ви можете редагувати лише власні ігри.");

            if (!existing.CanDeveloperEdit())
                return BadRequest("Редагування дозволено лише для чернеток або ігор зі статусом «Потребує правок».");

            if (string.IsNullOrWhiteSpace(updatedGame.Title))
                return BadRequest("Назва продукту обов'язкова.");

            if (updatedGame.Price < 0)
                return BadRequest("Ціна не може бути від'ємною.");

            CleanupOrphanedGameImages(existing.Media, updatedGame.Media);

            // Зберігаємо службові поля та знижку недоторканними
            var preservedStatus = existing.Status;
            var preservedDiscount = existing.Discount;
            var preservedFeedback = existing.ModeratorFeedback;
            var preservedSubmittedAt = existing.SubmittedAt;
            var preservedReviewedAt = existing.ReviewedAt;

            if (existing.GetType() == updatedGame.GetType())
            {
                updatedGame.Id = existing.Id;
                _context.Entry(existing).CurrentValues.SetValues(updatedGame);
                existing.Genres = updatedGame.Genres;
                existing.Media = updatedGame.Media;

                if (existing is DigitalGame existingDigital && updatedGame is DigitalGame updatedDigital)
                {
                    existingDigital.Requirements = updatedDigital.Requirements;
                }

                existing.DeveloperId = userId;
                existing.DeveloperName = string.IsNullOrWhiteSpace(updatedGame.DeveloperName)
                    ? (!string.IsNullOrWhiteSpace(user?.DeveloperStudioName) ? user!.DeveloperStudioName! : (user?.Username ?? existing.DeveloperName))
                    : updatedGame.DeveloperName.Trim();
                existing.Discount = preservedDiscount;
                existing.Status = preservedStatus;
                existing.IsPublished = false;
                existing.ModeratorFeedback = preservedFeedback;
                existing.SubmittedAt = preservedSubmittedAt;
                existing.ReviewedAt = preservedReviewedAt;
            }
            else
            {
                return BadRequest("Зміна типу продукту після створення не підтримується. Створіть нову чернетку.");
            }

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "DEV_GAME_UPDATE",
                $"Розробник оновив гру '{existing.Title}' (ID:{id}, статус: {existing.Status}).");

            return existing;
        }

        [HttpPost("games/{id}/submit")]
        [Authorize(Policy = "DeveloperAccess")]
        public async Task<IActionResult> SubmitGameForReview(int id)
        {
            int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            if (game.DeveloperId != userId)
                return StatusCode(StatusCodes.Status403Forbidden, "Ви можете подавати на модерацію лише власні ігри.");

            if (!game.CanDeveloperSubmit())
                return BadRequest("Подати на модерацію можна лише чернетку або гру після правок.");

            if (string.IsNullOrWhiteSpace(game.Title) || string.IsNullOrWhiteSpace(game.Description))
                return BadRequest("Заповніть назву та опис гри перед відправкою на перевірку.");

            if (game.Genres == null || !game.Genres.Any())
                return BadRequest("Вкажіть хоча б один жанр перед відправкою на перевірку.");

            game.Status = GameStatus.PendingReview;
            game.IsPublished = false;
            game.SubmittedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "GAME_SUBMITTED",
                $"Гру '{game.Title}' (ID:{id}) відправлено на модерацію адміністратору.");

            return Ok(new { Message = "Гру відправлено на модерацію адміністратору.", Status = game.Status });
        }

        [HttpDelete("games/{id}")]
        [Authorize(Policy = "DeveloperAccess")]
        public async Task<IActionResult> DeleteOwnDraftGame(int id)
        {
            int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            if (game.DeveloperId != userId)
                return StatusCode(StatusCodes.Status403Forbidden, "Ви можете видаляти лише власні ігри.");

            if (!game.CanDeveloperDelete())
                return BadRequest("Видалити самостійно можна лише чернетку, відхилену або видалену адміном гру.");

            bool hasOwners = await _context.UserLibraries.AnyAsync(l => l.ProductId == id);
            if (hasOwners)
                return BadRequest("Неможливо повністю видалити гру, яка вже є в бібліотеках користувачів.");

            string title = game.Title;
            DeletePhysicalImages(game.Media);

            _context.Products.Remove(game);
            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(userId, "DEV_GAME_DELETE",
                $"Розробник видалив власну гру '{title}' (ID:{id}).");

            return NoContent();
        }

        // ================= АДМІН: РОЗГЛЯД ЗАЯВОК НА РОЗРОБНИКА =================

        [HttpGet("admin/applications")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult<List<DeveloperApplicationResponseDto>>> GetDeveloperApplications([FromQuery] string? status = "Pending")
        {
            var query = _context.DeveloperApplications
                .AsNoTracking()
                .Include(a => a.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) &&
                !status.Equals("All", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse<DeveloperApplicationStatus>(status, true, out var parsedStatus))
            {
                query = query.Where(a => a.Status == parsedStatus);
            }

            var list = await query
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync();

            return Ok(list.Select(a => MapApplication(a, a.User)).ToList());
        }

        [HttpPost("admin/applications/{id}/approve")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> ApproveDeveloperApplication(int id)
        {
            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var application = await _context.DeveloperApplications
                .Include(a => a.User)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (application == null) return NotFound("Заявку не знайдено.");
            if (application.Status != DeveloperApplicationStatus.Pending)
                return BadRequest("Цю заявку вже розглянуто.");

            application.Status = DeveloperApplicationStatus.Approved;
            application.ReviewedByAdminId = adminId;
            application.ReviewedAt = DateTime.UtcNow;
            application.AdminComment = null;

            if (application.User != null)
            {
                application.User.IsDeveloper = true;
                application.User.DeveloperStudioName = application.StudioName;
            }

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(adminId, "DEVELOPER_APP_APPROVED",
                $"Схвалено заявку на статус розробника #{id} для користувача '{application.User?.Username}' (студія: '{application.StudioName}').");

            return Ok(new { Message = $"Користувачу {application.User?.Username} надано статус розробника." });
        }

        [HttpPost("admin/applications/{id}/reject")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> RejectDeveloperApplication(int id, [FromBody] AdminReasonDto dto)
        {
            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var application = await _context.DeveloperApplications
                .Include(a => a.User)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (application == null) return NotFound("Заявку не знайдено.");
            if (application.Status != DeveloperApplicationStatus.Pending)
                return BadRequest("Цю заявку вже розглянуто.");

            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest("Вкажіть причину відхилення заявки.");

            application.Status = DeveloperApplicationStatus.Rejected;
            application.AdminComment = dto.Reason.Trim();
            application.ReviewedByAdminId = adminId;
            application.ReviewedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(adminId, "DEVELOPER_APP_REJECTED",
                $"Відхилено заявку на статус розробника #{id} ({application.User?.Username}). Причина: {application.AdminComment}");

            return Ok(new { Message = "Заявку відхилено." });
        }

        // ================= АДМІН: МОДЕРАЦІЯ ЗАЯВОК ІГОР =================

        [HttpGet("admin/submissions")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult<List<AdminGameSubmissionDto>>> GetGameSubmissions([FromQuery] string? status = "PendingReview")
        {
            var query = _context.Products.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) &&
                !status.Equals("All", StringComparison.OrdinalIgnoreCase) &&
                Enum.TryParse<GameStatus>(status, true, out var parsedStatus))
            {
                query = query.Where(g => g.Status == parsedStatus);
            }
            else
            {
                // У загальній черзі не показуємо приватні чернетки розробників
                query = query.Where(g => g.Status != GameStatus.Draft);
            }

            var games = await query
                .OrderByDescending(g => g.SubmittedAt ?? DateTime.MinValue)
                .ThenByDescending(g => g.Id)
                .ToListAsync();

            var devIds = games.Where(g => g.DeveloperId.HasValue).Select(g => g.DeveloperId!.Value).Distinct().ToList();
            var devs = await _context.Users
                .AsNoTracking()
                .Where(u => devIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id);

            string baseUrl = $"{Request.Scheme}://{Request.Host}";

            var result = games.Select(g =>
            {
                devs.TryGetValue(g.DeveloperId ?? -1, out var dev);
                string productType = g switch
                {
                    PhysicalGame => "Physical",
                    SubscriptionGame => "Subscription",
                    _ => "Digital"
                };

                bool hasZip = g is DigitalGame dg && !string.IsNullOrWhiteSpace(dg.GameZipUrl);
                double sizeGb = g is DigitalGame dg2 ? dg2.DownloadSize : 0;

                string ResolveUrl(string? raw)
                {
                    if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
                    return raw.StartsWith("/") ? baseUrl + raw : raw;
                }

                return new AdminGameSubmissionDto
                {
                    Id = g.Id,
                    Title = g.Title,
                    Description = g.Description,
                    Price = g.Price,
                    Discount = g.Discount,
                    FinalPrice = g.FinalPrice,
                    ProductType = productType,
                    Genres = g.Genres ?? new List<string>(),
                    CoverUrl = ResolveUrl(g.Media?.CoverUrl),
                    IconUrl = ResolveUrl(g.Media?.IconUrl),
                    Screenshots = (g.Media?.Screenshots ?? new List<string>()).Select(ResolveUrl).ToList(),
                    HasZipBuild = hasZip,
                    DownloadSizeGb = sizeGb,
                    IsPublished = g.IsPublished,
                    Status = g.Status,
                    ModeratorFeedback = g.ModeratorFeedback,
                    DeveloperId = g.DeveloperId,
                    DeveloperName = !string.IsNullOrWhiteSpace(g.DeveloperName)
                        ? g.DeveloperName
                        : (!string.IsNullOrWhiteSpace(dev?.DeveloperStudioName) ? dev!.DeveloperStudioName! : (dev?.Username ?? "Платформа")),
                    DeveloperUsername = dev?.Username ?? "Платформа",
                    DeveloperStudioName = dev?.DeveloperStudioName ?? string.Empty,
                    ShippingWeightKg = g is PhysicalGame pg ? pg.ShippingWeight : 0,
                    StockQuantity = g is PhysicalGame pg2 ? pg2.StockQuantity : null,
                    DurationMonths = g is SubscriptionGame sg ? sg.DurationMonths : 0,
                    IncludesAllDigitalGames = g is SubscriptionGame sg2 && sg2.IncludesAllDigitalGames,
                    Requirements = g is DigitalGame dg3 ? dg3.Requirements : null,
                    SubmittedAt = g.SubmittedAt,
                    ReviewedAt = g.ReviewedAt
                };
            }).ToList();

            return Ok(result);
        }

        [HttpPost("admin/submissions/{id}/approve")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> ApproveGameSubmission(int id)
        {
            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            game.Status = GameStatus.Published;
            game.IsPublished = true;
            game.ModeratorFeedback = null;
            game.ReviewedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(adminId, "GAME_APPROVED",
                $"Схвалено та опубліковано гру '{game.Title}' (ID:{id}).");

            return Ok(new { Message = $"Гру «{game.Title}» схвалено й опубліковано в магазині." });
        }

        [HttpPost("admin/submissions/{id}/request-revision")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> RequestGameRevision(int id, [FromBody] AdminReasonDto dto)
        {
            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest("Вкажіть коментар — що саме потрібно виправити розробнику.");

            game.Status = GameStatus.NeedsRevision;
            game.IsPublished = false;
            game.ModeratorFeedback = dto.Reason.Trim();
            game.ReviewedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(adminId, "GAME_REVISION_REQUESTED",
                $"Повернуто на доопрацювання гру '{game.Title}' (ID:{id}). Зауваження: {game.ModeratorFeedback}");

            return Ok(new { Message = $"Гру «{game.Title}» повернуто розробнику на доопрацювання." });
        }

        [HttpPost("admin/submissions/{id}/reject")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> RejectGameSubmission(int id, [FromBody] AdminReasonDto dto)
        {
            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest("Вкажіть причину відхилення гри.");

            game.Status = GameStatus.Rejected;
            game.IsPublished = false;
            game.ModeratorFeedback = dto.Reason.Trim();
            game.ReviewedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await _auditLog.LogActionAsync(adminId, "GAME_REJECTED",
                $"Відхилено заявку на публікацію гри '{game.Title}' (ID:{id}). Причина: {game.ModeratorFeedback}");

            return Ok(new { Message = $"Заявку на гру «{game.Title}» відхилено." });
        }

        // ================= ДОПОМІЖНІ МЕТОДИ =================

        private static DeveloperApplicationResponseDto MapApplication(DeveloperApplication app, User? user)
        {
            return new DeveloperApplicationResponseDto
            {
                Id = app.Id,
                UserId = app.UserId,
                Username = user?.Username ?? $"ID #{app.UserId}",
                UserEmail = user?.Email ?? string.Empty,
                UserRole = user?.Role.ToString() ?? string.Empty,
                StudioName = app.StudioName,
                ContactInfo = app.ContactInfo,
                Pitch = app.Pitch,
                PortfolioUrl = app.PortfolioUrl,
                SampleGameInfo = app.SampleGameInfo,
                Status = app.Status,
                AdminComment = app.AdminComment,
                CreatedAt = app.CreatedAt,
                ReviewedAt = app.ReviewedAt
            };
        }

        private void CleanupOrphanedGameImages(GameMedia oldMedia, GameMedia newMedia)
        {
            if (oldMedia == null || newMedia == null) return;
            string wwwRootPath = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var filesToDelete = new List<string>();

            if (!string.IsNullOrEmpty(oldMedia.CoverUrl) && oldMedia.CoverUrl != "/Assets/default_game.png" && oldMedia.CoverUrl != newMedia.CoverUrl)
                filesToDelete.Add(oldMedia.CoverUrl);

            if (!string.IsNullOrEmpty(oldMedia.IconUrl) && oldMedia.IconUrl != "/Assets/default_icon.png" && oldMedia.IconUrl != newMedia.IconUrl)
                filesToDelete.Add(oldMedia.IconUrl);

            var orphanedScreenshots = (oldMedia.Screenshots ?? new List<string>()).Except(newMedia.Screenshots ?? new List<string>());
            filesToDelete.AddRange(orphanedScreenshots);

            foreach (var url in filesToDelete)
            {
                try
                {
                    var fullPath = Path.Combine(wwwRootPath, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                    if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
                }
                catch { }
            }
        }

        private void DeletePhysicalImages(GameMedia? media)
        {
            if (media == null) return;
            string wwwRootPath = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var urls = new List<string>();

            if (!string.IsNullOrEmpty(media.CoverUrl) && media.CoverUrl != "/Assets/default_game.png")
                urls.Add(media.CoverUrl);
            if (!string.IsNullOrEmpty(media.IconUrl) && media.IconUrl != "/Assets/default_icon.png")
                urls.Add(media.IconUrl);
            if (media.Screenshots != null)
                urls.AddRange(media.Screenshots);

            foreach (var url in urls)
            {
                try
                {
                    var fullPath = Path.Combine(wwwRootPath, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                    if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
                }
                catch { }
            }
        }
    }
}
