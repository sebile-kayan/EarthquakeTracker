using EarthquakeTracker.Helpers;
using EarthquakeTracker.Jobs;
using EarthquakeTracker.Models;
using EarthquakeTracker.Services;
using Hangfire;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EarthquakeTracker.Controllers;

public class SubscribersController : Controller
{
	private readonly SubscriberService _subscriberService;
	private readonly IBackgroundJobClient _backgroundJobClient;

	public SubscribersController(SubscriberService subscriberService, IBackgroundJobClient backgroundJobClient)
	{
		_subscriberService = subscriberService;
		_backgroundJobClient = backgroundJobClient;
	}

	// GET /Subscribers/Create  → formu gösterir
	public IActionResult Create()
	{
		return View(new SubscribeViewModel());
	}


	// POST /Subscribers/Create  → formu kaydeder, onay mailini arka planda gönderir
	[HttpPost]
	[ValidateAntiForgeryToken]
	[EnableRateLimiting("subscribe")]
	public async Task<IActionResult> Create(SubscribeViewModel model, CancellationToken cancellationToken)
	{
		// Listede olmayan bir il gönderilmişse reddet (form elle bozulmuş olabilir)
		if (!string.IsNullOrEmpty(model.Province) && !TurkishProvinces.All.Contains(model.Province))
		{
			ModelState.AddModelError(nameof(model.Province), "Geçersiz il seçimi.");
		}

		if (!ModelState.IsValid)
		{
			return View(model);
		}

		var (result, subscriberId) = await _subscriberService.SubscribeAsync(model, cancellationToken);

		// Onay maili sadece yeni kayıt ya da mail hakkı olan kayıt için gönderilir.
		// Zaten onaylı abonelere ya da limiti dolanlara gönderilmez.
		if ((result is SubscribeResult.Created or SubscribeResult.PendingConfirmation) && subscriberId > 0)
		{
			_backgroundJobClient.Enqueue<SendConfirmationEmailJob>(
				job => job.RunAsync(subscriberId, CancellationToken.None));
		}

		// Sonuç ne olursa olsun herkese aynı mesaj gösterilir, böylece bir adresin kayıtlı olup olmadığı dışarıdan anlaşılmaz
		TempData[TempDataKeys.Success] =
			"Kaydınız alındı. Onay linki e-posta adresinize gönderildi; birkaç dakika içinde gelmezse spam klasörünüze bakın, " +
			"hâlâ gelmediyse 10 dakika sonra tekrar deneyin.";

		return RedirectToAction(nameof(Create));
	}

	// GET /Subscribers/Confirm?token=...  → maildeki onay linki
	public async Task<IActionResult> Confirm(Guid token, CancellationToken cancellationToken)
	{
		var confirmed = await _subscriberService.ConfirmAsync(token, cancellationToken);

		if (confirmed)
		{
			TempData[TempDataKeys.Success] = "Aboneliğiniz onaylandı. Artık depremlerde size e-posta göndereceğiz.";
		}
		else
		{
			TempData[TempDataKeys.Error] = "Onay linki geçersiz.";
		}

		return RedirectToAction("Index", "Earthquakes");
	}

	// GET /Subscribers/Unsubscribe?token=...  → sadece "emin misin" sayfası gösterir, silmez
	// (Mail tarayıcıları linkleri kendiliğinden açabilir, GET ile silseydik kişi farkında olmadan çıkarılırdı)
	public IActionResult Unsubscribe(Guid token)
	{
		return View(token);
	}

	// POST /Subscribers/Unsubscribe  → asıl silme burada
	[HttpPost]
	[ActionName("Unsubscribe")]
	[ValidateAntiForgeryToken]
	public async Task<IActionResult> UnsubscribeConfirmed(Guid token, CancellationToken cancellationToken)
	{
		var removed = await _subscriberService.UnsubscribeAsync(token, cancellationToken);

		if (removed)
		{
			TempData[TempDataKeys.Success] = "Abonelikten çıktınız, artık e-posta göndermeyeceğiz.";
		}
		else
		{
			TempData[TempDataKeys.Error] = "Bu link geçersiz ya da abonelik zaten silinmiş.";
		}

		return RedirectToAction("Index", "Earthquakes");
	}
}
