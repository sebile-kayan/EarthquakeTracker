namespace EarthquakeTracker.Options;

// Hangfire panelinin giriş bilgileri. Değerler appsettings'e DEĞİL, user-secrets / ortam değişkenine yazılır.
public class DashboardAuthOptions
{
	public const string SectionName = "HangfireDashboard";

	public string? Username { get; set; }

	public string? Password { get; set; }
}
