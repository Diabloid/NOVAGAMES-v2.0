using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using NovaGames.Core.Entities;
using System.Text.Json;

namespace NovaGames.API.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        // Таблиці
        public DbSet<User> Users { get; set; }
        public DbSet<Game> Products { get; set; }
        public DbSet<CartItem> CartItems { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<ShippingDetail> ShippingDetails { get; set; }
        public DbSet<UserLibrary> UserLibraries { get; set; }
        public DbSet<UserSubscription> UserSubscriptions { get; set; }
        public DbSet<SubscriptionCatalogGame> SubscriptionCatalogGames { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<SavedCard> SavedCards { get; set; }
        public DbSet<Review> Reviews { get; set; }
        public DbSet<ReviewReport> ReviewReports { get; set; }
        public DbSet<DeveloperApplication> DeveloperApplications { get; set; }

        // Правила
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 1. Композитний ключ для Бібліотеки
            modelBuilder.Entity<UserLibrary>()
                .HasKey(ul => new { ul.UserId, ul.ProductId });

            // 2. Налаштування таблиці Ігор
            modelBuilder.Entity<Game>(entity =>
            {
                // Точність для грошей
                entity.Property(g => g.Price).HasColumnType("decimal(18,2)");

                // Зберігаємо медіа як JSON-рядок
                entity.Property(g => g.Media)
                      .HasConversion(
                          media => JsonSerializer.Serialize(media, new JsonSerializerOptions()),
                          json => JsonSerializer.Deserialize<GameMedia>(json, new JsonSerializerOptions())!)
                      .HasColumnType("json");

                // Патерн TPH (Table-Per-Hierarchy)
                entity.HasDiscriminator<string>("ProductType")
                      .HasValue<DigitalGame>("Digital")
                      .HasValue<PhysicalGame>("Physical")
                      .HasValue<SubscriptionGame>("Subscription");
                var genreComparer = new ValueComparer<List<string>>(
                     (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
                     c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
                     c => c.ToList());

                entity.Property(g => g.Genres)
                      .HasConversion(
                          v => JsonSerializer.Serialize(v, new JsonSerializerOptions()),
                          v => JsonSerializer.Deserialize<List<string>>(v, new JsonSerializerOptions())!)
                      .HasColumnType("json")
                      .Metadata.SetValueComparer(genreComparer);
                modelBuilder.Entity<DigitalGame>(entity =>
                {
                    entity.Property(d => d.Requirements)
                          .HasConversion(
                              req => JsonSerializer.Serialize(req, new JsonSerializerOptions()),
                              json => string.IsNullOrEmpty(json) ? new GameRequirements() : JsonSerializer.Deserialize<GameRequirements>(json, new JsonSerializerOptions())!)
                          .HasColumnType("json");
                });
            });

            // Налаштування таблиці Збережених карток
            modelBuilder.Entity<SavedCard>()
                .HasOne(c => c.User)
                .WithMany(u => u.SavedCards)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade); // При видаленні юзера видаляємо його картки

            // 3. Точність для інших полів
            modelBuilder.Entity<User>()
                .Property(u => u.WalletBalance).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<User>()
                .Property(u => u.Role)
                .HasConversion<string>();
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<Order>()
                .Property(o => o.TotalAmount).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Order>()
                .Property(o => o.PaymentMethod).HasMaxLength(32);
            modelBuilder.Entity<Order>()
                .HasMany(o => o.Items)
                .WithOne(oi => oi.Order)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Order>()
                .HasOne(o => o.ShippingDetail)
                .WithOne(sd => sd.Order)
                .HasForeignKey<ShippingDetail>(sd => sd.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<OrderItem>()
                .Property(oi => oi.PriceAtPurchase).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<OrderItem>()
                .Property(oi => oi.ProductTitle).HasMaxLength(200);
            modelBuilder.Entity<OrderItem>()
                .Property(oi => oi.ProductType).HasMaxLength(32);

            modelBuilder.Entity<ShippingDetail>(entity =>
            {
                entity.Property(sd => sd.Status).HasConversion<string>();
                entity.Property(sd => sd.RecipientName).HasMaxLength(150);
                entity.Property(sd => sd.RecipientPhone).HasMaxLength(40);
                entity.Property(sd => sd.City).HasMaxLength(100);
                entity.Property(sd => sd.PostOfficeAddress).HasMaxLength(250);
                entity.Property(sd => sd.ZipCode).HasMaxLength(20);
                entity.Property(sd => sd.TrackingNumber).HasMaxLength(64);
            });

            modelBuilder.Entity<User>()
                .Property(u => u.RecipientName).HasMaxLength(150);
            modelBuilder.Entity<User>()
                .Property(u => u.DeliveryCity).HasMaxLength(100);
            modelBuilder.Entity<User>()
                .Property(u => u.DeliveryPostOffice).HasMaxLength(250);
            modelBuilder.Entity<User>()
                .Property(u => u.DeliveryZipCode).HasMaxLength(20);
            modelBuilder.Entity<User>()
                .Property(u => u.DeliveryPhone).HasMaxLength(40);

            modelBuilder.Entity<Review>()
                .ToTable("Reviews", t => t.HasCheckConstraint("CK_Review_Rating", "Rating >= 1 AND Rating <= 5"));

            modelBuilder.Entity<User>()
                .Property(u => u.BanReason).HasMaxLength(500);
            modelBuilder.Entity<User>()
                .Property(u => u.MuteReason).HasMaxLength(500);

            // 4. Налаштування таблиці Скарг на відгуки
            modelBuilder.Entity<ReviewReport>(entity =>
            {
                entity.Property(rr => rr.Status)
                      .HasConversion<string>();

                entity.HasOne(rr => rr.Review)
                      .WithMany()
                      .HasForeignKey(rr => rr.ReviewId)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(rr => rr.ReporterUser)
                      .WithMany()
                      .HasForeignKey(rr => rr.ReporterUserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(rr => rr.ReportedUser)
                      .WithMany()
                      .HasForeignKey(rr => rr.ReportedUserId)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(rr => rr.ResolvedByUser)
                      .WithMany()
                      .HasForeignKey(rr => rr.ResolvedByUserId)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            // 5. Налаштування таблиць Підписок
            modelBuilder.Entity<SubscriptionCatalogGame>(entity =>
            {
                entity.HasKey(sc => new { sc.SubscriptionProductId, sc.IncludedGameId });

                entity.HasOne(sc => sc.SubscriptionProduct)
                      .WithMany(s => s.CatalogGames)
                      .HasForeignKey(sc => sc.SubscriptionProductId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(sc => sc.IncludedGame)
                      .WithMany()
                      .HasForeignKey(sc => sc.IncludedGameId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserSubscription>(entity =>
            {
                entity.Property(us => us.PaymentMethod).HasMaxLength(32);
                entity.Property(us => us.LastPaymentStatus).HasMaxLength(120);
            });

            // 6. Налаштування Порталу розробника та заявок
            modelBuilder.Entity<User>()
                .Property(u => u.DeveloperStudioName).HasMaxLength(120);

            modelBuilder.Entity<Game>(entity =>
            {
                entity.Property(g => g.Status)
                      .HasConversion<string>()
                      .HasMaxLength(32);
                entity.Property(g => g.DeveloperName).HasMaxLength(120);
                entity.Property(g => g.ModeratorFeedback).HasMaxLength(1500);
                entity.HasOne<User>()
                      .WithMany()
                      .HasForeignKey(g => g.DeveloperId)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<DeveloperApplication>(entity =>
            {
                entity.Property(a => a.Status)
                      .HasConversion<string>()
                      .HasMaxLength(32);
                entity.Property(a => a.StudioName).HasMaxLength(120);
                entity.Property(a => a.ContactInfo).HasMaxLength(200);
                entity.Property(a => a.PortfolioUrl).HasMaxLength(300);
                entity.Property(a => a.SampleGameInfo).HasMaxLength(300);
                entity.Property(a => a.Pitch).HasMaxLength(2000);
                entity.Property(a => a.AdminComment).HasMaxLength(1000);

                entity.HasOne(a => a.User)
                      .WithMany()
                      .HasForeignKey(a => a.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}