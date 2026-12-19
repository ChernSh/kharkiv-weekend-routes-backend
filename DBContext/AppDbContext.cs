using kharkiv_weekend_routes_backend.Models;
using Microsoft.EntityFrameworkCore;

namespace kharkiv_weekend_routes_backend.DBContext
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users => Set<User>();
        public DbSet<RouteItem> Routes => Set<RouteItem>();
        public DbSet<FavoriteRoute> FavoriteRoutes => Set<FavoriteRoute>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<FavoriteRoute>()
                .HasKey(fr => new { fr.UserId, fr.RouteId });

            modelBuilder.Entity<FavoriteRoute>()
                .HasOne(fr => fr.User)
                .WithMany()
                .HasForeignKey(fr => fr.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FavoriteRoute>()
                .HasOne(fr => fr.Route)
                .WithMany(r => r.FavoriteRoutes)
                .HasForeignKey(fr => fr.RouteId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
