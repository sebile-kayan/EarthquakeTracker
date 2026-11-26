using EarthquakeTracker.Data;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace EarthquakeTracker.Jobs;

// Bildirilmemiş depremleri bulur, hangi aboneye hangi depremin uyduğunu belirler, her abone için bir mail job'ı kuyruğa atar.
public class NotifySubscribersJob
{
	// Bundan eski depremler için mail atılmaz (uygulama uzun süre kapalı kaldıysa mail yağmasın)
	private static readonly TimeSpan MaxAge = TimeSpan.FromHours(3);

	private readonly AppDbContext _db;
	private readonly IBackgroundJobClient _backgroundJobClient;
	private readonly ILogger<NotifySubscribersJob> _logger;

	public NotifySubscribersJob(AppDbContext db, IBackgroundJobClient backgroundJobClient, ILogger<NotifySubscribersJob> logger)
	{
		_db = db;
		_backgroundJobClient = backgroundJobClient;
		_logger = logger;
	}

	// Aynı anda iki kez çalışmasın, yoksa aynı depremleri iki kez işler
	[DisableConcurrentExecution(timeoutInSeconds: 120)]
	public async Task<int> RunAsync(CancellationToken cancellationToken)
	{
		// 1. Henüz işlenmemiş depremler
		var pending = await _db.Earthquakes
			.AsNoTracking()
			.Where(e => e.NotifiedAtUtc == null)
			.OrderBy(e => e.OccurredAtUtc)
			.ToListAsync(cancellationToken);

		if (pending.Count == 0)
		{
			return 0;
		}

		// 2. Önce "işlendi" diye işaretle (mail gitmese bile tekrar işlenmesin)
		var now = DateTime.UtcNow;
		var pendingIds = pending.Select(e => e.Id).ToList();

		await _db.Earthquakes
			.Where(e => pendingIds.Contains(e.Id) && e.NotifiedAtUtc == null)
			.ExecuteUpdateAsync(s => s.SetProperty(e => e.NotifiedAtUtc, now), cancellationToken);

		// 3. Sadece yeni depremler mail konusu olur
		var fresh = pending.Where(e => e.OccurredAtUtc >= now - MaxAge).ToList();

		if (fresh.Count == 0)
		{
			return 0;
		}

		var subscribers = await _db.Subscribers
			.AsNoTracking()
			.Where(s => s.IsConfirmed)
			.ToListAsync(cancellationToken);

		var turkish = CultureInfo.GetCultureInfo("tr-TR");
		var mailCount = 0;

		// 4. Her aboneye uyan depremleri bul, varsa mail job'ı kuyruğa at
		foreach (var subscriber in subscribers)
		{
			var matchingIds = fresh
				.Where(e => e.Magnitude >= subscriber.MinMagnitude
					&& (subscriber.Province == null
						|| (e.Province != null
							&& string.Compare(e.Province, subscriber.Province, turkish, CompareOptions.IgnoreCase) == 0)))
				.Select(e => e.Id)
				.ToList();

			if (matchingIds.Count == 0)
			{
				continue;
			}

			// Döngü değişkenini kopyala: Hangfire ifadeyi hemen değerlendirir ama yine de güvenli olsun
			var subscriberId = subscriber.Id;

			_backgroundJobClient.Enqueue<SendEarthquakeEmailJob>(
				job => job.RunAsync(subscriberId, matchingIds, CancellationToken.None));

			mailCount++;
		}

		_logger.LogInformation(
			"{PendingCount} deprem işlendi, {FreshCount} tanesi yeni, {MailCount} aboneye mail kuyruğa atıldı.",
			pending.Count, fresh.Count, mailCount);

		return mailCount;
	}
}