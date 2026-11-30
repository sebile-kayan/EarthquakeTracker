namespace EarthquakeTracker.Helpers;

public static class TimeHelper
{
	private static readonly TimeZoneInfo TurkeyTimeZone =
		TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

	public static DateTime ToTurkeyTime(this DateTime utcTime)
	{
		return TimeZoneInfo.ConvertTimeFromUtc(
			DateTime.SpecifyKind(utcTime, DateTimeKind.Utc),
			TurkeyTimeZone);
	}

	// Kullanıcının girdiği Türkiye saatini UTC'ye çevirir filtreleme kısmında
	public static DateTime ToUtcFromTurkeyTime(this DateTime turkeyTime)
	{
		var local = DateTime.SpecifyKind(turkeyTime, DateTimeKind.Unspecified);

		// Eski yaz saati geçişlerinde "var olmayan" bir saat girilirse hata vermesin
		if (TurkeyTimeZone.IsInvalidTime(local))
		{
			local = local.AddHours(1);
		}

		return TimeZoneInfo.ConvertTimeToUtc(local, TurkeyTimeZone);
	}
}