namespace EarthquakeTracker.Options;

// Sitenin dışarıdan görünen adresi. Maildeki linkler bununla kurulur (job'da HttpContext olmadığı için adresi bilemeyiz)
public class SiteOptions
{
	public const string SectionName = "Site";

	public string BaseUrl { get; set; } = "https://localhost:7137";
}
