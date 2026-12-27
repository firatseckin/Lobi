using Lobi.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lobi.DataAccess.Yapilandirmalar;

internal class ErisimAnahtariYapilandirma : IEntityTypeConfiguration<ErisimAnahtari>
{
    public void Configure(EntityTypeBuilder<ErisimAnahtari> b)
    {
        b.ToTable("ErisimAnahtarlari");
        b.Property(a => a.Anahtar).IsRequired().HasMaxLength(ErisimAnahtari.AnahtarSiniri);
        b.Property(a => a.Tur).HasConversion<string>().HasMaxLength(15);
        b.HasIndex(a => a.Anahtar).IsUnique();

        // Bağlı olduğu kayıt silinen anahtar da silinir: hedefsiz kalan bir bağlantı açık kalmasın.
        b.HasOne<Turnuva>()
            .WithMany()
            .HasForeignKey(a => a.TurnuvaId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Takim>()
            .WithMany()
            .HasForeignKey(a => a.TakimId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Mac>()
            .WithMany()
            .HasForeignKey(a => a.MacId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Basvuru>()
            .WithMany()
            .HasForeignKey(a => a.BasvuruId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal class TaraftarOyuYapilandirma : IEntityTypeConfiguration<TaraftarOyu>
{
    public void Configure(EntityTypeBuilder<TaraftarOyu> b)
    {
        b.ToTable("TaraftarOylari");
        b.Property(o => o.CihazKimligi).IsRequired().HasMaxLength(TaraftarOyu.CihazKimligiSiniri);
        b.Property(o => o.Tur).HasConversion<string>().HasMaxLength(10);

        // Bir cihaz bir maçta her oy türünden yalnızca bir kez oy kullanır.
        b.HasIndex(o => new { o.MacId, o.CihazKimligi, o.Tur }).IsUnique();

        b.HasOne<Mac>()
            .WithMany()
            .HasForeignKey(o => o.MacId)
            .OnDelete(DeleteBehavior.Cascade);

        // Seçilen takım ya da oyuncu silinirse oyun bir anlamı kalmaz; silinir.
        b.HasOne<Takim>()
            .WithMany()
            .HasForeignKey(o => o.TakimId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Oyuncu>()
            .WithMany()
            .HasForeignKey(o => o.OyuncuId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal class TepkiSayaciYapilandirma : IEntityTypeConfiguration<TepkiSayaci>
{
    public void Configure(EntityTypeBuilder<TepkiSayaci> b)
    {
        b.ToTable("TepkiSayaclari");
        b.HasKey(s => new { s.MacId, s.Emoji });
        b.Property(s => s.Emoji).HasMaxLength(TepkiSayaci.EmojiSiniri);

        b.HasOne<Mac>()
            .WithMany()
            .HasForeignKey(s => s.MacId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal class BasvuruYapilandirma : IEntityTypeConfiguration<Basvuru>
{
    public void Configure(EntityTypeBuilder<Basvuru> b)
    {
        b.ToTable("Basvurular");
        b.Property(v => v.TakimAdi).IsRequired().HasMaxLength(Takim.AdSiniri);
        b.Property(v => v.Kisaltma).IsRequired().HasMaxLength(Takim.KisaltmaSiniri);
        b.Property(v => v.RozetRengi).IsRequired().HasMaxLength(7);
        b.Property(v => v.Durum).HasConversion<string>().HasMaxLength(15);

        b.HasOne<Turnuva>()
            .WithMany()
            .HasForeignKey(v => v.TurnuvaId)
            .OnDelete(DeleteBehavior.Cascade);

        // Takım silinirse başvuru kalır, yalnızca bağlantısı kopar; takımın adı başvuruda da yazılıdır.
        b.HasOne<Takim>()
            .WithMany()
            .HasForeignKey(v => v.MevcutTakimId)
            .OnDelete(DeleteBehavior.SetNull);

        b.HasMany(v => v.Oyuncular)
            .WithOne()
            .HasForeignKey(o => o.BasvuruId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal class BasvuruOyuncusuYapilandirma : IEntityTypeConfiguration<BasvuruOyuncusu>
{
    public void Configure(EntityTypeBuilder<BasvuruOyuncusu> b)
    {
        b.ToTable("BasvuruOyunculari");
        b.Property(o => o.Nick).IsRequired().HasMaxLength(Oyuncu.NickSiniri);
        b.Property(o => o.Rol).HasMaxLength(Oyuncu.RolSiniri);
    }
}
