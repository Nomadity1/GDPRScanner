using Microsoft.AspNetCore.Mvc;

namespace GDPRScanner.Api.Controllers
{
    public class ScanController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
