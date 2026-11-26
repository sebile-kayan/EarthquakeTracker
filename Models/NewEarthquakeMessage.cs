namespace EarthquakeTracker.Models;

// SignalR ile tarayıcıya giden tek bir deprem
public record NewEarthquakeMessage(
	int Id,
	string Time,
	string Place,
	string Magnitude,
	string BadgeClass,
	string Depth,
	bool IsAlert);