using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.DTOs;
using NovaGames.API.Services;
using NovaGames.Core.Entities;
using System.Security.Claims;

namespace NovaGames.API.Controllers
{
    [Route("api/v1/[controller]")]
    [ApiController]
    public class GamesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditLogService _auditLog;

        public GamesController(AppDbContext context, IWebHostEnvironment env, IAuditLogService auditLog)
        {
            _context = context;
            _env = env;
            _auditLog = auditLog;
        }

        // GET (ЧИТАННЯ)
        // GET: api/v1/games (лише схвалені й опубліковані ігри на вітрині)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Game>>> GetGames()
        {
            var publishedGames = await _context.Products
                                               .Where(g => g.IsPublished == true && g.Status == GameStatus.Published)
                                               .ToListAsync();
            return Ok(publishedGames);
        }

        // GET: api/v1/games/admin/all (каталог для адмін-контролю, без приватних чернеток розробників)
        [HttpGet("admin/all")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult<IEnumerable<Game>>> GetAllGamesForAdmin()
        {
            var allGames = await _context.Products
                .Where(g => g.Status != GameStatus.Draft)
                .OrderByDescending(g => g.Id)
                .ToListAsync();
            return Ok(allGames);
        }

        // GET: api/v1/games/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Game>> GetGame(int id)
        {
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound();

            return game;
        }

        // Пряме створення ігор адміном вимкнено — продукти створюються через Портал розробника
        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public IActionResult PostGame()
        {
            return StatusCode(StatusCodes.Status403Forbidden, "Створення ігор здійснюється виключно через Портал розробника.");
        }

        // Пряме редагування ігор адміном вимкнено — адмін запитує правки у розробника
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public IActionResult PutGame(int id)
        {
            return StatusCode(StatusCodes.Status403Forbidden, "Пряме редагування ігор адміном вимкнено. Надішліть розробнику запит на доопрацювання.");
        }

        // Перемикання видимості вже схваленої гри на вітрині (опубліковано / приховано)
        [HttpPost("{id}/toggle-publish")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> TogglePublish(int id)
        {
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            if (game.Status != GameStatus.Published)
                return BadRequest("Змінювати статус публікації можна лише для схвалених ігор (статус «Опубліковано»).");

            game.IsPublished = !game.IsPublished;
            await _context.SaveChangesAsync();

            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _auditLog.LogActionAsync(adminId, "GAME_PUBLISH_TOGGLED",
                $"Адмін змінив публікацію гри '{game.Title}' (ID:{id}) на {(game.IsPublished ? "Опубліковано" : "Приховано")}.");

            return Ok(new
            {
                IsPublished = game.IsPublished,
                Message = game.IsPublished
                    ? $"Гру «{game.Title}» повернуто на вітрину магазину."
                    : $"Гру «{game.Title}» знято з публікації."
            });
        }

        // Зміна знижки адміністратором (0–99%)
        [HttpPost("{id}/discount")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> UpdateDiscount(int id, [FromBody] UpdateDiscountDto dto)
        {
            if (dto.Discount < 0 || dto.Discount > 99)
                return BadRequest("Знижка має бути в межах від 0% до 99%.");

            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            decimal oldDiscount = game.Discount;
            game.Discount = Math.Round(dto.Discount, 2);
            await _context.SaveChangesAsync();

            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _auditLog.LogActionAsync(adminId, "GAME_DISCOUNT_UPDATED",
                $"Адмін змінив знижку для '{game.Title}' (ID:{id}) з {oldDiscount:0}% на {game.Discount:0}%.");

            return Ok(new
            {
                Discount = game.Discount,
                FinalPrice = game.FinalPrice,
                Message = $"Знижку для «{game.Title}» встановлено на {game.Discount:0}% (нова ціна: {game.FinalPrice:N2} ₴)."
            });
        }

        // Запит правок у розробника для гри з каталогу
        [HttpPost("{id}/request-revision")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> RequestRevision(int id, [FromBody] AdminReasonDto dto)
        {
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest("Вкажіть коментар — що саме потрібно виправити розробнику.");

            game.Status = GameStatus.NeedsRevision;
            game.IsPublished = false;
            game.ModeratorFeedback = dto.Reason.Trim();
            game.ReviewedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _auditLog.LogActionAsync(adminId, "GAME_REVISION_REQUESTED",
                $"Гру '{game.Title}' (ID:{id}) знято з вітрини та відправлено розробнику на правки. Коментар: {game.ModeratorFeedback}");

            return Ok(new { Message = $"Гру «{game.Title}» повернуто розробнику на доопрацювання." });
        }

        // Видалення гри адміном із обов'язковою причиною для розробника (soft-remove зі збереженням фідбеку)
        [HttpPost("{id}/remove")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> RemoveGameWithReason(int id, [FromBody] AdminReasonDto dto)
        {
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            if (string.IsNullOrWhiteSpace(dto.Reason))
                return BadRequest("Вкажіть причину видалення гри для розробника.");

            game.Status = GameStatus.Removed;
            game.IsPublished = false;
            game.ModeratorFeedback = dto.Reason.Trim();
            game.ReviewedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _auditLog.LogActionAsync(adminId, "GAME_DELETE",
                $"Адмін видалив гру '{game.Title}' (ID:{id}) з каталогу. Причина: {game.ModeratorFeedback}");

            return Ok(new { Message = $"Гру «{game.Title}» видалено з каталогу. Розробник отримає вказану причину." });
        }

        // DELETE: api/v1/games/5 (постійне видалення дозволене лише для вже видалених ігор без власників)
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> DeleteGame(int id)
        {
            var game = await _context.Products.FindAsync(id);
            if (game == null) return NotFound("Гру не знайдено.");

            if (game.Status != GameStatus.Removed)
                return BadRequest("Для видалення гри з каталогу скористайтеся дією видалення із зазначенням причини для розробника.");

            bool hasOwners = await _context.UserLibraries.AnyAsync(l => l.ProductId == id);
            if (hasOwners)
                return BadRequest("Неможливо фізично видалити гру, яка є у бібліотеках користувачів.");

            string gameTitle = game.Title;
            DeletePhysicalImages(game.Media);

            _context.Products.Remove(game);
            await _context.SaveChangesAsync();

            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _auditLog.LogActionAsync(adminId, "GAME_DELETE", $"Остаточно видалено гру: {gameTitle} (ID:{id})");

            return NoContent();
        }

        // GET: api/v1/games/5/has-owners
        [HttpGet("{id}/has-owners")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> HasOwners(int id)
        {
            if (!GameExists(id))
                return NotFound(new { message = "Гру не знайдено." });

            bool hasOwners = await _context.UserLibraries.AnyAsync(l => l.ProductId == id);

            return Ok(new { hasOwners = hasOwners });
        }

        // Цей метод видаляє фізичні файли зображень, пов'язаних з грою, коли гра видаляється
        private void DeletePhysicalImages(GameMedia media)
        {
            if (media == null) return;

            string wwwRootPath = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var urlsToDelete = new List<string>();

            // 1. Додаємо обкладинку (якщо це не дефолтна картинка)
            if (!string.IsNullOrEmpty(media.CoverUrl) && media.CoverUrl != "/Assets/default_game.png")
            {
                urlsToDelete.Add(media.CoverUrl);
            }

            // 2. Додаємо всі скріншоти
            if (media.Screenshots != null && media.Screenshots.Any())
            {
                urlsToDelete.AddRange(media.Screenshots);
            }

            // 3. Додаємо іконку
            if (!string.IsNullOrEmpty(media.IconUrl) && media.IconUrl != "/Assets/default_icon.png")
            {
                urlsToDelete.Add(media.IconUrl);
            }

            // 3. Знищуємо файли
            foreach (var url in urlsToDelete)
            {
                try
                {
                    var relativePath = url.TrimStart('/');

                    relativePath = relativePath.Replace('/', Path.DirectorySeparatorChar);

                    var fullPath = Path.Combine(wwwRootPath, relativePath);

                    if (System.IO.File.Exists(fullPath))
                    {
                        System.IO.File.Delete(fullPath);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Помилка видалення файлу {url}: {ex.Message}");
                }
            }
        }

        // Цей метод викликається при оновленні гри, щоб видалити старі зображення, які більше не використовуються
        private void CleanupOrphanedGameImages(GameMedia oldMedia, GameMedia newMedia)
        {
            if (oldMedia == null || newMedia == null) return;

            string wwwRootPath = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var filesToDelete = new List<string>();

            // 1. Перевіряємо обкладинку: якщо вона змінилася і це не дефолтна картинка
            if (!string.IsNullOrEmpty(oldMedia.CoverUrl) &&
                oldMedia.CoverUrl != "/Assets/default_game.png" &&
                oldMedia.CoverUrl != newMedia.CoverUrl)
            {
                filesToDelete.Add(oldMedia.CoverUrl);
            }

            // 2. Перевіряємо іконку: якщо вона змінилася і це не дефолтна картинка
            if (!string.IsNullOrEmpty(oldMedia.IconUrl) &&
                oldMedia.IconUrl != "/Assets/default_icon.png" &&
                oldMedia.IconUrl != newMedia.IconUrl)
            {
                filesToDelete.Add(oldMedia.IconUrl);
            }

            // 3. Перевіряємо скріншоти
            var oldScreenshots = oldMedia.Screenshots ?? new List<string>();
            var newScreenshots = newMedia.Screenshots ?? new List<string>();

            var orphanedScreenshots = oldScreenshots.Except(newScreenshots);
            filesToDelete.AddRange(orphanedScreenshots);

            // 4. Знищуємо знайдені файли-привиди
            foreach (var url in filesToDelete)
            {
                try
                {
                    var relativePath = url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                    var fullPath = Path.Combine(wwwRootPath, relativePath);

                    if (System.IO.File.Exists(fullPath))
                    {
                        System.IO.File.Delete(fullPath);
                    }
                }
                catch {}
            }
        }

        // POST: api/v1/games/5/upload-archive (тільки автор-розробник у статусі Draft / NeedsRevision)
        [HttpPost("{id}/upload-archive")]
        [Authorize(Policy = "DeveloperAccess")]
        [DisableRequestSizeLimit]
        [RequestFormLimits(MultipartBodyLengthLimit = long.MaxValue, ValueLengthLimit = int.MaxValue)]
        public async Task<IActionResult> UploadGameArchive(int id, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("Файл не вибрано або він порожній.");

            int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var game = await _context.Products.OfType<DigitalGame>().FirstOrDefaultAsync(g => g.Id == id);
            if (game == null)
                return NotFound("Цифрову гру не знайдено.");

            if (game.DeveloperId != userId)
                return StatusCode(StatusCodes.Status403Forbidden, "Завантажувати білд може лише автор цієї гри.");

            if (!game.CanDeveloperEdit())
                return BadRequest("Оновлювати архів гри можна лише у статусі «Чернетка» або «Потребує правок».");

            // 1. Створюємо папку "games" всередині wwwroot на сервері
            string wwwRootPath = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            string serverGamesFolder = Path.Combine(wwwRootPath, "games");
            if (!Directory.Exists(serverGamesFolder))
            {
                Directory.CreateDirectory(serverGamesFolder);
            }

            // 2. Формуємо ім'я файлу
            string safeTitle = string.Join("_", game.Title.Split(Path.GetInvalidFileNameChars())).Replace(" ", "_");
            string fileName = $"{game.Id}_{safeTitle}.zip";
            string fullPhysicalPath = Path.Combine(serverGamesFolder, fileName);
            string relativeDbPath = $"/games/{fileName}"; // Це піде в базу

            // 3. Знищуємо старий архів, ТІЛЬКИ якщо це внутрішній шлях сервера
            if (!string.IsNullOrEmpty(game.GameZipUrl) && game.GameZipUrl.StartsWith("/games/"))
            {
                string oldPhysicalPath = Path.Combine(wwwRootPath, game.GameZipUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (System.IO.File.Exists(oldPhysicalPath))
                {
                    System.IO.File.Delete(oldPhysicalPath);
                }
            }

            // 4. Зберігаємо новий файл на диску сервера
            using (var stream = new FileStream(fullPhysicalPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // 5. Оновлюємо дані гри
            game.GameZipUrl = relativeDbPath;

            // Автоматично вираховуємо розмір у ГБ (якщо не було задано)
            if (game.DownloadSize <= 0)
            {
                game.DownloadSize = Math.Round(file.Length / 1024.0 / 1024.0 / 1024.0, 3);
            }

            await _context.SaveChangesAsync();

            int adminId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            await _auditLog.LogActionAsync(adminId, "GAME_ARCHIVE_UPLOADED", $"Завантажено архів для гри ID:{id} ({game.DownloadSize} GB)");

            return Ok(new { path = relativeDbPath });
        }

        // Цей метод перевіряє, чи існує гра з вказаним ID
        private bool GameExists(int id)
        {
            return _context.Products.Any(e => e.Id == id);
        }
    }
}