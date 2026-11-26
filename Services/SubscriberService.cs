using EarthquakeTracker.Data;
using EarthquakeTracker.Entities;
using EarthquakeTracker.Models;
using Microsoft.EntityFrameworkCore;

namespace EarthquakeTracker.Services;

public enum SubscribeResult
{
	Created,             // yeni kayıt açıldı, onay bekliyor
	PendingConfirmation, // bu e-posta daha önce kaydolmuş ama onaylamamış
	AlreadySubscribed,   // bu e-posta zaten onaylı abone
	ConfirmationThrottled // onay bekliyor ama yeni mail atılamaz (10 dakika dolmadı ya da 3 mail hakkı bitti)
}

public class SubscriberService
{
	// Aynı adrese iki onay maili arasında en az bu kadar dakika olmalı
	private const int ConfirmationCooldownMinutes = 10;

	// Onaylamayan bir adrese en fazla bu kadar onay maili gönderilir
	private const int MaxConfirmationMails = 3;

	private readonly AppDbContext _db;

	public SubscriberService(AppDbContext db)
	{
		_db = db;
	}

	// Sonuçla birlikte abone id'sini döner (id = 0: bilinmiyor). Onay maili için id gerekir.
	public async Task<(SubscribeResult Result, int SubscriberId)> SubscribeAsync(SubscribeViewModel model, CancellationToken cancellationToken = default)
	{
		// "Ali@Mail.com" ile "ali@mail.com" aynı kişi sayılsın
		var email = model.Email.Trim().ToLowerInvariant();

		var existing = await _db.Subscribers.FirstOrDefaultAsync(s => s.Email == email, cancellationToken);

		if (existing != null)
		{
			// Onaylı aboneyi başkası sadece e-postasını yazarak değiştirememeli: hiçbir şeye dokunma
			if (existing.IsConfirmed)
			{
				return (SubscribeResult.AlreadySubscribed, existing.Id);
			}

			// Henüz onaylamamış: seçtiği il ve büyüklüğü güncelle
			existing.Province = model.Province;
			existing.MinMagnitude = model.MinMagnitude;
			await _db.SaveChangesAsync(cancellationToken);

			// Yeni onay maili göndermek için izin al. Tek bir SQL hem şartları kontrol eder hem sayacı artırır:
			// 10 dakika geçmiş mi? 3 mail hakkı bitmemiş mi? İkisi de evetse güncelleme yapılır (claimed = 1), değilse yapılmaz (claimed = 0).
			// Tek SQL olmasının sebebi: aynı anda çok istek gelse bile sadece biri izni alabilir.
			var now = DateTime.UtcNow;
			var cooldownCutoff = now.AddMinutes(-ConfirmationCooldownMinutes);

			var claimed = await _db.Subscribers
				.Where(s => s.Id == existing.Id
					&& !s.IsConfirmed
					&& s.ConfirmationSentCount < MaxConfirmationMails
					&& (s.LastConfirmationSentAtUtc == null || s.LastConfirmationSentAtUtc <= cooldownCutoff))
				.ExecuteUpdateAsync(setters => setters
					.SetProperty(s => s.LastConfirmationSentAtUtc, now)
					.SetProperty(s => s.ConfirmationSentCount, s => s.ConfirmationSentCount + 1),
					cancellationToken);

			return (claimed > 0 ? SubscribeResult.PendingConfirmation : SubscribeResult.ConfirmationThrottled, existing.Id);
		}

		var subscriber = new Subscriber
		{
			Email = email,
			Province = model.Province,
			MinMagnitude = model.MinMagnitude,
			// İlk onay maili şimdi gidiyor, bunu kaydet
			LastConfirmationSentAtUtc = DateTime.UtcNow,
			ConfirmationSentCount = 1
		};

		_db.Subscribers.Add(subscriber);

		try
		{
			await _db.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
		{
			// Aynı e-posta ile iki istek aynı anda geldi, diğeri önce kaydetti
			return (SubscribeResult.PendingConfirmation, 0);
		}

		return (SubscribeResult.Created, subscriber.Id);
	}

	// Onay linkindeki kodla aboneyi onaylar. Kod geçersizse false döner.
	public async Task<bool> ConfirmAsync(Guid token, CancellationToken cancellationToken = default)
	{
		var subscriber = await _db.Subscribers.FirstOrDefaultAsync(s => s.ConfirmToken == token, cancellationToken);

		if (subscriber == null)
		{
			return false;
		}

		// Linke ikinci kez tıklanırsa bir şey bozulmaz
		if (!subscriber.IsConfirmed)
		{
			subscriber.IsConfirmed = true;
			subscriber.ConfirmedAtUtc = DateTime.UtcNow;
			await _db.SaveChangesAsync(cancellationToken);
		}

		return true;
	}

	// Abonelikten çıkma linkindeki kodla aboneyi siler. Kod geçersizse false döner.
	public async Task<bool> UnsubscribeAsync(Guid token, CancellationToken cancellationToken = default)
	{
		var deletedCount = await _db.Subscribers
			.Where(s => s.UnsubscribeToken == token)
			.ExecuteDeleteAsync(cancellationToken);

		return deletedCount > 0;
	}

	// Onay linkine tıklamamış ve verilen günden eski abonelikleri siler. Silinen sayıyı döner. Onaylı aboneler (IsConfirmed = true) asla silinmez.
	public async Task<int> DeleteUnconfirmedOlderThanAsync(int days, CancellationToken cancellationToken = default)
	{
		var cutoff = DateTime.UtcNow.AddDays(-days);
		return await _db.Subscribers
			.Where(s => !s.IsConfirmed && s.CreatedAtUtc < cutoff)
			.ExecuteDeleteAsync(cancellationToken);
	}
}
