using kharkiv_weekend_routes_backend.DBContext;
using kharkiv_weekend_routes_backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace kharkiv_weekend_routes_backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RoutesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public RoutesController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<object> GetAll(
            [FromQuery] string? difficulty,
            [FromQuery] int? minDuration,
            [FromQuery] int? maxDuration,
            [FromQuery] string? search)
        {
            IQueryable<RouteItem> query = _context.Routes;

            if (!string.IsNullOrWhiteSpace(difficulty))
            {
                string diff = difficulty.Trim().ToLower();
                query = query.Where(r => r.Difficulty.ToLower() == diff);
            }

            if (minDuration.HasValue)
            {
                query = query.Where(r => r.DurationMinutes >= minDuration.Value);
            }

            if (maxDuration.HasValue)
            {
                query = query.Where(r => r.DurationMinutes <= maxDuration.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string term = search.Trim().ToLower();
                query = query.Where(r =>
                    r.Title.ToLower().Contains(term) ||
                    r.District.ToLower().Contains(term) ||
                    r.Summary.ToLower().Contains(term));
            }

            int? userId = TryGetUserId();
            HashSet<int> favoriteIds = userId.HasValue
                ? (await _context.FavoriteRoutes
                    .Where(f => f.UserId == userId.Value)
                    .Select(f => f.RouteId)
                    .ToListAsync())
                    .ToHashSet()
                : [];

            List<RouteItem> items = await query.OrderBy(r => r.Id).ToListAsync();

            return items.Select(r => new
            {
                r.Id,
                r.Title,
                r.Summary,
                r.District,
                r.Difficulty,
                r.DurationMinutes,
                r.DistanceKm,
                r.CoverImageUrl,
                isFavorite = favoriteIds.Contains(r.Id)
            });
        }

        [HttpGet("{id:int}")]
        public async Task<object> GetById(int id)
        {
            RouteItem? route = await _context.Routes
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id);

            if (route is null)
            {
                throw new KeyNotFoundException("Route not found.");
            }

            int? userId = TryGetUserId();
            bool isFavorite = userId.HasValue && await _context.FavoriteRoutes.AnyAsync(f => f.UserId == userId.Value && f.RouteId == id);

            return new
            {
                route.Id,
                route.Title,
                route.Summary,
                route.Description,
                route.District,
                route.Difficulty,
                route.DurationMinutes,
                route.DistanceKm,
                route.CoverImageUrl,
                isFavorite
            };
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult>Create(RouteInput model)
        {
            RouteItem route = new() { CreatedByUserId = GetRequiredUserId() };
            ApplyInput(route, model);
            _context.Routes.Add(route);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetById), new { id = route.Id }, new { route.Id });

        }

        [Authorize]
        [HttpPut("{id:int}")]
        public async Task <IActionResult> Update(int id, RouteInput model)
        {
            RouteItem? route = await _context.Routes.FirstOrDefaultAsync(r => r.Id == id);
            if (route is null)
            {
                throw new KeyNotFoundException("Route not found.");
            }
            if (!CanModify(route))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = "You are not authorized to modify this route." });
            }
            ApplyInput(route, model);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            RouteItem? route = await _context.Routes.FirstOrDefaultAsync(r => r.Id == id);
            if (route is null)
            {
                throw new KeyNotFoundException("Route not found.");
            }
            if (!CanModify(route))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = "You are not authorized to modify this route." });
            }
            _context.Routes.Remove(route);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize]
        [HttpGet("favorites")]
        public async Task<object> GetFavorites()
        {
            int userId = GetRequiredUserId();

            List<object> favorites = await _context.FavoriteRoutes
                .Where(f => f.UserId == userId)
                .OrderByDescending(f => f.CreatedAt)
                .Select(f => (object)new
                {
                    f.Route.Id,
                    f.Route.Title,
                    f.Route.Summary,
                    f.Route.District,
                    f.Route.Difficulty,
                    f.Route.DurationMinutes,
                    f.Route.DistanceKm,
                    f.Route.CoverImageUrl,
                    f.CreatedAt
                })
                .ToListAsync();

            return favorites;
        }

        [Authorize]
        [HttpPost("{id:int}/favorite")]
        public async Task<object> AddFavorite(int id)
        {
            int userId = GetRequiredUserId();

            bool routeExists = await _context.Routes.AnyAsync(r => r.Id == id);
            if (!routeExists)
            {
                throw new KeyNotFoundException("Route not found.");
            }

            bool alreadyExists = await _context.FavoriteRoutes.AnyAsync(f => f.UserId == userId && f.RouteId == id);

            if (!alreadyExists)
            {
                _context.FavoriteRoutes.Add(new FavoriteRoute
                {
                    UserId = userId,
                    RouteId = id,
                    CreatedAt = DateTime.UtcNow
                });
                await _context.SaveChangesAsync();
            }

            return new { routeId = id, isFavorite = true };
        }

        [Authorize]
        [HttpDelete("{id:int}/favorite")]
        public async Task<object> RemoveFavorite(int id)
        {
            int userId = GetRequiredUserId();

            FavoriteRoute? favorite = await _context.FavoriteRoutes
                .FirstOrDefaultAsync(f => f.UserId == userId && f.RouteId == id);

            if (favorite is not null)
            {
                _context.FavoriteRoutes.Remove(favorite);
                await _context.SaveChangesAsync();
            }

            return new { routeId = id, isFavorite = false };
        }

        private int? TryGetUserId()
        {
            string? value = User.FindFirst("sub")?.Value;
            return int.TryParse(value, out int id) ? id : null;
        }
        private bool IsAdmin() => User.FindFirst("role")?.Value == "Admin";
        private bool CanModify(RouteItem route) => IsAdmin() || route.CreatedByUserId == GetRequiredUserId();

        private static void ApplyInput(RouteItem route, RouteInput model)
        {
            route.Title = model.Title.Trim();
            route.Summary = model.Summary.Trim();
            route.Description = model.Description.Trim();
            route.District = model.District.Trim();
            route.Difficulty = model.Difficulty;
            route.DurationMinutes = model.DurationMinutes;
            route.DistanceKm = model.DistanceKm;
            route.CoverImageUrl = string.IsNullOrWhiteSpace(model.CoverImageUrl) ? null : model.CoverImageUrl.Trim();
        }

        private int GetRequiredUserId()
        {
            return TryGetUserId() ?? throw new UnauthorizedAccessException("User id is missing.");
        }
    }
}
