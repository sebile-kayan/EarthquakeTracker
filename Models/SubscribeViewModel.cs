using System.ComponentModel.DataAnnotations;

namespace EarthquakeTracker.Models;

// Abone formundaki alanlar. Entity'yi doğrudan forma bağlamıyoruz: kullanıcı IsConfirmed, Token gibi alanları göndermesin.
public class SubscribeViewModel
{
	[Required(ErrorMessage = "E-posta adresi gerekli.")]
	[EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
	[StringLength(254)]
	public string Email { get; set; } = string.Empty;

	// Boş = bütün Türkiye
	public string? Province { get; set; }

	// Tam sayı: ondalık sayı formda tr-TR kültüründe sorun çıkarır (2.5 / 2,5)
	[Range(1, 7, ErrorMessage = "Büyüklük 1 ile 7 arasında olmalı.")]
	public int MinMagnitude { get; set; } = 3;
}