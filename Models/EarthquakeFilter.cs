namespace EarthquakeTracker.Models;

// Depremler sayfasındaki filtreler. Boş bırakılan alan filtreye girmez.
public class EarthquakeFilter
{
	// Hazır zaman aralığı: "24h", "7d", "30d", "custom". Boşsa tüm zamanlar.
	public string? Range { get; set; }

	// Sadece Range = "custom" iken kullanılır. Türkiye saati.
	public DateTime? From { get; set; }
	public DateTime? To { get; set; }

	public string? Province { get; set; }

	// İlçe ya da yer adı araması
	public string? Place { get; set; }

	public double? MinMagnitude { get; set; }
	public double? MaxMagnitude { get; set; }

	public double? MinDepth { get; set; }
	public double? MaxDepth { get; set; }

	public bool IsCustomRange => Range == "custom";

	// Hazır aralığın süresi. "Tümü" ve "Özel" için null.
	public TimeSpan? RangeSpan => Range switch
	{
		"24h" => TimeSpan.FromHours(24),
		"7d" => TimeSpan.FromDays(7),
		"30d" => TimeSpan.FromDays(30),
		_ => null
	};
}
