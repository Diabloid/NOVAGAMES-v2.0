using NovaGames.UI.Models.DTOs;
using Xunit;

namespace NovaGames.Testing
{
    public class AuditLogTests
    {
        [Theory]
        [InlineData("USER_BAN", "#FF5555")]
        [InlineData("GAME_DELETE", "#FF5555")]
        [InlineData("SUBSCRIPTION_EXPIRED", "#FF5555")]
        [InlineData("ORDER_DECLINED", "#FF5555")]
        [InlineData("USER_MUTE", "#FF5555")]
        [InlineData("CHECKOUT", "#00D26A")]
        [InlineData("REGISTER", "#00D26A")]
        [InlineData("USER_UNBAN", "#00D26A")]
        [InlineData("USER_UNMUTE", "#00D26A")]
        [InlineData("SUBSCRIPTION_RENEWED", "#00D26A")]
        [InlineData("REVIEW_REPORT", "#FFB900")]
        [InlineData("SHIPPING_SIMULATE", "#FFB900")]
        [InlineData("LOGIN", "#00ADEF")]
        [InlineData("GAME_UPDATE", "#00ADEF")]
        [InlineData("ROLE_CHANGE", "#00ADEF")]
        public void ClassifyActionColor_ReturnsExpectedSemanticHex(string actionType, string expectedHex)
        {
            Assert.Equal(expectedHex, AuditLogItemDto.ClassifyActionColor(actionType));
        }

        [Fact]
        public void UserDisplay_FormatsSystemAndNamedUsersProperly()
        {
            var systemLog = new AuditLogItemDto { UserId = null, Username = "" };
            var namedUserLog = new AuditLogItemDto { UserId = 7, Username = "cute_metalhead" };
            var idOnlyLog = new AuditLogItemDto { UserId = 12, Username = "" };

            Assert.Equal("Система", systemLog.UserDisplay);
            Assert.Equal("cute_metalhead (#7)", namedUserLog.UserDisplay);
            Assert.Equal("ID #12", idOnlyLog.UserDisplay);
        }

        [Fact]
        public void FormatActionLabel_TranslatesKnownActionsAndKeepsUnknownFallback()
        {
            Assert.Equal("Блокування юзера", AuditLogItemDto.FormatActionLabel("USER_BAN"));
            Assert.Equal("Оформлення покупки", AuditLogItemDto.FormatActionLabel("CHECKOUT"));
            Assert.Equal("CUSTOM_EVENT_X", AuditLogItemDto.FormatActionLabel("CUSTOM_EVENT_X"));
        }
    }
}
