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
    }
}
