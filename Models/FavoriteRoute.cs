namespace kharkiv_weekend_routes_backend.Models
{
    public class FavoriteRoute
    {
        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public int RouteId { get; set; }
        public RouteItem Route { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
