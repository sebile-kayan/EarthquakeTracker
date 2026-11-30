using EarthquakeTracker.Hubs;
using EarthquakeTracker.Models;
using Microsoft.AspNetCore.SignalR;

namespace EarthquakeTracker.Services;

// Özet kartlarının güncel değerlerini veritabanından okuyup açık tarayıcılara gönderir.
public class LiveSummaryNotifier
{
	private readonly EarthquakeService _earthquakeService;
	private readonly IHubContext<EarthquakeHub> _hubContext;
	private readonly ILogger<LiveSummaryNotifier> _logger;

	public LiveSummaryNotifier(
		EarthquakeService earthquakeService,
		IHubContext<EarthquakeHub> hubContext,
		ILogger<LiveSummaryNotifier> logger)
	{
		_earthquakeService = earthquakeService;
		_hubContext = hubContext;
		_logger = logger;
	}

	// Gönderim hata verirse çağıran job başarısız sayılmaz
	public async Task SendAsync(CancellationToken cancellationToken)
	{
		try
		{
			var summary = await _earthquakeService.GetSummaryAsync(cancellationToken);

			var message = new SummaryMessage(
				summary.Last24HoursCount,
				summary.Last24HoursMaxMagnitude?.ToString("0.0") ?? "-",
				summary.Last24HoursMaxPlace ?? "kayıt yok",
				summary.UnreadAlertCount,
				summary.TotalCount);

			await _hubContext.Clients.All.SendAsync("SummaryUpdated", message, cancellationToken);
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Özet bilgisi tarayıcılara gönderilemedi.");
		}
	}
}
