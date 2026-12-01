namespace EarthquakeTracker.Models;

// SignalR ile tarayıcıya giden güncel özet kartı değerleri
public record SummaryMessage(
	int Last24HoursCount,
	string MaxMagnitude,
	string MaxPlace,
	List<int> AlertIds, // okunmamış sayısını her tarayıcı kendi çerezine göre hesaplar
	int TotalCount);
