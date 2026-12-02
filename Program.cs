using EarthquakeTracker.Data;
using EarthquakeTracker.Helpers;
using EarthquakeTracker.Hubs;
using EarthquakeTracker.Jobs;
using EarthquakeTracker.Options;
using EarthquakeTracker.Services;
using Hangfire;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using System.Net;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// ---------- Loglama ----------
// Bütün ILogger kayıtları Serilog'a gider; nereye yazılacağı appsettings.json "Serilog" bölümünde
builder.Host.UseSerilog((context, services, configuration) => configuration
	.ReadFrom.Configuration(context.Configuration)
	.ReadFrom.Services(services));

var connectionString = builder.Configuration.GetConnectionString("Default");

// ---------- MVC ----------
builder.Services.AddControllersWithViews();

// ---------- Veritabanı ----------
builder.Services.AddDbContext<AppDbContext>(options =>
	options.UseSqlServer(connectionString));

// ---------- Ayarlar ---------- appsettings.json bölümleri (Afad, Alerts, Jobs) AfadOptions, AlertOptions, JobOptions sınıflarına bağlanır
builder.Services.Configure<AfadOptions>(
	builder.Configuration.GetSection(AfadOptions.SectionName));

builder.Services.Configure<AlertOptions>(
	builder.Configuration.GetSection(AlertOptions.SectionName));

builder.Services.Configure<JobOptions>(
	builder.Configuration.GetSection(JobOptions.SectionName));

builder.Services.Configure<EmailOptions>(
	builder.Configuration.GetSection(EmailOptions.SectionName));

builder.Services.Configure<SiteOptions>(
	builder.Configuration.GetSection(SiteOptions.SectionName));

// ---------- Dış servis ----------
// AfadClient'a hazır ayarlı HttpClient verir (adres başı + zaman aşımı)
builder.Services.AddHttpClient<AfadClient>((serviceProvider, client) =>
{
	var options = serviceProvider.GetRequiredService<IOptions<AfadOptions>>().Value;

	client.BaseAddress = new Uri(options.BaseUrl);
	client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
});

// EmailService'e hazır ayarlı HttpClient verir (Brevo adresi + zaman aşımı)
builder.Services.AddHttpClient<EmailService>((serviceProvider, client) =>
{
	var options = serviceProvider.GetRequiredService<IOptions<EmailOptions>>().Value;

	client.BaseAddress = new Uri(options.BaseUrl);
	client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
});

// ---------- Uygulama servisleri ----------
builder.Services.AddScoped<EarthquakeService>();
builder.Services.AddScoped<AlertService>();
builder.Services.AddScoped<FetchEarthquakesJob>();
builder.Services.AddScoped<CheckAlertsJob>();
builder.Services.AddScoped<CleanupOldEarthquakesJob>();
builder.Services.AddScoped<SubscriberService>();
builder.Services.AddScoped<SendConfirmationEmailJob>();
builder.Services.AddScoped<NotifySubscribersJob>();
builder.Services.AddScoped<SendEarthquakeEmailJob>();
builder.Services.AddScoped<CleanupUnconfirmedSubscribersJob>();
builder.Services.AddScoped<LiveSummaryNotifier>();


// ---------- Hız sınırı ----------
// "subscribe" politikası: aynı IP 10 dakikada en fazla 5 form gönderebilir
builder.Services.AddRateLimiter(options =>
{
	options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

	options.AddPolicy("subscribe", httpContext =>
		RateLimitPartition.GetFixedWindowLimiter(
			partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", //partitionKey(aynı ip)e bakar kaç kere istek var aynı ip'de
			factory: _ => new FixedWindowRateLimiterOptions
			{
				PermitLimit = 5,                       // pencerede izin verilen istek
				Window = TimeSpan.FromMinutes(10),     // pencere süresi
				QueueLimit = 0                         // fazlasını bekletme, hemen reddet+

			}));

	// Reddedilen kişiye çıplak hata yerine anlaşılır mesaj göster
	options.OnRejected = async (context, cancellationToken) =>
	{
		context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
		await context.HttpContext.Response.WriteAsync(
			"Çok fazla deneme yaptınız. Lütfen birkaç dakika sonra tekrar deneyin.", cancellationToken);
	};
});

// ---------- Proxy arkasında gerçek IP / şema ----------
// Sadece güvendiğimiz proxy'lerin X-Forwarded-* başlıklarını kabul ederiz (yoksa herkes sahte IP yazıp hız sınırını aşar).
// Varsayılan olarak yalnızca localhost güvenilir; yayında proxy IP'sini appsettings'e yazarız.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
	options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
	options.ForwardLimit = 1; // zincirdeki sadece en yakın proxy'nin bildirdiğine güven

	var knownProxies = builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
	foreach (var proxy in knownProxies)
	{
		options.KnownProxies.Add(IPAddress.Parse(proxy));
	}
});

builder.Services.AddSignalR();

// ---------- Hangfire ----------
builder.Services.AddHangfire(config => config
	.SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
	.UseSimpleAssemblyNameTypeSerializer()
	.UseRecommendedSerializerSettings()
	.UseSqlServerStorage(connectionString));

builder.Services.AddHangfireServer();

var app = builder.Build();

/*
NOT: Tek seferlik butonla tetiklenen joblar controllerda duruyor çünkü kullanıcıların işlemi ile çalışıyor.
Ama recurring job zamana göre çalışır kullanıcı etkisi gerekmez program.cs uygulama açılırken bir kez çalışır ve zaman kuralları kaydolmuş olur 
 ---------- Recurring job'lar ----------
*/
var jobOptions = app.Services.GetRequiredService<IOptions<JobOptions>>().Value;
var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();

recurringJobs.AddOrUpdate<FetchEarthquakesJob>(
	"fetch-earthquakes",//job un adı
	job => job.RunAsync(null, CancellationToken.None), //RunAsync jobu çalışacak
	jobOptions.FetchEarthquakesCron);

recurringJobs.AddOrUpdate<CleanupOldEarthquakesJob>(
	"cleanup-old-earthquakes",
	job => job.RunAsync(CancellationToken.None),
	jobOptions.CleanupCron,
	new RecurringJobOptions
	{
		TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")
	});

recurringJobs.AddOrUpdate<CleanupUnconfirmedSubscribersJob>(
	"cleanup-unconfirmed-subscribers",
	job => job.RunAsync(CancellationToken.None),
	jobOptions.CleanupUnconfirmedCron,
	new RecurringJobOptions
	{
		TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")
	});

// ---------- Middleware ----------
if (!app.Environment.IsDevelopment())
{
	app.UseExceptionHandler("/Home/Error");
	app.UseHsts();
}

app.UseForwardedHeaders(); // proxy'nin ilettiği gerçek IP/şemayı okur; yönlendirme ve hız sınırından önce olmalı

app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthorization();

// Panel yalnızca şifre ile açılır; kullanıcı adı/şifre user-secrets'tan ya da ortam değişkeninden gelir
var dashboardAuth = app.Configuration.GetSection(DashboardAuthOptions.SectionName).Get<DashboardAuthOptions>()
	?? new DashboardAuthOptions();

app.UseHangfireDashboard("/hangfire", new DashboardOptions  //Jobları izlemek için /hangfire ekranına gidebiliriz
{
	Authorization = new[] { new DashboardBasicAuthFilter(dashboardAuth.Username, dashboardAuth.Password) }
});

app.MapStaticAssets();

app.MapControllerRoute(
	name: "default",
	pattern: "{controller=Earthquakes}/{action=Index}/{id?}")
	.WithStaticAssets();

app.MapHub<EarthquakeHub>("/hubs/earthquakes");

app.Run();