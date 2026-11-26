using EarthquakeTracker.Exceptions;
using EarthquakeTracker.Models.Afad;
using EarthquakeTracker.Options;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Text.Json;

namespace EarthquakeTracker.Services;

// AFAD'a istek atıp ham deprem listesini getirir AfadEvent içine doldurur.
// Sadece çekme işini yapar; Earthquake'e çevirme AfadMapper'ın, kaydetme EarthquakeService'in işi.
public class AfadClient
{
	private readonly HttpClient _httpClient;
	private readonly ILogger<AfadClient> _logger;
	private readonly AfadOptions _options;

	public AfadClient(HttpClient httpClient, ILogger<AfadClient> logger, IOptions<AfadOptions> options)
	{
		_httpClient = httpClient;
		_logger = logger;
		_options = options.Value;
	}

	// Son LookbackHours saatin depremlerini AFAD'dan çeker, hata olursa ExternalServiceException fırlatır
	public async Task<List<AfadEvent>> FetchLatestAsync(CancellationToken cancellationToken = default)
	{
		var url = BuildQueryUrl();

		try
		{
			var events = await _httpClient.GetFromJsonAsync<List<AfadEvent>>(url, cancellationToken)
				?? new List<AfadEvent>();

			// Ayar açıksa ülkesi Türkiye olmayan (komşu bölge) depremleri at
			if (_options.TurkeyOnly)
			{
				events = events
					.Where(e => string.Equals(e.Country, "Türkiye", StringComparison.OrdinalIgnoreCase))
					.ToList();
			}

			return events;
		}
		catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
		{
			_logger.LogWarning(ex, "AFAD {TimeoutSeconds} saniye içinde cevap vermedi.",
				_httpClient.Timeout.TotalSeconds);

			throw new ExternalServiceException(
				"AFAD zamanında cevap vermedi. Lütfen biraz sonra tekrar deneyin.", ex);
		}
		catch (HttpRequestException ex)
		{
			_logger.LogWarning(ex, "AFAD isteği başarısız oldu. HTTP durum kodu: {StatusCode}",
				ex.StatusCode);

			throw new ExternalServiceException(
				"AFAD servisine şu an ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.", ex);
		}
		catch (JsonException ex)
		{
			_logger.LogError(ex, "AFAD cevabı beklenen formatta değil.");

			throw new ExternalServiceException(
				"AFAD'dan beklenmeyen formatta veri geldi.", ex);
		}
	}

	// Ayarlardan (LookbackHours, Limit, MinMagnitude) AFAD sorgu adresini kurar
	private string BuildQueryUrl()
	{
		var now = DateTime.UtcNow;

		var parameters = new List<string>
		{
			$"start={Encode(now.AddHours(-_options.LookbackHours))}",
			$"end={Encode(now)}",
			"orderby=timedesc",
			$"limit={_options.Limit}",
			"format=json"
		};

		// 0 ise filtre koyma, AFAD'ın bütün depremleri gelsin
		if (_options.MinMagnitude > 0)
		{
			parameters.Add($"minmag={_options.MinMagnitude.ToString(CultureInfo.InvariantCulture)}");
		}

		return "apiv2/event/filter?" + string.Join("&", parameters);
	}

	// AFAD tarihi "2026-11-20 07:41:31" biçiminde ister. Boşluk ve ':' adreste kodlanmalı.
	private static string Encode(DateTime utc) =>
		Uri.EscapeDataString(utc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
}