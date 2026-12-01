namespace EarthquakeTracker.Options;

public class AfadOptions  // appsetting.json a uygun sectionname, Ayar taşır
{
	public const string SectionName = "Afad";

	// AFAD Deprem Web Servisi (belge: https://deprem.afad.gov.tr/event-service)
	public string BaseUrl { get; set; } = "https://servisnet.afad.gov.tr/apigateway/deprem/";
	public int TimeoutSeconds { get; set; } = 15;

	// 0 ise AFAD'ın verdiği bütün depremler gelir
	public double MinMagnitude { get; set; } = 0;
	// Her çekişte şimdiden kaç saat geriye bakılsın (kaçan depremleri yakalamak için geniş tutuyoruz)
	public int LookbackHours { get; set; } = 24;

	// Tek istekte en fazla kaç kayıt istenecek (servisin üst sınırı 1000)
	public int Limit { get; set; } = 1000;

	// true ise ülkesi Türkiye olmayan (örn. Kıbrıs, Yunanistan) kayıtlar atılır
	public bool TurkeyOnly { get; set; } = true;
}