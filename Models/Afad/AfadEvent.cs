using System.Text.Json.Serialization;

namespace EarthquakeTracker.Models.Afad;

// AFAD cevabındaki tek bir deprem verisi. Cevap, bu nesnelerden oluşan düz bir dizi.
// Sayılar JSON'da metin olarak geliyor ("2.9"), bu yüzden hepsi string; çevirme işini mapper yapar.
public class AfadEvent
{
	[JsonPropertyName("eventID")]
	public string EventId { get; set; } = string.Empty;

	[JsonPropertyName("location")]
	public string? Location { get; set; }

	[JsonPropertyName("latitude")]
	public string? Latitude { get; set; }

	[JsonPropertyName("longitude")]
	public string? Longitude { get; set; }

	[JsonPropertyName("depth")]
	public string? Depth { get; set; }

	[JsonPropertyName("magnitude")]
	public string? Magnitude { get; set; }

	[JsonPropertyName("country")]
	public string? Country { get; set; }

	[JsonPropertyName("province")]
	public string? Province { get; set; }

	// Örn. "2026-11-20T07:41:31" (saat dilimi yazmıyor, UTC kabul ediyoruz)
	[JsonPropertyName("date")]
	public string? Date { get; set; }
}