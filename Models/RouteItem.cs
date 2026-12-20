namespace kharkiv_weekend_routes_backend.Models
{
    public class RouteItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string District { get; set; } = string.Empty;
        public string Difficulty { get; set; } = "Easy";
        public int DurationMinutes { get; set; }
        public double DistanceKm { get; set; }
        public string? CoverImageUrl { get; set; }
        public int CreatedByUserId { get; set; }
        public List<FavoriteRoute> FavoriteRoutes { get; set; } = [];
    }
}
