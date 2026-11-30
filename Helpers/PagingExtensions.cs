using EarthquakeTracker.Models.Common;
using Microsoft.EntityFrameworkCore;

namespace EarthquakeTracker.Helpers;

public static class PagingExtensions
{
	// DB sorguları için: SQL'den sadece istenen sayfa gelir
	public static async Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, int page, int pageSize = PagingDefaults.PageSize, CancellationToken cancellationToken = default)
	{
		// Önce toplam sayıyı öğreniyoruz, son sayfanın kaç olduğu buna bağlı
		var totalCount = await query.CountAsync(cancellationToken);

		page = ClampPage(page, totalCount, pageSize);

		var items = await query
			.Skip((page - 1) * pageSize)
			.Take(pageSize)
			.ToListAsync(cancellationToken);

		return new PagedResult<T>(items, page, pageSize, totalCount);
	}

	// Bellekteki listeler için (örn. AFAD'dan gelen veri)
	public static PagedResult<T> ToPagedResult<T>(this IEnumerable<T> source, int page, int pageSize = PagingDefaults.PageSize)
	{
		var all = source.ToList();

		page = ClampPage(page, all.Count, pageSize);

		var items = all
			.Skip((page - 1) * pageSize)
			.Take(pageSize)
			.ToList();

		return new PagedResult<T>(items, page, pageSize, all.Count);
	}

	// İstenen sayfayı 1 ile son sayfa arasında tutar (0 ya da -5 → 1, 999 → son sayfa)
	private static int ClampPage(int page, int totalCount, int pageSize)
	{
		var lastPage = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

		return Math.Clamp(page, 1, lastPage);
	}
}