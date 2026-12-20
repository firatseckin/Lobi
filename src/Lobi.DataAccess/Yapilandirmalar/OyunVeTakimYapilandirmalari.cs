using Lobi.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lobi.DataAccess.Yapilandirmalar;

internal class OyunYapilandirma : IEntityTypeConfiguration<Oyun>
{
    public void Configure(EntityTypeBuilder<Oyun> b)
    {
        b.ToTable("Oyunlar");
        b.Property(o => o.Ad).IsRequired().HasMaxLength(50);
        b.Property(o => o.Kisaltma).IsRequired().HasMaxLength(10);
        b.HasIndex(o => o.Ad).IsUnique();
    }
}

internal class TakimYapilandirma : IEntityTypeConfiguration<Takim>
{
    public void Configure(EntityTypeBuilder<Takim> b)
    {
        b.ToTable("Takimlar");
        b.Property(t => t.Ad).IsRequired().HasMaxLength(50);
        b.Property(t => t.Kisaltma).IsRequired().HasMaxLength(5);
        b.Property(t => t.RozetRengi).IsRequired().HasMaxLength(7);

        // Aynı oyunda iki takım aynı adı taşıyamaz; farklı oyunlarda aynı ad olabilir (örn. Team Solid).
        b.HasIndex(t => new { t.OyunId, t.Ad }).IsUnique();

        // Takımı olan bir oyun silinemez.
        b.HasOne(t => t.Oyun)
            .WithMany(o => o.Takimlar)
            .HasForeignKey(t => t.OyunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal class OyuncuYapilandirma : IEntityTypeConfiguration<Oyuncu>
{
    public void Configure(EntityTypeBuilder<Oyuncu> b)
    {
        b.ToTable("Oyuncular");
        b.Property(o => o.Nick).IsRequired().HasMaxLength(30);
        b.Property(o => o.Rol).HasMaxLength(20);

        // Takım silinirse oyuncuları da silinir.
        b.HasOne(o => o.Takim)
            .WithMany(t => t.Oyuncular)
            .HasForeignKey(o => o.TakimId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
