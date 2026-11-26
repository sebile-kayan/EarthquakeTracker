namespace EarthquakeTracker.Options;

public class EmailOptions  // appsettings.json "Email" bölümü + user-secrets (ApiKey, SenderEmail) buraya birleşir
{
	public const string SectionName = "Email";

	public string BaseUrl { get; set; } = "https://api.brevo.com/";
	public int TimeoutSeconds { get; set; } = 15;
	public string SenderName { get; set; } = "EarthquakeTracker";

	// Bu ikisi appsettings.json'da DEĞİL, user-secrets'ta durur
	public string SenderEmail { get; set; } = string.Empty;   // Brevo'da doğrulanmış gönderen adres
	public string ApiKey { get; set; } = string.Empty;
}