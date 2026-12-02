# 🎮 NOVAGAMES v2.0

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/Desktop-WPF%20%2F%20MVVM-0078D4?logo=windows&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/Backend-ASP.NET%20Core%20Web%20API-5C2D91?logo=dotnet&logoColor=white)
![MySQL](https://img.shields.io/badge/Database-MySQL%20%2B%20EF%20Core-4479A1?logo=mysql&logoColor=white)
![Stripe](https://img.shields.io/badge/Payments-Stripe-635BFF?logo=stripe&logoColor=white)
![Tests](https://img.shields.io/badge/xUnit-125%20Tests%20Passing-2EA44F?logo=checkmarx&logoColor=white)

**NOVAGAMES v2.0** — повнофункціональна десктопна платформа цифрової дистрибуції ігор та ігровий лаунчер (Steam-like екосистема), побудована на стеку **.NET 10**, **WPF**, **ASP.NET Core Web API**, **Entity Framework Core (Pomelo MySQL)** та **Stripe**.

Проєкт охоплює повний життєвий цикл ігрової платформи: від вітрини магазину, кошика, підписок і гібридної оплати до завантаження й запуску ігор, порталу розробників, модерації контенту та адміністрування з журналом аудиту.

---

## ✨ Основні можливості

### 🛒 Магазин, оплата та підписки
- **Каталог ігор та фізичних видань:** фільтрація за жанрами, пошук, детальна сторінка гри з галереєю скріншотів, системними вимогами та статусами наявності.
- **Гібридний чекаут:** оплата через внутрішній гаманець (**NovaGames Wallet**) або банківською карткою через **Stripe**; поповнення балансу гаманця.
- **Фізичні диски та доставка:** окремий потік оформлення доставки (отримувач, телефон, місто, відділення) із відстеженням статусу замовлень у розділі **Мої покупки**.
- **Підписки (Game Pass-модель):** підписні плани з автоматичним відкриттям доступу до каталогу включених ігор, переглядом списку ігор на сторінці підписки, ручним/достроковим продовженням і фільтрацією історії покупок.

### 🚀 Ігровий лаунчер і бібліотека
- **Власна бібліотека:** перегляд придбаних і доступних за підпискою ігор, створення користувацьких категорій.
- **Завантаження та запуск:** скачування `.zip`-білдів з API-сервера з прогресом, розпакування, локальний запуск ігор та облік ігрового часу.
- **Профіль і безпека:** підтвердження електронної пошти через SMTP, персоналізація аватарки та акцентної рамки, безпечне локальне збереження сесії через Windows **DPAPI**.

### 🧑‍💻 Портал розробників (Developer Portal)
- Подача заявки на отримання статусу розробника з подальшим розглядом адміністрацією.
- Повний цикл публікації ігор: створення картки гри, завантаження обкладинки, скріншотів та білду гри, відправка на модерацію, перегляд причин відхилення та повторна подача.

### 🛡️ Модерація, адміністрування та аудит
- **Гнучка рольова модель:** `User`, `Developer` (прапор), `Moderator` (прапор + окрема policy `ModeratorAccess`), `Admin`, `SuperAdmin`.
- **Панель модератора:** модерація відгуків, винесення попереджень/обмежень та розгляд скарг.
- **Панель адміністратора:** передперегляд поданих ігор (`AdminGamePreviewWindow`) перед схваленням у магазин, керування користувачами, ролями, підписками та замовленнями.
- **Audit Log:** структурований журнал дій адміністраторів і модераторів із фіксацією цільових сутностей, причин та часових міток.

### 🎨 UI/UX та інженерна оптимізація WPF
- Єдина темна дизайн-система (`App.xaml`), кастомні стилі контролів, анімації переходів і модальних вікон.
- **GPU-прискорений рендеринг:** кастомний `WindowChrome` без `AllowsTransparency="True"`, відмова від важких повноекранних blur-шейдерів.
- **Віртуалізація списків:** `VirtualizingPanel.IsVirtualizing="True"` + `VirtualizationMode="Recycling"` з попіксельним скролінгом.
- **Плавний інерційний скролінг:** глобальний `SmoothScrollHelper` із прив'язкою до VSync (`CompositionTarget.Rendering`) для відчуття плавності на рівні сучасних веб-додатків.

---

## 🏗️ Архітектура проєкту

```mermaid
flowchart LR
    UI["NovaGames.UI<br/>WPF Desktop Client + Launcher<br/>(Views, ViewModels, Services, Helpers)"]
    API["NovaGames.API<br/>ASP.NET Core Web API<br/>(13 REST Controllers, JWT, Policies)"]
    Core["NovaGames.Core<br/>Shared Domain & Contracts<br/>(Entities, Enums, DTOs)"]
    Tests["NovaGames.Testing<br/>xUnit Test Suite<br/>(125 Unit & DI Tests)"]
    DB[("MySQL 8+<br/>EF Core / Pomelo")]
    Stripe["Stripe API<br/>Payments & Wallet Top-Up"]
    SMTP["SMTP Server<br/>Email Verification"]

    UI -- "HTTPS REST + JWT Bearer" --> API
    UI --> Core
    API --> Core
    Tests --> Core
    Tests --> API
    API --> DB
    API --> Stripe
    API --> SMTP
```

### Структура рішення (`NOVAGAMES v2.0.sln`)

| Проєкт | Призначення |
| :--- | :--- |
| **`NovaGames.Core`** | Спільні доменні моделі (`User`, `Game`, `Order`, `Subscription`, `Review`, `AuditLog`, тощо), переліки та DTO-контракти. |
| **`NovaGames.API`** | REST API на ASP.NET Core (.NET 10): 13 контролерів (`Auth`, `Games`, `Cart`, `Orders`, `Library`, `Subscriptions`, `Wallet`, `Reviews`, `Developer`, `Moderation`, `Users`, `AuditLogs`, `Upload`), EF Core міграції, JWT-автентифікація, Stripe та SMTP інтеграції, Swagger. |
| **`NovaGames.UI`** | Десктопний клієнт на WPF (.NET 10 Windows): 20 вікон і view, HTTP-клієнт з DI, шифрування токенів через DPAPI, менеджер завантажень і запуску ігор, дизайн-система та плавний скролінг. |
| **`NovaGames.Testing`** | 125 автоматичних юніт-тестів (xUnit): доменна логіка ігор, користувачів, підписок, доставки, модерації, розробників, аудит-логів та перевірка графа DI-контейнера. |

---

## 🛠️ Технологічний стек

- **Runtime & Language:** C# / .NET 10 (`net10.0` та `net10.0-windows`)
- **Desktop UI:** WPF, XAML, `WindowChrome`, MVVM / Reactive UI helpers
- **Backend:** ASP.NET Core Web API, Swagger / Swashbuckle
- **Database:** MySQL 8+, Entity Framework Core 9, `Pomelo.EntityFrameworkCore.MySql`
- **Security:** JWT Bearer Authentication, `BCrypt.Net-Next`, Windows DPAPI (`ProtectedData`), Role & Policy-based Authorization
- **External Integrations:** `Stripe.net` (v52), SMTP (Gmail / будь-який SMTP-провайдер)
- **Testing:** xUnit (`125` tests)

---

## 🚀 Швидкий старт (Локальний запуск)

### Передумови
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- **MySQL Server 8.0+**
- Windows 10 / 11 (для запуску WPF-клієнта `NovaGames.UI`)

### 1. Клонування репозиторію
```bash
git clone https://github.com/Diabloid/NOVAGAMES-v2.0.git
cd NOVAGAMES-v2.0
```

### 2. Налаштування конфігурації API
Скопіюй шаблон конфігурації та заповни свої локальні значення:
```bash
cp NovaGames.API/appsettings.example.json NovaGames.API/appsettings.json
```

Відредагуй `NovaGames.API/appsettings.json`:
- `ConnectionStrings:DefaultConnection` — рядок підключення до твоєї локальної бази MySQL;
- `JwtSettings:SecretKey` — випадковий секретний ключ довжиною не менше 32 символів;
- `EmailSettings` — SMTP-дані (опціонально, для відправки кодів підтвердження пошти);
- `Stripe:SecretKey` — тестовий ключ Stripe (`sk_test_...`, опціонально для оплати карткою).

> Файл `NovaGames.API/appsettings.json` додано до `.gitignore`, щоб реальні ключі ніколи не потрапляли до репозиторію.

### 3. Застосування міграцій бази даних
```bash
dotnet ef database update --project NovaGames.API
```

### 4. Запуск API та WPF-клієнта
У **Visual Studio**:
1. Відкрий `NOVAGAMES v2.0.sln`.
2. У властивостях рішення обери **Multiple Startup Projects** і вистав `Start` для **`NovaGames.API`** та **`NovaGames.UI`**.
3. Натисни **F5**.

Або через CLI у двох терміналах:
```bash
# Термінал 1 — Backend API (https://localhost:7232)
dotnet run --project NovaGames.API

# Термінал 2 — Desktop WPF Client
dotnet run --project NovaGames.UI
```

### Дефолтний обліковий запис SuperAdmin (Development Seed)
При першому запуску API, якщо у БД ще немає жодного `SuperAdmin`, автоматично створюється адміністратор:
- **Логін:** `cute_metalhead`
- **Пароль:** `NovaStore2026`

---

## 🧪 Запуск тестів

```bash
dotnet test "NOVAGAMES v2.0.sln"
```

Тестовий набір покриває:
- Доменну логіку ігор, користувачів, підписок, доставки, модерації та порталу розробників;
- Структуру та мітки аудит-логів;
- Повну перевірку DI-контейнера (`DependencyInjectionTests`).

---

## 👤 Автор

**Іван Сафрюк** ([@Diabloid](https://github.com/Diabloid))  
Спеціальність 121 — Інженерія програмного забезпечення.
