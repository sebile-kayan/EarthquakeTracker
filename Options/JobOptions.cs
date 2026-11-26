namespace EarthquakeTracker.Options;

public class JobOptions  // appsetting.json a uygun sectionname, Ayar taşır
{
	public const string SectionName = "Jobs";

	//  recurring job: her dakika
	public string FetchEarthquakesCron { get; set; } = "* * * * *";

	// Eski deprem temizliği: her gece 03:00 (Türkiye saati)
	public string CleanupCron { get; set; } = "0 3 * * *";

	// Bu günden eski depremler silinir
	public int RetentionDays { get; set; } = 120;

	// Onaylanmamış abonelikleri temizleme: her gece 03:30 (Türkiye saati)
	public string CleanupUnconfirmedCron { get; set; } = "30 3 * * *";

	// Onay linkine tıklamayan abonelik bu günden eskiyse silinir( 2 günden eskiler silinir)
	public int UnconfirmedRetentionDays { get; set; } = 2;
}
