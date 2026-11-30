using EarthquakeTracker.Entities;
using EarthquakeTracker.Exceptions;
using EarthquakeTracker.Helpers;
using EarthquakeTracker.Jobs;
using EarthquakeTracker.Models;
using EarthquakeTracker.Models.Common;
using EarthquakeTracker.Services;
using Hangfire;
using Microsoft.AspNetCore.Mvc;

namespace EarthquakeTracker.Controllers;

public class EarthquakesController : Controller
{
	private readonly AfadClient _afadClient;
	private readonly EarthquakeService _earthquakeService;
	private readonly IBackgroundJobClient _backgroundJobClient;

	public EarthquakesController(
		AfadClient afadClient,
		EarthquakeService earthquakeService,
		IBackgroundJobClient backgroundJobClient)
	{
		_afadClient = afadClient;
		_earthquakeService = earthquakeService;
		_backgroundJobClient = backgroundJobClient;
	}
	// GET /Earthquakes?MinMagnitude=2.7&MaxDepth=10&page=2    DB'deki kayıtları filtreleyerek getirir, AFAD'a gitmez
	public async Task<IActionResult> Index([FromQuery] EarthquakeFilter filter, int page = 1, CancellationToken cancellationToken = default)
	{
		var model = await _earthquakeService.GetEarthquakesAsync(filter, page, cancellationToken);
		return View(model);
	}

	// GET /Earthquakes/Details/5    DB'deki depremlerin detayları
	public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
	{
		var earthquake = await _earthquakeService.GetByIdAsync(id, cancellationToken);

		if (earthquake == null)
		{
			return NotFound();
		}

		return View(earthquake);
	}

	// GET /Earthquakes/Live?page=2
	// DB'ye bakmadan direkt AFAD'daki son verileri gösterir. AfadClient çeker, AfadMapper bizim modele çevirir.
	public async Task<IActionResult> Live(int page = 1, CancellationToken cancellationToken = default)
	{
		try
		{
			var afadEvents = await _afadClient.FetchLatestAsync(cancellationToken);

			var result = afadEvents
				.Select(AfadMapper.ToEarthquake)
				.OfType<Earthquake>()
				.ToPagedResult(page);

			return View(result);
		}
		catch (ExternalServiceException ex)
		{
			TempData[TempDataKeys.Error] = ex.Message;
			return View(PagedResult<Earthquake>.Empty());
		}
	}

	// POST/Earthquakes/Sync    Yeni deprem ise depremi afaddan çeker ve AFAD’dan alıp DB’ye yazabilmemizi sağlar
	// Deprem çekme işini Hangfire kuyruğuna atar ve hemen döner. Şimdi güncelle butonu ile tetikleniyor. Job otomatik bu işlemi yapıyor bu da manuel hali
	[HttpPost]
	[ValidateAntiForgeryToken]
	public IActionResult Sync()
	{
		var jobId = _backgroundJobClient.Enqueue<FetchEarthquakesJob>(
		job => job.RunAsync(null, CancellationToken.None));

		TempData[TempDataKeys.Success] =
			$"Güncelleme başlatıldı (Job #{jobId}). Birkaç saniye sonra sayfayı yenileyin.";

		return RedirectToAction(nameof(Index));
	}
}