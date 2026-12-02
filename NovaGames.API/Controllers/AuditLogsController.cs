using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NovaGames.API.Data;
using NovaGames.API.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NovaGames.API.Controllers
{
    [Route("api/v1/audit-logs")]
    [ApiController]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public class AuditLogsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AuditLogsController(AppDbContext context)
        {
            _context = context;
        }

        // Отримання сторінки аудит-логів із фільтрацією за типом події, користувачем, пошуком і датами
        [HttpGet]
        public async Task<ActionResult<PagedAuditLogsResponseDto>> GetAuditLogs(
            [FromQuery] string? actionType = null,
            [FromQuery] int? userId = null,
            [FromQuery] string? search = null,
            [FromQuery] DateTime? dateFrom = null,
            [FromQuery] DateTime? dateTo = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 25)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = BuildFilteredQuery(actionType, userId, search, dateFrom, dateTo);

            int totalCount = await query.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            if (page > totalPages) page = totalPages;

            var items = await query
                .OrderByDescending(x => x.Timestamp)
                .ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var actionTypes = await _context.AuditLogs
                .AsNoTracking()
                .Select(a => a.ActionType)
                .Where(t => !string.IsNullOrEmpty(t))
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            return Ok(new PagedAuditLogsResponseDto
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = totalPages,
                AvailableActionTypes = actionTypes
            });
        }

        // Експорт відфільтрованих аудит-логів у CSV (UTF-8 з BOM для коректного відкриття в Excel)
        [HttpGet("export")]
        public async Task<IActionResult> ExportAuditLogsCsv(
            [FromQuery] string? actionType = null,
            [FromQuery] int? userId = null,
            [FromQuery] string? search = null,
            [FromQuery] DateTime? dateFrom = null,
            [FromQuery] DateTime? dateTo = null)
        {
            var query = BuildFilteredQuery(actionType, userId, search, dateFrom, dateTo);

            var items = await query
                .OrderByDescending(x => x.Timestamp)
                .ThenByDescending(x => x.Id)
                .Take(5000)
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Id,TimestampUtc,UserId,Username,ActionType,Details");

            foreach (var item in items)
            {
                sb.Append(item.Id).Append(',');
                sb.Append(item.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")).Append(',');
                sb.Append(item.UserId?.ToString() ?? string.Empty).Append(',');
                sb.Append(EscapeCsv(item.Username)).Append(',');
                sb.Append(EscapeCsv(item.ActionType)).Append(',');
                sb.AppendLine(EscapeCsv(item.Details));
            }

            var preamble = Encoding.UTF8.GetPreamble();
            var bodyBytes = Encoding.UTF8.GetBytes(sb.ToString());
            var resultBytes = new byte[preamble.Length + bodyBytes.Length];
            Buffer.BlockCopy(preamble, 0, resultBytes, 0, preamble.Length);
            Buffer.BlockCopy(bodyBytes, 0, resultBytes, preamble.Length, bodyBytes.Length);

            string fileName = $"novagames_audit_logs_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
            return File(resultBytes, "text/csv; charset=utf-8", fileName);
        }

        private IQueryable<AuditLogItemDto> BuildFilteredQuery(
            string? actionType,
            int? userId,
            string? search,
            DateTime? dateFrom,
            DateTime? dateTo)
        {
            var joined = from log in _context.AuditLogs.AsNoTracking()
                         join user in _context.Users.AsNoTracking()
                             on log.UserId equals user.Id into userJoin
                         from u in userJoin.DefaultIfEmpty()
                         select new AuditLogItemDto
                         {
                             Id = log.Id,
                             UserId = log.UserId,
                             Username = u != null ? u.Username : string.Empty,
                             ActionType = log.ActionType,
                             Details = log.Details,
                             Timestamp = log.Timestamp
                         };

            if (!string.IsNullOrWhiteSpace(actionType) &&
                !actionType.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                string targetAction = actionType.Trim();
                joined = joined.Where(x => x.ActionType == targetAction);
            }

            if (userId.HasValue)
            {
                joined = joined.Where(x => x.UserId == userId.Value);
            }

            if (dateFrom.HasValue)
            {
                DateTime fromUtc = DateTime.SpecifyKind(dateFrom.Value.Date, DateTimeKind.Utc);
                joined = joined.Where(x => x.Timestamp >= fromUtc);
            }

            if (dateTo.HasValue)
            {
                // Включаємо весь кінцевий день до 23:59:59.9999999
                DateTime toExclusiveUtc = DateTime.SpecifyKind(dateTo.Value.Date.AddDays(1), DateTimeKind.Utc);
                joined = joined.Where(x => x.Timestamp < toExclusiveUtc);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim();
                joined = joined.Where(x =>
                    x.Details.Contains(term) ||
                    x.ActionType.Contains(term) ||
                    x.Username.Contains(term));
            }

            return joined;
        }

        private static string EscapeCsv(string? value)
        {
            if (string.IsNullOrEmpty(value)) return "\"\"";
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
    }
}
