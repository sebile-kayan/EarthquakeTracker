using EarthquakeTracker.Exceptions;
using EarthquakeTracker.Options;
using Microsoft.Extensions.Options;
using System.Text.RegularExpressions;

namespace EarthquakeTracker.Services;

// Tek bir mail gönderir (Brevo HTTP API ile). Neyi, kime göndereceğine karar vermez; onu çağıran taraf belirler.
public class EmailService
{
	private readonly HttpClient _httpClient;
	private readonly EmailOptions _options;
	private readonly ILogger<EmailService> _logger;

	public EmailService(HttpClient httpClient, IOptions<EmailOptions> options, ILogger<EmailService> logger)
	{
		_httpClient = httpClient;
		_options = options.Value;
		_logger = logger;
	}

	// Gmail gibi uygulamalar mailin üstünde "Unsubscribe" butonu gösterir ve bu buton bizim linkimize gider.
	public async Task SendAsync(string toEmail, string subject, string htmlBody, string? unsubscribeUrl = null, CancellationToken cancellationToken = default)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, "v3/smtp/email");

		// Brevo anahtarı bu başlıkta bekler
		request.Headers.Add("api-key", _options.ApiKey);

		var payload = new Dictionary<string, object>
		{
			["sender"] = new { name = _options.SenderName, email = _options.SenderEmail },
			["to"] = new[] { new { email = toEmail } },
			["subject"] = subject,
			["htmlContent"] = htmlBody
		};

		if (!string.IsNullOrEmpty(unsubscribeUrl))
		{
			// Başlık değeri köşeli parantez içinde yazılır: <https://...>
			payload["headers"] = new Dictionary<string, string>
			{
				["List-Unsubscribe"] = $"<{unsubscribeUrl}>"
			};
		}

		request.Content = JsonContent.Create(payload);

		using var response = await _httpClient.SendAsync(request, cancellationToken);

		if (!response.IsSuccessStatusCode)
		{
			var body = await response.Content.ReadAsStringAsync(cancellationToken);
			// Cevapta e-posta adresi geçerse loga ve Hangfire paneline yazılmasın
			body = Regex.Replace(body, @"[^\s""'<>]+@[^\s""'<>]+", "***");
			_logger.LogError("Mail gönderilemedi. Durum: {StatusCode}, Cevap: {Body}", (int)response.StatusCode, body);

			// Hatayı yutmuyoruz: ileride job içinde çağrılınca Hangfire tekrar dener
			throw new ExternalServiceException($"Mail gönderilemedi (HTTP {(int)response.StatusCode}): {body}");
		}

		_logger.LogInformation("Mail gönderildi: {Subject}", subject);
	}
}