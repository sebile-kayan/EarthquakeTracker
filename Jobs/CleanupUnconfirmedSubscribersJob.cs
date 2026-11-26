using EarthquakeTracker.Options;
using EarthquakeTracker.Services;
using Hangfire;
using Microsoft.Extensions.Options;

namespace EarthquakeTracker.Jobs;

// Onay linkine tıklamamış (sahte ya da yarım kalmış) abonelikleri temizleyen gece job'ı. İşi SubscriberService yapar.
public class CleanupUnconfirmedSubscribersJob
{
	private readonly SubscriberService _subscriberService;
	private readonly JobOptions _options;
	private readonly ILogger<CleanupUnconfirmedSubscribersJob> _logger;

	public CleanupUnconfirmedSubscribersJob(
		SubscriberService subscriberService,
		IOptions<JobOptions> options,
		ILogger<CleanupUnconfirmedSubscribersJob> logger)
	{
		_subscriberService = subscriberService;
		_options = options.Value;
		_logger = logger;
	}

	[DisableConcurrentExecution(timeoutInSeconds: 300)]
	public async Task<int> RunAsync(CancellationToken cancellationToken)
	{
		_logger.LogInformation("Onaysız abonelik temizliği başladı.");

		var deletedCount = await _subscriberService.DeleteUnconfirmedOlderThanAsync(
			_options.UnconfirmedRetentionDays, cancellationToken);

		_logger.LogInformation("Onaysız abonelik temizliği bitti. {DeletedCount} kayıt silindi.", deletedCount);

		return deletedCount;
	}
}