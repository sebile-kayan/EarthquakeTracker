using EarthquakeTracker.Services;
using Hangfire;
namespace EarthquakeTracker.Jobs;

// Deprem çekme job'ı bitince çalışır.
// Eşiğin üstünde olup uyarısı olmayan depremler için uyarı açar.
public class CheckAlertsJob
{
	private readonly AlertService _alertService;
	private readonly LiveSummaryNotifier _summaryNotifier;
	private readonly ILogger<CheckAlertsJob> _logger;

	public CheckAlertsJob(AlertService alertService, LiveSummaryNotifier summaryNotifier, ILogger<CheckAlertsJob> logger)
	{
		_alertService = alertService;
		_summaryNotifier = summaryNotifier;
		_logger = logger;
	}

	[DisableConcurrentExecution(timeoutInSeconds: 120)]
	public async Task<int> RunAsync(CancellationToken cancellationToken)
	{
		_logger.LogInformation("Uyarı kontrol job'ı başladı.");

		var newAlerts = await _alertService.CreateMissingAlertsAsync(cancellationToken);

		// Okunmamış uyarı sayısı değiştiyse açık sayfalara hemen bildir
		if (newAlerts.Count > 0)
		{
			await _summaryNotifier.SendAsync(cancellationToken);
		}

		_logger.LogInformation("Uyarı kontrol job'ı bitti. {AlertCount} yeni uyarı oluşturuldu.", newAlerts.Count);

		return newAlerts.Count;
	}
}