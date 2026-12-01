using EarthquakeTracker.Helpers;
using EarthquakeTracker.Services;
using Microsoft.AspNetCore.Mvc;

namespace EarthquakeTracker.Controllers;

public class AlertsController : Controller
{
	private readonly AlertService _alertService;
	public AlertsController(AlertService alertService)
	{
		_alertService = alertService;
	}

	// GET /Alerts?onlyUnread=true&page=2
	public async Task<IActionResult> Index(bool onlyUnread = false, int page = 1, CancellationToken cancellationToken = default)
	{
		var readAlerts = ReadAlerts.FromRequest(Request);

		var result = await _alertService.GetAlertsAsync(readAlerts, onlyUnread, page, cancellationToken);

		ViewData["OnlyUnread"] = onlyUnread;

		return View(result);
	}

	// POST /Alerts/MarkAsRead/5    Yalnızca bu ziyaretçinin çerezini günceller, veritabanı değişmez
	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> MarkAsRead(int id, string? returnUrl, CancellationToken cancellationToken)
	{
		if (!await _alertService.ExistsAsync(id, cancellationToken))
		{
			return NotFound();
		}

		var readAlerts = ReadAlerts.FromRequest(Request);
		readAlerts.Mark(id);
		readAlerts.Save(Response);

		return RedirectBack(returnUrl);
	}

	// POST /Alerts/MarkAllAsRead    Yalnızca bu ziyaretçi için
	[HttpPost]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> MarkAllAsRead(string? returnUrl, CancellationToken cancellationToken)
	{
		var readAlerts = ReadAlerts.FromRequest(Request);
		readAlerts.MarkAll(await _alertService.GetLatestIdAsync(cancellationToken));
		readAlerts.Save(Response);

		TempData[TempDataKeys.Success] = "Bütün uyarılar okundu olarak işaretlendi.";

		return RedirectBack(returnUrl);
	}

	// İşlemden sonra kullanıcıyı geldiği sayfaya (filtre ve sayfa numarasıyla) geri gönderir
	private IActionResult RedirectBack(string? returnUrl)
	{
		if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
		{
			return LocalRedirect(returnUrl);
		}

		return RedirectToAction(nameof(Index));
	}
}