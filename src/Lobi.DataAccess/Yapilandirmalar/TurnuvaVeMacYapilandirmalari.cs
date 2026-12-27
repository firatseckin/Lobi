using Lobi.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lobi.DataAccess.Yapilandirmalar;

internal class TurnuvaYapilandirma : IEntityTypeConfiguration<Turnuva>
{
    public void Configure(EntityTypeBuilder<Turnuva> b)
    {
        b.ToTable("Turnuvalar");

        // Tablo başına hiyerarşi (TPH): Lig ve Eleme turnuvaları tek tabloda,
        // "Format" sütunuyla ayrılır.
        b.HasDiscriminator<string>("Format")
            .HasValue<LigTurnuvasi>("Lig")
            .HasValue<ElemeTurnuvasi>("Eleme");
        b.Property<string>("Format").HasMaxLength(10);

        b.Property(t => t.Ad).IsRequired().HasMaxLength(80);
        b.Property(t => t.Durum).HasConversion<string>().HasMaxLength(20);

        b.HasOne(t => t.Oyun)
            .WithMany(o => o.Turnuvalar)
            .HasForeignKey(t => t.OyunId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal class TurnuvaTakimYapilandirma : IEntityTypeConfiguration<TurnuvaTakim>
{
    public void Configure(EntityTypeBuilder<TurnuvaTakim> b)
    {
        b.ToTable("TurnuvaTakimlari");
        b.HasKey(tt => new { tt.TurnuvaId, tt.TakimId });

        b.HasOne(tt => tt.Turnuva)
            .WithMany(t => t.Katilimcilar)
            .HasForeignKey(tt => tt.TurnuvaId)
            .OnDelete(DeleteBehavior.Cascade);

        // Bir turnuvada yer alan takım silinemez.
        b.HasOne(tt => tt.Takim)
            .WithMany(t => t.Turnuvalari)
            .HasForeignKey(tt => tt.TakimId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal class MacYapilandirma : IEntityTypeConfiguration<Mac>
{
    public void Configure(EntityTypeBuilder<Mac> b)
    {
        b.ToTable("Maclar", t =>
        {
            t.HasCheckConstraint("CK_Maclar_FarkliTakimlar", "Takim1Id <> Takim2Id");
            t.HasCheckConstraint("CK_Maclar_SkorNegatifOlamaz", "(Skor1 IS NULL OR Skor1 >= 0) AND (Skor2 IS NULL OR Skor2 >= 0)");
        });

        b.Property(m => m.Durum).HasConversion<string>().HasMaxLength(20);
        b.Property(m => m.AiOzet).HasMaxLength(2000);
        b.Ignore(m => m.Kazanan);
        b.Ignore(m => m.BerabereMi);

        b.HasOne(m => m.Turnuva)
            .WithMany(t => t.Maclar)
            .HasForeignKey(m => m.TurnuvaId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne(m => m.Takim1)
            .WithMany()
            .HasForeignKey(m => m.Takim1Id)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(m => m.Takim2)
            .WithMany()
            .HasForeignKey(m => m.Takim2Id)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(m => m.AiTahmin).HasMaxLength(1000);
        b.Ignore(m => m.TahminVar);
        b.Ignore(m => m.TahminKazananiBildi);
        b.Ignore(m => m.TahminSkoruBildi);

        // MVP oyuncusu silinirse maç kalır, MVP boşalır.
        b.HasOne(m => m.MvpOyuncu)
            .WithMany()
            .HasForeignKey(m => m.MvpOyuncuId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasIndex(m => new { m.TurnuvaId, m.Tur });

        b.Property(m => m.YayinBaglantisi).HasMaxLength(Mac.YayinBaglantisiSiniri);
        b.Ignore(m => m.CanliSkor);
    }
}

internal class MacOlayiYapilandirma : IEntityTypeConfiguration<MacOlayi>
{
    public void Configure(EntityTypeBuilder<MacOlayi> b)
    {
        b.ToTable("MacOlaylari");
        b.Property(o => o.Tur).HasConversion<string>().HasMaxLength(10);
        b.Property(o => o.HaritaAdi).HasMaxLength(40);

        b.HasOne<Mac>()
            .WithMany(m => m.Olaylar)
            .HasForeignKey(o => o.MacId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Takim>()
            .WithMany()
            .HasForeignKey(o => o.TakimId)
            .OnDelete(DeleteBehavior.Restrict);

        // Oyuncu silinirse gol skorda kalır, yalnızca adı boşalır.
        b.HasOne<Oyuncu>()
            .WithMany()
            .HasForeignKey(o => o.OyuncuId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasOne<Oyuncu>()
            .WithMany()
            .HasForeignKey(o => o.AsistOyuncuId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

internal class OyuncuMacIstatistigiYapilandirma : IEntityTypeConfiguration<OyuncuMacIstatistigi>
{
    public void Configure(EntityTypeBuilder<OyuncuMacIstatistigi> b)
    {
        b.ToTable("OyuncuMacIstatistikleri");
        b.HasKey(i => new { i.MacId, i.OyuncuId });

        b.HasOne<Mac>()
            .WithMany()
            .HasForeignKey(i => i.MacId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Oyuncu>()
            .WithMany()
            .HasForeignKey(i => i.OyuncuId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
