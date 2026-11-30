using EarthquakeTracker.Data;
using EarthquakeTracker.Entities;
using EarthquakeTracker.Helpers;
using EarthquakeTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace EarthquakeTracker.Services;

public class EarthquakeService
{
	private readonly AppDbContext _db;
	private readonly AfadClient _afadClient;
	private readonly ILogger<EarthquakeService> _logger;

	public EarthquakeService(AppDbContext db, AfadClient afadClient, ILogger<EarthquakeService> logger)
	{
		_db = db;
		_afadClient = afadClient;
		_logger = logger;
	}

	// AFAD'dan çeker, sadece yeni olanları kaydeder, kaydettiği yeni depremleri döner
	public async Task<List<Earthquake>> SaveNewEarthquakesAsync(CancellationToken cancellationToken = default)
	{
		// 1. AFAD'dan çekme işlemi.(AfadClient çekilen veriyi AfadEvent'e doldurur AfadClient.cs'te)
		var afadEvents = await _afadClient.FetchLatestAsync(cancellationToken);

		// 2.AfadMapper ile çekilen veriyi Earthquake'e çevir. Mapper okuyamadığı (bozuk) kayıt için null döner, OfType<> null'ları eler
		var incomingEarthquakes = afadEvents
			.Select(AfadMapper.ToEarthquake)
			.OfType<Earthquake>()
			.DistinctBy(e => e.ExternalId)   // aynı id iki kez gelirse biri kalsın
			.ToList();

		if (incomingEarthquakes.Count == 0)
		{
			return new List<Earthquake>();
		}

		// 3. Gelenlerden hangileri zaten DB'de var?
		var incomingIds = incomingEarthquakes
			.Select(e => e.ExternalId)
			.ToList();

		var existingIds = (await _db.Earthquakes
			.Where(e => incomingIds.Contains(e.ExternalId))
			.Select(e => e.ExternalId)
			.ToListAsync(cancellationToken))
			.ToHashSet();

		// 4. Sadece yeni olanları ayır
		var newEarthquakes = incomingEarthquakes
			.Where(e => !existingIds.Contains(e.ExternalId))
			.ToList();

		// 5. Kaydet
		_db.Earthquakes.AddRange(newEarthquakes);
		await _db.SaveChangesAsync(cancellationToken);

		_logger.LogInformation(
		"AFAD'dan {IncomingCount} deprem geldi, {NewCount} tanesi yeni kaydedildi.",
		incomingEarthquakes.Count, newEarthquakes.Count);

		return newEarthquakes;
	}

	// Ekranda değerler tek ondalıkla gösteriliyor. Gerçek değer 7.04 ise ekranda 7.0 görünür;
	// "en çok 7.0" filtresi onu da bulsun diye yarım basamak pay bırakıyoruz.
	private const double DisplayTolerance = 0.05;

	//Filtreli ve sayfalandırmalı olarak depremleri getirir.
	public async Task<EarthquakeListViewModel> GetEarthquakesAsync(EarthquakeFilter filter, int page, CancellationToken cancellationToken = default)
	{
		var result = await ApplyFilter(_db.Earthquakes.AsNoTracking(), filter)
			.OrderByDescending(e => e.OccurredAtUtc)
			.ToPagedResultAsync(page, cancellationToken: cancellationToken);

		return new EarthquakeListViewModel
		{
			Result = result,
			Filter = filter,
			Summary = await GetSummaryAsync(cancellationToken)
		};
	}

	// Sadece dolu olan filtreleri sorguya ekler, hepsi birlikte (VE) uygulanır
	private static IQueryable<Earthquake> ApplyFilter(IQueryable<Earthquake> query, EarthquakeFilter filter)
	{
		if (filter.RangeSpan is { } span)
		{
			var since = DateTime.UtcNow - span;
			query = query.Where(e => e.OccurredAtUtc >= since);
		}

		if (filter.IsCustomRange && filter.From.HasValue)
		{
			var fromUtc = filter.From.Value.ToUtcFromTurkeyTime();
			query = query.Where(e => e.OccurredAtUtc >= fromUtc);
		}

		if (filter.IsCustomRange && filter.To.HasValue)
		{
			// Seçilen dakikanın tamamı dahil olsun
			var toUtc = filter.To.Value.ToUtcFromTurkeyTime().AddMinutes(1);
			query = query.Where(e => e.OccurredAtUtc < toUtc);
		}

		if (!string.IsNullOrWhiteSpace(filter.Province))
		{
			// AFAD yer adı "İlçe (İl)" biçiminde; Province boş olan eski kayıtlar parantezden bulunur
			var province = filter.Province;
			var inParentheses = $"({province})";
			query = query.Where(e => e.Province == province || e.Place.Contains(inParentheses));
		}

		if (!string.IsNullOrWhiteSpace(filter.Place))
		{
			var place = filter.Place.Trim();
			query = query.Where(e => e.Place.Contains(place));
		}

		if (filter.MinMagnitude.HasValue)
		{
			var min = filter.MinMagnitude.Value - DisplayTolerance;
			query = query.Where(e => e.Magnitude >= min);
		}

		if (filter.MaxMagnitude.HasValue)
		{
			var max = filter.MaxMagnitude.Value + DisplayTolerance;
			query = query.Where(e => e.Magnitude < max);
		}

		if (filter.MinDepth.HasValue)
		{
			var min = filter.MinDepth.Value - DisplayTolerance;
			query = query.Where(e => e.DepthKm >= min);
		}

		if (filter.MaxDepth.HasValue)
		{
			var max = filter.MaxDepth.Value + DisplayTolerance;
			query = query.Where(e => e.DepthKm < max);
		}

		return query;
	}
	// Özet kartları için: son 24 saat sayısı, en büyük deprem, okunmamış uyarı, toplam kayıt
	private async Task<EarthquakeSummary> GetSummaryAsync(CancellationToken cancellationToken)
	{
		var since = DateTime.UtcNow.AddHours(-24);

		var last24Hours = _db.Earthquakes
			.AsNoTracking()
			.Where(e => e.OccurredAtUtc >= since);

		var strongest = await last24Hours
			.OrderByDescending(e => e.Magnitude)
			.Select(e => new { e.Magnitude, e.Place })
			.FirstOrDefaultAsync(cancellationToken);

		return new EarthquakeSummary
		{
			Last24HoursCount = await last24Hours.CountAsync(cancellationToken),
			Last24HoursMaxMagnitude = strongest?.Magnitude,
			Last24HoursMaxPlace = strongest?.Place,
			UnreadAlertCount = await _db.Alerts.CountAsync(a => !a.IsRead, cancellationToken),
			TotalCount = await _db.Earthquakes.CountAsync(cancellationToken)
		};
	}


	public async Task<Earthquake?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
	{
		return await _db.Earthquakes
			.AsNoTracking()
			.Include(e => e.Alert)
			.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
	}

	// retentionDays günden eski depremleri siler (uyarıları cascade ile birlikte gider). Silinen sayıyı döner.
	public async Task<int> DeleteOlderThanAsync(int retentionDays, CancellationToken cancellationToken = default)
	{
		var cutoff = DateTime.UtcNow.AddDays(-retentionDays);

		var deletedCount = await _db.Earthquakes
			.Where(e => e.OccurredAtUtc < cutoff)
			.ExecuteDeleteAsync(cancellationToken);

		_logger.LogInformation(
			"{DeletedCount} eski deprem silindi ({RetentionDays} günden eski).",
			deletedCount, retentionDays);

		return deletedCount;
	}
}