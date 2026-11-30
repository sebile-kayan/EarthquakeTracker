namespace EarthquakeTracker.Models;

// SignalR ile tarayıcıya giden tek bir deprem
public record NewEarthquakeMessage(
	int Id,
	string Time,
	string Place,
	string Magnitude,
	string BadgeClass,
	string Depth,
	bool IsAlert,
	string ExternalId); // AFAD kimliği: aynı deprem listede iki kez görünmesin diye