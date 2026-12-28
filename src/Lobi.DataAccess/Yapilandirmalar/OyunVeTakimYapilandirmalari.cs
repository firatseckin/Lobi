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
        b.Ignore(o => o.Brans); // Saklanan yalnızca BransTuru'dur; Brans ondan türetilir.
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

        // Aynı oyunda iki takım aynı adı taşıyamaz; farklı oyunlarda aynı ad olabilir (örn. Team Vitamin).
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
        b.Property(o => o.Biyografi).HasMaxLength(Oyuncu.BiyografiSiniri);

        // Takım silinirse oyuncuları da silinir.
        b.HasOne(o => o.Takim)
            .WithMany(t => t.Oyuncular)
            .HasForeignKey(o => o.TakimId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal class TransferKaydiYapilandirma : IEntityTypeConfiguration<TransferKaydi>
{
    public void Configure(EntityTypeBuilder<TransferKaydi> b)
    {
        b.ToTable("TransferKayitlari");
        b.Property(t => t.EskiTakimAdi).HasMaxLength(50);
        b.Property(t => t.YeniTakimAdi).IsRequired().HasMaxLength(50);
        b.Ignore(t => t.IlkKayitMi);

        // Oyuncu silinirse kariyer geçmişi de silinir.
        b.HasOne(t => t.Oyuncu)
            .WithMany(o => o.Transferler)
            .HasForeignKey(t => t.OyuncuId)
            .OnDelete(DeleteBehavior.Cascade);

        // Takım silinirse kayıt kalır, yalnızca bağlantısı kopar; takımın adı ayrıca saklanır.
        b.HasOne(t => t.EskiTakim)
            .WithMany()
            .HasForeignKey(t => t.EskiTakimId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne(t => t.YeniTakim)
            .WithMany()
            .HasForeignKey(t => t.YeniTakimId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasIndex(t => new { t.OyuncuId, t.Tarih });
    }
}
