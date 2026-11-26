using System.Security.Cryptography;
using System.Text;
using Hangfire.Dashboard;

namespace EarthquakeTracker.Helpers;

// Hangfire paneline giriş kontrolü: tarayıcının Basic Auth penceresi ile kullanıcı adı + şifre ister.
public class DashboardBasicAuthFilter : IDashboardAuthorizationFilter
{
	private readonly string? _username;
	private readonly string? _password;

	public DashboardBasicAuthFilter(string? username, string? password)
	{
		_username = username;
		_password = password;
	}

	public bool Authorize(DashboardContext context)
	{
		var http = context.GetHttpContext();

		// Giriş bilgisi ayarlanmamışsa kimseyi içeri alma (güvenli taraf)
		if (string.IsNullOrEmpty(_username) || string.IsNullOrEmpty(_password))
		{
			return false;
		}

		// Şifre düz metin gibi taşınır, HTTP üzerinden asla kabul etme
		if (!http.Request.IsHttps)
		{
			return false;
		}

		var header = http.Request.Headers.Authorization.ToString();

		if (header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				// Başlık: "Basic " + base64("kullanici:sifre")
				var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(header["Basic ".Length..].Trim()));
				var separatorIndex = decoded.IndexOf(':');

				if (separatorIndex > 0)
				{
					var user = decoded[..separatorIndex];
					var pass = decoded[(separatorIndex + 1)..];

					// "&" (kısa devre yapmayan) kullanıyoruz: kullanıcı adı yanlış olsa da şifre de aynı sürede kontrol edilsin
					if (IsEqual(user, _username) & IsEqual(pass, _password))
					{
						return true;
					}
				}
			}
			catch (FormatException)
			{
				// Bozuk base64: aşağıda reddedilir
			}
		}

		// Tarayıcıya "kullanıcı adı/şifre sor" der
		http.Response.Headers.WWWAuthenticate = "Basic realm=\"Hangfire\", charset=\"UTF-8\"";
		return false;
	}

	// İki metni sabit sürede karşılaştırır (hash'leyip karşılaştırmak uzunluk farkını da gizler)
	private static bool IsEqual(string a, string b)
	{
		var hashA = SHA256.HashData(Encoding.UTF8.GetBytes(a));
		var hashB = SHA256.HashData(Encoding.UTF8.GetBytes(b));

		return CryptographicOperations.FixedTimeEquals(hashA, hashB);
	}
}
