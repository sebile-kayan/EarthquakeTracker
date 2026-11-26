using EarthquakeTracker.Entities;
using EarthquakeTracker.Models.Afad;
using System.Globalization;

namespace EarthquakeTracker.Services;

// AfadEvent (AFAD'ın ham metin verisi) -> Earthquake (bizim DB entity'miz) çevirici.
// Çağıran: EarthquakeService (5. adımda bağlanacak)
public static class AfadMapper
{
	// AFAD'dan gelenle (AfadEvent) Earthquake entity'sini eşler.
	// Zorunlu alanlar (id, büyüklük, konum, zaman) okunamazsa null döner, o kayıt atlanır.
	public static Earthquake? ToEarthquake(AfadEvent afadEvent)
	{
		if (string.IsNullOrWhiteSpace(afadEvent.EventId)
			|| !TryParseDouble(afadEvent.Magnitude, out var magnitude)
			|| !TryParseDouble(afadEvent.Latitude, out var latitude)
			|| !TryParseDouble(afadEvent.Longitude, out var longitude)
			|| !TryParseUtc(afadEvent.Date, out var occurredAtUtc))
		{
			return null;
		}

		// Derinlik yoksa 0 kabul et, deprem yine de kaydedilsin
		TryParseDouble(afadEvent.Depth, out var depthKm);

		// NotifiedAtUtc ve Alert AFADdan gelen veri olmadığı için mapperlamadık.
		return new Earthquake
		{
			ExternalId = afadEvent.EventId,
			Magnitude = magnitude,
			Place = string.IsNullOrWhiteSpace(afadEvent.Location) ? "Bilinmeyen konum" : afadEvent.Location,
			Province = string.IsNullOrWhiteSpace(afadEvent.Province) ? null : afadEvent.Province,
			Latitude = latitude,
			Longitude = longitude,
			DepthKm = depthKm,
			OccurredAtUtc = occurredAtUtc,
			CreatedAtUtc = DateTime.UtcNow
		};
	}

	// Her zaman InvariantCulture: "2.9" metni tr-TR kültüründe yanlış okunur (virgül bekler)
	private static bool TryParseDouble(string? text, out double value) =>
		double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

	// Saat dilimi olmayan tarihi UTC kabul eder
	private static bool TryParseUtc(string? text, out DateTime utc) =>
		DateTime.TryParse(
			text,
			CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
			out utc);
}