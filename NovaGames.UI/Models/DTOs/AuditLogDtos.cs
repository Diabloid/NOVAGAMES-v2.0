using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NovaGames.UI.Models.DTOs
{
    public class AuditLogItemDto
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string ActionType { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }

        [JsonIgnore]
        public DateTime TimestampLocal => Timestamp.Kind == DateTimeKind.Utc
            ? Timestamp.ToLocalTime()
            : Timestamp;

        [JsonIgnore]
        public string TimestampFormatted => TimestampLocal.ToString("dd.MM.yyyy HH:mm:ss");

        [JsonIgnore]
        public string UserDisplay
        {
            get
            {
                if (!UserId.HasValue) return "Система";
                return string.IsNullOrWhiteSpace(Username)
                    ? $"ID #{UserId.Value}"
                    : $"{Username} (#{UserId.Value})";
            }
        }

        [JsonIgnore]
        public string ActionColorHex => ClassifyActionColor(ActionType);

        [JsonIgnore]
        public string ActionDisplayLabel => FormatActionLabel(ActionType);

        public static string ClassifyActionColor(string? actionType)
        {
            if (string.IsNullOrWhiteSpace(actionType)) return "#AAAAAA";
            string upper = actionType.ToUpperInvariant();

            // Критичні / деструктивні дії та відмови — червоний
            if (upper.Contains("DELETE") || upper.Contains("REMOVE") ||
                upper.Contains("BAN") && !upper.Contains("UNBAN") ||
                upper.Contains("MUTE") && !upper.Contains("UNMUTE") ||
                upper.Contains("BLOCK") || upper.Contains("DECLIN") ||
                upper.Contains("FAIL") || upper.Contains("REJECT") ||
                upper.Contains("EXPIRE"))
            {
                return "#FF5555";
            }

            // Позитивні події: покупки, реєстрація, створення, поновлення, зняття санкцій — зелений
            if (upper.Contains("REGISTER") || upper.Contains("CHECKOUT") ||
                upper.Contains("PURCHASE") || upper.Contains("ORDER") ||
                upper.Contains("TOPUP") || upper.Contains("WALLET") ||
                upper.Contains("RENEW") || upper.Contains("ACTIVATE") ||
                upper.Contains("CREATE") || upper.Contains("ADD") ||
                upper.Contains("UNBAN") || upper.Contains("UNMUTE") ||
                upper.Contains("RECEIVED") || upper.Contains("APPROVE"))
            {
                return "#00D26A";
            }

            // Попередження, скарги, симуляції, скасування — бурштиновий
            if (upper.Contains("REPORT") || upper.Contains("SIMULATE") ||
                upper.Contains("CANCEL") || upper.Contains("TOGGLE") ||
                upper.Contains("DISMISS") || upper.Contains("SHIP"))
            {
                return "#FFB900";
            }

            // Оновлення, редагування, вхід, зміна ролі/профілю — синій
            if (upper.Contains("UPDATE") || upper.Contains("EDIT") ||
                upper.Contains("ROLE") || upper.Contains("LOGIN") ||
                upper.Contains("PASSWORD") || upper.Contains("EMAIL") ||
                upper.Contains("AVATAR") || upper.Contains("DELIVERY") ||
                upper.Contains("CATALOG") || upper.Contains("STATUS"))
            {
                return "#00ADEF";
            }

            return "#AAAAAA";
        }

        public static string FormatActionLabel(string? actionType)
        {
            if (string.IsNullOrWhiteSpace(actionType)) return "Невідома подія";

            return actionType.Trim().ToUpperInvariant() switch
            {
                "LOGIN" => "Вхід у систему",
                "REGISTER" => "Реєстрація",
                "CART_ADD" => "Додавання в кошик",
                "CART_REMOVE" => "Видалення з кошика",
                "CHECKOUT" => "Оформлення покупки",
                "PURCHASE" => "Покупка",
                "WALLET_TOPUP" => "Поповнення гаманця",
                "GAME_CREATE" or "CREATE_GAME" => "Створення гри",
                "GAME_UPDATE" or "UPDATE_GAME" => "Оновлення гри",
                "GAME_DELETE" or "DELETE_GAME" => "Видалення гри",
                "USER_BAN" => "Блокування юзера",
                "USER_UNBAN" => "Розблокування юзера",
                "USER_MUTE" => "Мут відгуків",
                "USER_UNMUTE" => "Зняття муту",
                "ROLE_CHANGE" or "CHANGE_ROLE" => "Зміна ролі",
                "REVIEW_CREATE" => "Новий відгук",
                "REVIEW_DELETE" => "Видалення відгуку",
                "REVIEW_REPORT" => "Скарга на відгук",
                "REPORT_RESOLVE" => "Розгляд скарги",
                "REPORT_DISMISS" => "Відхилення скарги",
                "SHIPPING_UPDATE" => "Оновлення доставки",
                "SHIPPING_SIMULATE" => "Симуляція доставки",
                "ORDER_RECEIVED" => "Посилку отримано",
                "ORDER_DECLINED" => "Відмова від посилки",
                "SUBSCRIPTION_ACTIVATED" or "SUBSCRIPTION_ACTIVATE" => "Активація підписки",
                "SUBSCRIPTION_RENEWED" or "SUBSCRIPTION_RENEW" => "Поновлення підписки",
                "SUBSCRIPTION_AUTO_RENEWED" or "SUBSCRIPTION_AUTO_RENEW" => "Автоподовження підписки",
                "SUBSCRIPTION_EXPIRED" => "Завершення підписки",
                "SUBSCRIPTION_AUTORENEW_TOGGLED" => "Зміна автоподовження",
                "SUBSCRIPTION_RENEWAL_FAILED" => "Помилка списання підписки",
                "SUBSCRIPTION_CATALOG_UPDATED" => "Оновлення пулу підписки",
                "DELIVERY_INFO_UPDATE" => "Оновлення адреси доставки",
                "DEVELOPER_APP_SUBMITTED" => "Заявка на розробника",
                "DEVELOPER_APP_APPROVED" => "Схвалення розробника",
                "DEVELOPER_APP_REJECTED" => "Відхилення розробника",
                "DEV_GAME_DRAFT_CREATE" => "Чернетка гри розробника",
                "DEV_GAME_UPDATE" => "Редагування гри розробником",
                "DEV_GAME_DELETE" => "Видалення чернетки розробником",
                "GAME_SUBMITTED" => "Подача гри на модерацію",
                "GAME_APPROVED" => "Схвалення й публікація гри",
                "GAME_REVISION_REQUESTED" => "Запит правок по грі",
                "GAME_REJECTED" => "Відхилення гри",
                "GAME_PUBLISH_TOGGLED" => "Зміна публікації гри",
                "GAME_DISCOUNT_UPDATED" => "Зміна знижки на гру",
                "USER_DEVELOPER_STATUS" => "Зміна статусу розробника",
                "USER_MODERATOR_STATUS" => "Зміна прав модератора",
                _ => actionType
            };
        }
    }

    public class PagedAuditLogsResponseDto
    {
        public List<AuditLogItemDto> Items { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 25;
        public int TotalPages { get; set; } = 1;
        public List<string> AvailableActionTypes { get; set; } = new();
    }

    public class ServerHealthDto
    {
        public string Status { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public DateTime ServerTimeUtc { get; set; }
    }
}
