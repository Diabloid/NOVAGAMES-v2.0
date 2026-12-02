using NovaGames.API.Helpers;
using NovaGames.Core.Entities;
using Xunit;

namespace NovaGames.Testing
{
    public class ModerationHelperTests
    {
        [Theory]
        [InlineData(UserRole.Moderator, UserRole.Client, true)]
        [InlineData(UserRole.Moderator, UserRole.Moderator, false)]
        [InlineData(UserRole.Moderator, UserRole.Admin, false)]
        [InlineData(UserRole.Moderator, UserRole.SuperAdmin, false)]
        [InlineData(UserRole.Admin, UserRole.Client, true)]
        [InlineData(UserRole.Admin, UserRole.Moderator, true)]
        [InlineData(UserRole.Admin, UserRole.Admin, false)]
        [InlineData(UserRole.Admin, UserRole.SuperAdmin, false)]
        [InlineData(UserRole.SuperAdmin, UserRole.Client, true)]
        [InlineData(UserRole.SuperAdmin, UserRole.Moderator, true)]
        [InlineData(UserRole.SuperAdmin, UserRole.Admin, true)]
        [InlineData(UserRole.SuperAdmin, UserRole.SuperAdmin, false)]
        [InlineData(UserRole.Client, UserRole.Client, false)]
        public void CanModerate_EnforcesStrictRoleHierarchy(UserRole actor, UserRole target, bool expected)
        {
            Assert.Equal(expected, ModerationHelper.CanModerate(actor, target));
        }

        [Fact]
        public void CreateBanError_PermanentBan_FormatsExpectedMessage()
        {
            var user = new User
            {
                IsBanned = true,
                BannedUntil = null,
                BanReason = "Шахрайство"
            };

            var error = ModerationHelper.CreateBanError(user);

            Assert.Equal("USER_BANNED", error.Code);
            Assert.True(error.IsPermanent);
            Assert.Null(error.UntilUtc);
            Assert.Equal("Шахрайство", error.Reason);
            Assert.Contains("назавжди", error.Message);
            Assert.Contains("Шахрайство", error.Message);
        }

        [Fact]
        public void CreateBanError_TemporaryBan_IncludesDateAndReason()
        {
            var until = new DateTime(2026, 12, 15, 18, 30, 0, DateTimeKind.Utc);
            var user = new User
            {
                IsBanned = true,
                BannedUntil = until,
                BanReason = "Образа гравців"
            };

            var error = ModerationHelper.CreateBanError(user);

            Assert.Equal("USER_BANNED", error.Code);
            Assert.False(error.IsPermanent);
            Assert.Equal(until, error.UntilUtc);
            Assert.Contains("15.12.2026 18:30 UTC", error.Message);
            Assert.Contains("Образа гравців", error.Message);
        }

        [Fact]
        public void CreateMuteError_TemporaryMute_IncludesDateAndReason()
        {
            var until = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);
            var user = new User
            {
                IsMuted = true,
                MutedUntil = until,
                MuteReason = "Флуд у відгуках"
            };

            var error = ModerationHelper.CreateMuteError(user);

            Assert.Equal("USER_MUTED", error.Code);
            Assert.False(error.IsPermanent);
            Assert.Equal(until, error.UntilUtc);
            Assert.Contains("10.12.2026 09:00 UTC", error.Message);
            Assert.Contains("Флуд у відгуках", error.Message);
        }

        [Fact]
        public void TryCalculateExpiryUtc_NullDurations_ReturnsPermanent()
        {
            var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

            bool ok = ModerationHelper.TryCalculateExpiryUtc(null, null, now, out var until, out var error);

            Assert.True(ok);
            Assert.Null(until);
            Assert.Null(error);
        }

        [Fact]
        public void TryCalculateExpiryUtc_PositiveDuration_AddsDaysAndHours()
        {
            var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

            bool ok = ModerationHelper.TryCalculateExpiryUtc(3, 6, now, out var until, out var error);

            Assert.True(ok);
            Assert.Null(error);
            Assert.Equal(now.AddDays(3).AddHours(6), until);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(-1, null)]
        [InlineData(null, -5)]
        public void TryCalculateExpiryUtc_InvalidDuration_ReturnsFalseWithError(int? days, int? hours)
        {
            var now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

            bool ok = ModerationHelper.TryCalculateExpiryUtc(days, hours, now, out var until, out var error);

            Assert.False(ok);
            Assert.Null(until);
            Assert.False(string.IsNullOrWhiteSpace(error));
        }
    }
}
