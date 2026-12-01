using EarthquakeTracker.Data;
using EarthquakeTracker.Entities;
using EarthquakeTracker.Helpers;
using EarthquakeTracker.Models.Common;
using EarthquakeTracker.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EarthquakeTracker.Services;

public class AlertService
{
	private const int MaxMessageLength = 250;

	private readonly AppDbContext _db;
	private readonly AlertOptions _options;
	private readonly ILogger<AlertService> _logger;

	public AlertService(AppDbContext db, IOptions<AlertOptions> options, ILogger<AlertService> logger)
	{
		_db = db;
		_options = options.Value;
		_logger = logger;
	}

	// Eşiğin üstünde olup henüz uyarısı olmayan bütün depremler için uyarı açar.
	// Oluşturulan uyarıları geri döner (bildirim göndermek için 12.5'te kullanılacak).
	public async Task<List<Alert>> CreateMissingAlertsAsync(CancellationToken cancellationToken = default)
	{
		// 1. Uyarısı olmayan güçlü depremleri bul
		var earthquakesWithoutAlert = await _db.Earthquakes
			.Where(e => e.Magnitude >= _options.MinMagnitude && e.Alert == null)
			.OrderBy(e => e.OccurredAtUtc)
			.ToListAsync(cancellationToken);

		if (earthquakesWithoutAlert.Count == 0)
		{
			return new List<Alert>();
		}

		// 2. Her biri için bir uyarı oluştur
		var now = DateTime.UtcNow;

		var newAlerts = earthquakesWithoutAlert
			.Select(earthquake => new Alert
			{
				Earthquake = earthquake,
				Message = BuildMessage(earthquake),
				CreatedAtUtc = now
			})
			.ToList();

		// 3. Kaydet
		try
		{
			_db.Alerts.AddRange(newAlerts);
			await _db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
		{
			_logger.LogWarning(ex, "Uyarılar başka bir işlem tarafından zaten oluşturulmuş, atlandı.");
			return new List<Alert>();
		}

		_logger.LogInformation("{AlertCount} yeni uyarı oluşturuldu.", newAlerts.Count);

		return newAlerts;
	}


	// Uyarıları listeler: bu ziyaretçinin okumadıkları üstte, sonra en yeni deprem üstte
	public async Task<PagedResult<Alert>> GetAlertsAsync(ReadAlerts readAlerts, bool onlyUnread, int page, CancellationToken cancellationToken = default)
	{
		var upToId = readAlerts.UpToId;
		var readIds = readAlerts.Ids;

		IQueryable<Alert> query = _db.Alerts
			.AsNoTracking()
			.Include(a => a.Earthquake);

		if (onlyUnread)
		{
			query = query.Where(a => a.Id > upToId && !readIds.Contains(a.Id));
		}

		return await query
			.OrderBy(a => a.Id <= upToId || readIds.Contains(a.Id))
			.ThenByDescending(a => a.Earthquake.OccurredAtUtc)
			.ToPagedResultAsync(page, cancellationToken: cancellationToken);
	}

	public async Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
	{
		return await _db.Alerts.AnyAsync(a => a.Id == id, cancellationToken);
	}

	// En son açılan uyarının id'si (hiç uyarı yoksa 0)
	public async Task<int> GetLatestIdAsync(CancellationToken cancellationToken = default)
	{
		return await _db.Alerts.MaxAsync(a => (int?)a.Id, cancellationToken) ?? 0;
	}


	// Deprem güncellenince EarthquakeService de aynı metni kullanır
	public static string BuildMessage(Earthquake earthquake)
	{
		var message = $"{earthquake.Magnitude:0.0} büyüklüğünde deprem: {earthquake.Place}";

		return message.Length > MaxMessageLength
			? message[..MaxMessageLength]
			: message;
	}
}