using EarthquakeTracker.Entities;
using EarthquakeTracker.Models.Common;

namespace EarthquakeTracker.Models;

public class EarthquakeListViewModel
{
	public PagedResult<Earthquake> Result { get; set; } = PagedResult<Earthquake>.Empty();
	public EarthquakeFilter Filter { get; set; } = new();  //Filtreleme için
	public EarthquakeSummary Summary { get; set; } = new();
}