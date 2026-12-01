namespace EarthquakeTracker.Helpers;

// Bu ziyaretçinin hangi uyarıları okuduğu. Veritabanında değil, ziyaretçinin tarayıcısındaki çerezde durur:
// birinin "okundu" demesi başkasını etkilemez.
public class ReadAlerts
{
	// Index.cshtml içindeki JavaScript de bu adla okur
	private const string CookieName = "read-alerts";

	// Çerez boyutu sınırlı (yaklaşık 4 KB), en yeni bu kadar tekil id saklanır
	private const int MaxIds = 300;

	private readonly HashSet<int> _ids;

	private ReadAlerts(int upToId, IEnumerable<int> ids)
	{
		UpToId = upToId;
		_ids = ids.ToHashSet();
	}

	// Bu id ve altındaki bütün uyarılar okunmuş sayılır ("Tümünü okundu yap")
	public int UpToId { get; private set; }

	// UpToId'den sonra tek tek okunanlar
	public List<int> Ids => _ids.ToList();

	public bool IsRead(int alertId) => alertId <= UpToId || _ids.Contains(alertId);

	public void Mark(int alertId)
	{
		if (!IsRead(alertId))
		{
			_ids.Add(alertId);
		}
	}

	public void MarkAll(int latestAlertId)
	{
		UpToId = Math.Max(UpToId, latestAlertId);
		_ids.Clear();
	}

	// Çerezi okur. Çerez yoksa ya da bozuksa hiçbir şey okunmamış sayılır.
	public static ReadAlerts FromRequest(HttpRequest request)
	{
		var numbers = (request.Cookies[CookieName] ?? "")
			.Split('.', StringSplitOptions.RemoveEmptyEntries)
			.Select(part => int.TryParse(part, out var number) ? number : 0)
			.Take(MaxIds + 1)
			.ToList();

		return new ReadAlerts(numbers.FirstOrDefault(), numbers.Skip(1));
	}

	public void Save(HttpResponse response)
	{
		var newestIds = _ids.OrderByDescending(id => id).Take(MaxIds);
		var value = string.Join('.', newestIds.Prepend(UpToId));

		response.Cookies.Append(CookieName, value, new CookieOptions
		{
			Expires = DateTimeOffset.UtcNow.AddYears(1),
			Secure = true,
			SameSite = SameSiteMode.Lax,
			HttpOnly = false,     // sayaç için JavaScript'in okuyabilmesi gerekiyor (gizli bilgi değil)
			IsEssential = true    // ziyaretçinin istediği işlevin çalışması için gerekli
		});
	}
}
