using EarthquakeTracker.Entities;
using Microsoft.EntityFrameworkCore;

namespace EarthquakeTracker.Data;

public class AppDbContext : DbContext
{
	public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
	{
	}

	public DbSet<Earthquake> Earthquakes => Set<Earthquake>();
	public DbSet<Alert> Alerts => Set<Alert>();
	public DbSet<Subscriber> Subscribers => Set<Subscriber>();

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.Entity<Earthquake>(entity =>
		{
			entity.Property(e => e.ExternalId)
				  .HasMaxLength(50)
				  .IsRequired();

			entity.Property(e => e.Place)
				  .HasMaxLength(250);
			entity.Property(e => e.Province)
				  .HasMaxLength(100);

			// Aynı AFAD depremi iki kez kaydedilemez
			entity.HasIndex(e => e.ExternalId)
				  .IsUnique();

			// Listeleme (son depremler) ve gece temizliği bu kolona göre çalışacak
			entity.HasIndex(e => e.OccurredAtUtc);
		});

		modelBuilder.Entity<Alert>(entity =>
		{
			entity.Property(a => a.Message)
				  .HasMaxLength(250)
				  .IsRequired();

			entity.HasOne(a => a.Earthquake)
				  .WithOne(e => e.Alert)
				  .HasForeignKey<Alert>(a => a.EarthquakeId)
				  .OnDelete(DeleteBehavior.Cascade); //Ana kayda bağlı alttakiler de silinir.
		});

		modelBuilder.Entity<Subscriber>(entity =>
		{
			entity.Property(s => s.Email)
				  .HasMaxLength(254)
				  .IsRequired();

			entity.Property(s => s.Province)
				  .HasMaxLength(100);

			// Aynı e-posta iki kez abone olamaz
			entity.HasIndex(s => s.Email)
				  .IsUnique();

			// Linkteki kodla hızlı arama
			entity.HasIndex(s => s.ConfirmToken);
			entity.HasIndex(s => s.UnsubscribeToken);
		});
	}
}