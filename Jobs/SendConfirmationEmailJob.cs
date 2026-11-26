using EarthquakeTracker.Data;
using EarthquakeTracker.Options;
using EarthquakeTracker.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Net;

namespace EarthquakeTracker.Jobs;

// Yeni abonenin adresine "aboneliği onayla" maili gönderir.
public class SendConfirmationEmailJob
{
	private readonly AppDbContext _db;
	private readonly EmailService _emailService;
	private readonly SiteOptions _siteOptions;

	public SendConfirmationEmailJob(AppDbContext db, EmailService emailService, IOptions<SiteOptions> siteOptions)
	{
		_db = db;
		_emailService = emailService;
		_siteOptions = siteOptions.Value;
	}

	public async Task RunAsync(int subscriberId, CancellationToken cancellationToken)
	{
		var subscriber = await _db.Subscribers
			.AsNoTracking()
			.FirstOrDefaultAsync(s => s.Id == subscriberId, cancellationToken);

		// Kayıt silinmiş ya da zaten onaylanmışsa mail atmaya gerek yok
		if (subscriber == null || subscriber.IsConfirmed)
		{
			return;
		}

		var confirmLink = $"{_siteOptions.BaseUrl.TrimEnd('/')}/Subscribers/Confirm?token={subscriber.ConfirmToken}";
		var province = WebUtility.HtmlEncode(subscriber.Province ?? "Tüm Türkiye");

		var body = $"""
			<p>Merhaba,</p>
			<p>EarthquakeTracker deprem bildirimi için bu adresle kayıt olundu:</p>
			<ul>
				<li>Bölge: <strong>{province}</strong></li>
				<li>En az büyüklük: <strong>{subscriber.MinMagnitude}</strong></li>
			</ul>
			<p><a href="{confirmLink}">Aboneliği onaylamak için buraya tıklayın</a></p>
			<p style="color:#666">Bu kaydı siz yapmadıysanız bu maili görmezden gelin, onaylamadıkça size hiçbir bildirim gönderilmez.</p>
			""";

		await _emailService.SendAsync(subscriber.Email, "Deprem bildirimi aboneliğinizi onaylayın", body, cancellationToken: cancellationToken);
	}
}
