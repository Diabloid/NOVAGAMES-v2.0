using NovaGames.Core.Entities;
using Xunit;

namespace NovaGames.Testing
{
    public class UserDomainTests
    {
        [Fact]
        public void User_DefaultValues_AreCorrect()
        {
            var user = new User
            {
                Username = "TestUser"
            };

            Assert.Equal("TestUser", user.Username);
            Assert.Equal(UserRole.Client, user.Role);
            Assert.Equal(0.0m, user.WalletBalance);
            Assert.Equal("#00ADEF", user.AvatarBorderColorHex);
            Assert.NotNull(user.SavedCards);
            Assert.Empty(user.SavedCards);
            Assert.False(user.IsBanned);
            Assert.Null(user.BannedUntil);
            Assert.Null(user.BanReason);
            Assert.False(user.IsMuted);
            Assert.Null(user.MutedUntil);
            Assert.Null(user.MuteReason);
            Assert.False(user.IsCurrentlyBanned);
            Assert.False(user.IsCurrentlyMuted);
        }

        [Theory]
        [InlineData(UserRole.Client, 0)]
        [InlineData(UserRole.Moderator, 1)]
        [InlineData(UserRole.Admin, 2)]
        [InlineData(UserRole.SuperAdmin, 3)]
        public void UserRole_EnumValues_MatchExpectedIntegers(UserRole role, int expectedValue)
        {
            Assert.Equal(expectedValue, (int)role);
        }

        [Fact]
        public void IsBanActive_PermanentBan_ReturnsTrue()
        {
            var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            var user = new User
            {
                IsBanned = true,
                BannedUntil = null,
                BanReason = "Читерство"
            };

            Assert.True(user.IsBanActive(now));
        }

        [Fact]
        public void IsBanActive_TemporaryBan_RespectsExpiry()
        {
            var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            var user = new User
            {
                IsBanned = true,
                BannedUntil = now.AddHours(2),
                BanReason = "Токсичність"
            };

            Assert.True(user.IsBanActive(now));
            Assert.False(user.IsBanActive(now.AddHours(2)));
            Assert.False(user.IsBanActive(now.AddHours(3)));
        }

        [Fact]
        public void ClearBan_ResetsAllBanFields()
        {
            var user = new User
            {
                IsBanned = true,
                BannedUntil = DateTime.UtcNow.AddDays(7),
                BanReason = "Порушення"
            };

            user.ClearBan();

            Assert.False(user.IsBanned);
            Assert.Null(user.BannedUntil);
            Assert.Null(user.BanReason);
        }

        [Fact]
        public void IsMuteActive_TemporaryAndPermanent_RespectsExpiry()
        {
            var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            var tempMuted = new User
            {
                IsMuted = true,
                MutedUntil = now.AddDays(1),
                MuteReason = "Спам у відгуках"
            };

            Assert.True(tempMuted.IsMuteActive(now));
            Assert.False(tempMuted.IsMuteActive(now.AddDays(1)));

            tempMuted.ClearMute();
            Assert.False(tempMuted.IsMuted);
            Assert.Null(tempMuted.MutedUntil);
            Assert.Null(tempMuted.MuteReason);

            var permMuted = new User { IsMuted = true, MutedUntil = null };
            Assert.True(permMuted.IsMuteActive(now.AddYears(10)));
        }

        [Fact]
        public void ReviewReport_DefaultStatus_IsPending()
        {
            var report = new ReviewReport
            {
                ReviewId = 10,
                ReporterUserId = 2,
                Reason = "Образливі слова"
            };

            Assert.Equal(ReportStatus.Pending, report.Status);
            Assert.Null(report.ResolvedByUserId);
            Assert.Null(report.ResolvedAt);
        }
    }
}
