using EarthquakeTracker.Helpers;
using EarthquakeTracker.Hubs;
using EarthquakeTracker.Models;
using EarthquakeTracker.Options;
using EarthquakeTracker.Services;
using Hangfire;
using Hangfire.Server;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace EarthquakeTracker.Jobs;

// AFAD'dan depremleri çekip yenileri kaydeden, değişenleri güncelleyen arka plan job'ı. "Ne zaman" değil "ne yapılacak" sorusunun cevabı. Hangfire: "Ne zaman ve hangi thread'de" sorusunu çözer
// Kim çağırırsa çağırsın (buton, zamanlayıcı) aynı iş yapılır.
// Yeni ya da güncellenen deprem varsa açık tarayıcılara SignalR ile haber verir, bitince arkasından CheckAlertsJob çalışır.
public class FetchEarthquakesJob
{
	private readonly EarthquakeService _earthquakeService;
	private readonly IBackgroundJobClient _backgroundJobClient;
	private readonly IHubContext<EarthquakeHub> _hubContext;
	private readonly AlertOptions _alertOptions;
	private readonly LiveSummaryNotifier _summaryNotifier;
	private readonly ILogger<FetchEarthquakesJob> _logger;

	public FetchEarthquakesJob(
		EarthquakeService earthquakeService,
		IBackgroundJobClient backgroundJobClient,
		IHubContext<EarthquakeHub> hubContext,
		IOptions<AlertOptions> alertOptions,
		LiveSummaryNotifier summaryNotifier,
		ILogger<FetchEarthquakesJob> logger)
	{
		_earthquakeService = earthquakeService;
		_backgroundJobClient = backgroundJobClient;
		_hubContext = hubContext;
		_alertOptions = alertOptions.Value;
		_summaryNotifier = summaryNotifier;
		_logger = logger;
	}

	[DisableConcurrentExecution(timeoutInSeconds: 120)] //Jobun çakışmasını engeller buton ile dakikalık job aynı anda aynı veri eklemesin diye
	public async Task<int> RunAsync(PerformContext? context, CancellationToken cancellationToken)
	{
		_logger.LogInformation("Deprem çekme job'ı başladı.");

		var (added, updated) = await _earthquakeService.SyncEarthquakesAsync(cancellationToken);

		// Sunucudaki mesaj adları tarayıcıdaki dinleyicilerle aynı olmalı (Index.cshtml)
		await NotifyBrowsersAsync("NewEarthquakes", added, cancellationToken);
		await NotifyBrowsersAsync("UpdatedEarthquakes", updated, cancellationToken);

		// Yeni deprem olmasa da gönderilir: silinen ya da 24 saati dolan kayıtlar sayaçlara yansısın
		await _summaryNotifier.SendAsync(cancellationToken);

		// Bu job başarıyla bitince uyarı kontrolü çalışsın
		if (context != null)
		{
			_backgroundJobClient.ContinueJobWith<CheckAlertsJob>(
				context.BackgroundJob.Id,
				job => job.RunAsync(CancellationToken.None));

			_backgroundJobClient.ContinueJobWith<NotifySubscribersJob>(
				context.BackgroundJob.Id,
				job => job.RunAsync(CancellationToken.None));
		}

		_logger.LogInformation("Deprem çekme job'ı bitti. {NewCount} yeni, {UpdatedCount} güncellenen deprem.", added.Count, updated.Count);

		return added.Count;
	}

	// Depremleri verilen mesaj adıyla açık olan bütün tarayıcılara gönderir.
	// Veri zaten kaydedildiği için gönderim hata verirse job'ı başarısız saymayız.
	private async Task NotifyBrowsersAsync(string messageName, List<Entities.Earthquake> earthquakes, CancellationToken cancellationToken)
	{
		if (earthquakes.Count == 0)
		{
			return;
		}

		var messages = earthquakes
			.OrderBy(e => e.OccurredAtUtc)
			.Select(e => new NewEarthquakeMessage(
				e.Id,
				e.OccurredAtUtc.ToTurkeyTime().ToString("dd.MM.yyyy HH:mm"),
				e.Place,
				e.Magnitude.ToString("0.0"),
				MagnitudeHelper.BadgeClass(e.Magnitude),
				e.DepthKm.ToString("0.0"),
				e.Magnitude >= _alertOptions.MinMagnitude,
				e.ExternalId))
			.ToList();

		try
		{
			//Clients.All: Bağlı olan herkese gider.
			await _hubContext.Clients.All.SendAsync(messageName, messages, cancellationToken);
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "SignalR ile {MessageName} mesajı tarayıcılara gönderilemedi.", messageName);
		}
	}
}