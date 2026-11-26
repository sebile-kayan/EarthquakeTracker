namespace EarthquakeTracker.Entities;

// Mail ile deprem bildirimi isteyen kişi (giriş yok, sadece e-posta)
public class Subscriber
{
	public int Id { get; set; }

	public string Email { get; set; } = string.Empty;

	// null ise bütün Türkiye
	public string? Province { get; set; }

	// Bu büyüklük ve üzerindeki depremler için mail gider (formda tam sayı seçilecek: 2, 3, 4, 5)
	public int MinMagnitude { get; set; }

	// Çift onay mailindeki linke tıklayana kadar false, mail gitmez
	public bool IsConfirmed { get; set; }

	// Onay mailindeki linkte kullanılır: tıklayan kişi bu adresin sahibi demek, IsConfirmed = true olur
	public Guid ConfirmToken { get; set; } = Guid.NewGuid();

	// Her deprem mailinin altındaki "abonelikten çık" linkinde kullanılır, sadece bu aboneyi çıkarır
	public Guid UnsubscribeToken { get; set; } = Guid.NewGuid();

	// Bu adrese onay maili en son ne zaman gönderildi (hiç gönderilmediyse boş)
	public DateTime? LastConfirmationSentAtUtc { get; set; }

	// Bu adrese şimdiye kadar kaç onay maili gönderildi
	public int ConfirmationSentCount { get; set; }

	public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
	public DateTime? ConfirmedAtUtc { get; set; }
}