using Microsoft.AspNetCore.Mvc;

namespace EarthquakeTracker.Controllers
{
	public class HomeController : Controller
	{
		// GET /Home/About    Veri kaynağı, sorumluluk reddi ve gizlilik bilgisi
		public IActionResult About()
		{
			return View();
		}

		public IActionResult Error()
		{
			return View();
		}
	}
}
