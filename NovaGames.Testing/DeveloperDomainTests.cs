using NovaGames.Core.Entities;
using NovaGames.UI.Models.DTOs;
using System.Text.Json;
using Xunit;

namespace NovaGames.Testing
{
    public class DeveloperDomainTests
    {
        [Theory]
        [InlineData(GameStatus.Draft, true, true, true)]
        [InlineData(GameStatus.NeedsRevision, true, true, false)]
        [InlineData(GameStatus.PendingReview, false, false, false)]
        [InlineData(GameStatus.Published, false, false, false)]
        [InlineData(GameStatus.Rejected, false, false, true)]
        [InlineData(GameStatus.Removed, false, false, true)]
        public void GameStatus_EnforcesDeveloperPermissionsCorrectly(
            GameStatus status, bool canEdit, bool canSubmit, bool canDelete)
        {
            var game = new DigitalGame { Title = "Nova Quest", Status = status };

            Assert.Equal(canEdit, game.CanDeveloperEdit());
            Assert.Equal(canSubmit, game.CanDeveloperSubmit());
            Assert.Equal(canDelete, game.CanDeveloperDelete());
        }

        [Theory]
        [InlineData(GameStatus.Published, true, true)]
        [InlineData(GameStatus.Published, false, false)]
        [InlineData(GameStatus.PendingReview, true, false)]
        [InlineData(GameStatus.NeedsRevision, true, false)]
        [InlineData(GameStatus.Draft, true, false)]
        [InlineData(GameStatus.Rejected, true, false)]
        [InlineData(GameStatus.Removed, true, false)]
        public void IsVisibleInStore_OnlyTrueWhenPublishedStatusAndIsPublishedFlag(
            GameStatus status, bool isPublished, bool expectedVisible)
        {
            var game = new DigitalGame { Title = "Starlight", Status = status, IsPublished = isPublished };

            Assert.Equal(expectedVisible, game.IsVisibleInStore());
        }

        [Fact]
        public void User_SupportsMultiRoleDeveloperFlagIndependentlyOfRole()
        {
            var clientDev = new User { Username = "indie", Role = UserRole.Client, IsDeveloper = true };
            var adminDev = new User { Username = "boss", Role = UserRole.Admin, IsDeveloper = true };
            var plainClient = new User { Username = "player", Role = UserRole.Client, IsDeveloper = false };

            Assert.True(clientDev.IsDeveloper);
            Assert.Equal(UserRole.Client, clientDev.Role);
            Assert.True(adminDev.IsDeveloper);
            Assert.Equal(UserRole.Admin, adminDev.Role);
            Assert.False(plainClient.IsDeveloper);
        }

        [Fact]
        public void AdminGameSubmissionDto_FormatsUkrainianStatusLabels()
        {
            Assert.Equal("Чернетка", AdminGameSubmissionDto.FormatGameStatusLabel(GameStatus.Draft, false));
            Assert.Equal("На модерації", AdminGameSubmissionDto.FormatGameStatusLabel(GameStatus.PendingReview, false));
            Assert.Equal("Потребує правок", AdminGameSubmissionDto.FormatGameStatusLabel(GameStatus.NeedsRevision, false));
            Assert.Equal("Опубліковано", AdminGameSubmissionDto.FormatGameStatusLabel(GameStatus.Published, true));
            Assert.Equal("Приховано адміном", AdminGameSubmissionDto.FormatGameStatusLabel(GameStatus.Published, false));
            Assert.Equal("Відхилено", AdminGameSubmissionDto.FormatGameStatusLabel(GameStatus.Rejected, false));
            Assert.Equal("Видалено адміном", AdminGameSubmissionDto.FormatGameStatusLabel(GameStatus.Removed, false));
        }

        [Fact]
        public void Game_PolymorphicJsonRoundTrip_EmitsTypeDiscriminatorAndPreservesDeveloperName()
        {
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            Game digital = new DigitalGame
            {
                Title = "Cyber Nova",
                DeveloperName = "Nova Studio",
                Price = 299m,
                Status = GameStatus.Draft
            };

            string json = JsonSerializer.Serialize<Game>(digital, options);
            Assert.Contains("\"$type\":\"digital\"", json);

            var restored = JsonSerializer.Deserialize<Game>(json, options);
            var restoredDigital = Assert.IsType<DigitalGame>(restored);
            Assert.Equal("Cyber Nova", restoredDigital.Title);
            Assert.Equal("Nova Studio", restoredDigital.DeveloperName);
        }

        [Theory]
        [InlineData(UserRole.Client, false, false, false)]
        [InlineData(UserRole.Moderator, false, true, false)]
        [InlineData(UserRole.Moderator, true, true, false)]
        [InlineData(UserRole.Admin, false, false, false)]
        [InlineData(UserRole.Admin, true, true, true)]
        [InlineData(UserRole.SuperAdmin, false, false, false)]
        [InlineData(UserRole.SuperAdmin, true, true, true)]
        public void User_ModeratorMultiRoleAccess_WorksAsExpected(
            UserRole role, bool isModeratorFlag, bool expectedAccess, bool expectedBadge)
        {
            var user = new User { Username = "test", Role = role, IsModerator = isModeratorFlag };

            Assert.Equal(expectedAccess, user.HasModeratorAccess());
            Assert.Equal(expectedBadge, user.ShowModeratorBadge);
        }
    }
}
