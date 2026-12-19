using Microsoft.AspNetCore.Mvc;

namespace kharkiv_weekend_routes_backend.Controllers
{
    public class AccountController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
