using EarthquakeTracker.Data;
using EarthquakeTracker.Helpers;
using EarthquakeTracker.Options;
using EarthquakeTracker.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Net;

namespace EarthquakeTracker.Jobs;

// Tek bir aboneye, verilen depremleri özetleyen bir mail gönderir.
public class SendEarthquakeEmailJob
{
	private readonly AppDbContext _db;
	private readonly EmailService _emailService;
	private readonly SiteOptions _siteOptions;

	public SendEarthquakeEmailJob(AppDbContext db, EmailService emailService, IOptions<SiteOptions> siteOptions)
	{
		_db = db;
		_emailService = emailService;
		_siteOptions = siteOptions.Value;
	}

	public async Task RunAsync(int subscriberId, List<int> earthquakeIds, CancellationToken cancellationToken)
	{
		var subscriber = await _db.Subscribers
			.AsNoTracking()
			.FirstOrDefaultAsync(s => s.Id == subscriberId && s.IsConfirmed, cancellationToken);

		// Kuyrukta beklerken abonelikten çıkmış olabilir
		if (subscriber == null)
		{
			return;
		}

		var earthquakes = await _db.Earthquakes
			.AsNoTracking()
			.Where(e => earthquakeIds.Contains(e.Id))
			.OrderBy(e => e.OccurredAtUtc)
			.ToListAsync(cancellationToken);

		if (earthquakes.Count == 0)
		{
			return;
		}

		var baseUrl = _siteOptions.BaseUrl.TrimEnd('/');

		// Yer adı dış kaynaktan (AFAD) geliyor, HTML'e koymadan önce kodla
		var rows = string.Concat(earthquakes.Select(e => $"""
			<tr>
				<td style="padding:4px 8px">{e.OccurredAtUtc.ToTurkeyTime():dd.MM.yyyy HH:mm}</td>
				<td style="padding:4px 8px"><strong>{e.Magnitude:0.0}</strong></td>
				<td style="padding:4px 8px">{WebUtility.HtmlEncode(e.Place)}</td>
				<td style="padding:4px 8px"><a href="{baseUrl}/Earthquakes/Details/{e.Id}">Detay</a></td>
			</tr>
			"""));

		var unsubscribeLink = $"{baseUrl}/Subscribers/Unsubscribe?token={subscriber.UnsubscribeToken}";

		var body = $"""
			<p>Seçtiğiniz kriterlere uyan deprem(ler):</p>
			<table style="border-collapse:collapse">
				<tr style="text-align:left"><th style="padding:4px 8px">Zaman (TR)</th><th style="padding:4px 8px">Büyüklük</th><th style="padding:4px 8px">Yer</th><th></th></tr>
				{rows}
			</table>
			<p style="color:#666;font-size:12px">
				Bu bilgilendirme AFAD verisine dayanır ve resmi bir uyarı değildir; resmi duyurular için AFAD'ı takip edin.<br />
				<a href="{unsubscribeLink}">Abonelikten çık</a>
			</p>
			""";

		var subject = earthquakes.Count == 1
			? $"{earthquakes[0].Magnitude:0.0} büyüklüğünde deprem: {earthquakes[0].Place}"
			: $"{earthquakes.Count} yeni deprem";

		// Aynı linki mail başlığına da veriyoruz: Gmail'deki "Unsubscribe" butonu da bizim sayfamıza gelsin
		await _emailService.SendAsync(subscriber.Email, subject, body, unsubscribeLink, cancellationToken);
	}
}