namespace EarthquakeTracker.Models;

// Depremler sayfasının üstündeki özet kartlarının verisi
public class EarthquakeSummary
{
	public int Last24HoursCount { get; set; }
	public double? Last24HoursMaxMagnitude { get; set; }
	public string? Last24HoursMaxPlace { get; set; }
	// Bütün uyarıların id'leri; kaçının okunmadığı ziyaretçiye göre hesaplanır
	public List<int> AlertIds { get; set; } = new();
	public int TotalCount { get; set; }
}