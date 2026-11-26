namespace EarthquakeTracker.Options;

public class AfadOptions  // appsetting.json a uygun sectionname, Ayar taşır
{
	public const string SectionName = "Afad";

	public string BaseUrl { get; set; } = "https://deprem.afad.gov.tr/";
	public int TimeoutSeconds { get; set; } = 15;

	// 0 ise AFAD'ın verdiği bütün depremler gelir
	public double MinMagnitude { get; set; } = 0;
	// Her çekişte şimdiden kaç saat geriye bakılsın (kaçan depremleri yakalamak için geniş tutuyoruz)
	public int LookbackHours { get; set; } = 24;

	// Tek istekte en fazla kaç kayıt istenecek
	public int Limit { get; set; } = 2000;

	// true ise ülkesi Türkiye olmayan (örn. Kıbrıs, Yunanistan) kayıtlar atılır
	public bool TurkeyOnly { get; set; } = true;
}