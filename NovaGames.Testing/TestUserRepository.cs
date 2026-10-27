using NovaGames.Core.Interfaces;
using NovaGames.Core.Models;
using NovaGames.Core.Repositories;
using System.Runtime.CompilerServices;

namespace NovaGames.Testing
{
    // 1. Фейковий логер
    public class FakeLogger : ILogger
    {
        public Task LogAsync(string message, LogType type, [CallerMemberName] string callerName = "", [CallerFilePath] string filePath = "")
        {
            return Task.CompletedTask;
        }
    }

    // 2. Клас з тестами
    public class TestUserRepository
    {
        [Fact]
        public async Task RegisterAndLogin_ShouldWorkCorrectly()
        {
            // Підготовка
            var fakeLogger = new FakeLogger();

            // Створюємо репозиторій.
            var repo = new UserRepository(fakeLogger);

            // Генеруємо унікальний логін
            string testLogin = "User_" + Guid.NewGuid().ToString().Substring(0, 5);
            string testPass = "Pass123";

            var newUser = new User(testLogin, testPass);

            // Дії

            // 1. Реєструємо
            await repo.AddAsync(newUser);

            // 2. Пробуємо увійти
            var loggedInUser = await repo.AuthenticateAsync(testLogin, testPass);

            // Перевірки

            // Перевіряємо, що користувач повернувся (не null)
            Assert.NotNull(loggedInUser);

            // Перевіряємо, що це саме той користувач
            Assert.Equal(testLogin, loggedInUser!.Username);
        }

        [Fact]
        public async Task Login_WithWrongPassword_ShouldFail()
        {
            // Підготовка
            var fakeLogger = new FakeLogger();
            var repo = new UserRepository(fakeLogger);

            string login = "User_" + Guid.NewGuid().ToString().Substring(0, 5);
            string pass = "Pass123";

            // Реєструємо юзера
            await repo.AddAsync(new User(login, pass));

            // Дії
            // Пробуємо зайти з неправильним паролем
            var result = await repo.AuthenticateAsync(login, "WrongPass000");

            // Перевірки
            // Має повернутися null, бо пароль невірний
            Assert.Null(result);
        }
    }
}