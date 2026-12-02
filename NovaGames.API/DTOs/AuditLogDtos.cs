using System;
using System.Collections.Generic;

namespace NovaGames.API.DTOs
{
    public class AuditLogItemDto
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string ActionType { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
    }

    public class PagedAuditLogsResponseDto
    {
        public List<AuditLogItemDto> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
        public List<string> AvailableActionTypes { get; set; } = new();
    }
}
