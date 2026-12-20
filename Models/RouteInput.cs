using System.ComponentModel.DataAnnotations;
namespace kharkiv_weekend_routes_backend.Models
{
    public class RouteInput
    {
        [Required, StringLength(150, MinimumLength = 3)]
        public string Title { get; set; } = null!;

        [Required, StringLength(300)]
        public string Summary { get; set; } = null!;
        [Required, StringLength(5000)]
        public string Description { get; set; } = null!;

        [Required, StringLength(100)]
        public string District { get; set; } = null!;

        [Required, RegularExpression("Easy|Medium|Hard", ErrorMessage = "Difficulty must be 'Easy', 'Medium', or 'Hard'.")]
        public string Difficulty { get; set; } = "Easy";

        [Range(1, 1440, ErrorMessage = "Duration must be between 1 and 1440 minutes.")]
        public int DurationMinutes  { get; set; }

        [Range(0.1, 500)]
        public double DistanceKm { get; set; }

        [Url, StringLength(500)]
        public string? CoverImageUrl { get; set; }
    }
}
