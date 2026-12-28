using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace Lobi.UI.Formlar;

/// <summary>Oyunların listelendiği ekran.</summary>
public class OyunlarFormu : ListeFormu
{
    private readonly OyunServisi _servis = new();

    public OyunlarFormu()
    {
        Text = "Oyunlar";
        ButonuAdlandir(BtnYeni, "Oyun ekle");

        Gorunum.Columns.AddVisible(nameof(Oyun.Ad), "Oyun");
        Gorunum.Columns.AddVisible(nameof(Oyun.Kisaltma), "Kısaltma");
        SayiSutunu(nameof(Oyun.TakimBasinaOyuncu), "Takım başına oyuncu", baglantisiz: false);
        SayiSutunu("TakimSayisi", "Takım sayısı", baglantisiz: true);
        SayiSutunu("TurnuvaSayisi", "Turnuva sayısı", baglantisiz: true);

        Gorunum.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not Oyun oyun)
                return;
            e.Value = e.Column.FieldName switch
            {
                "TakimSayisi" => oyun.Takimlar.Count,
                "TurnuvaSayisi" => oyun.Turnuvalar.Count,
                _ => e.Value
            };
        };
    }

    protected override void Yukle() => Izgara.DataSource = _servis.Listele();

    private protected override BosBilgi BosBilgisi() => new BosBilgi("gamepad-2", "Henüz oyun yok",
        "E-spor ya da saha sporu: her takım ve turnuva bir oyuna bağlıdır, bu yüzden ilk iş oyunu eklemek.", "Oyun ekle", YeniKayit);

    protected override void YeniKayit()
    {
        using var form = new OyunDuzenleFormu(null);
        if (form.ShowDialog(this) == DialogResult.OK)
            Degisti();
    }

    protected override void SeciliyiDuzenle()
    {
        if (SeciliKayit<Oyun>() is not { } secili)
            return;

        using var form = new OyunDuzenleFormu(_servis.Getir(secili.Id));
        if (form.ShowDialog(this) == DialogResult.OK)
            Degisti();
    }

    protected override void SeciliyiSil()
    {
        if (SeciliKayit<Oyun>() is not { } secili || !Onayla($"{secili.Ad} oyunu silinsin mi?"))
            return;

        _servis.Sil(secili.Id);
        Degisti();
    }

    private void Degisti()
    {
        VerileriYenile();
        VeriDegistiBildir();
    }

    private void SayiSutunu(string alan, string baslik, bool baglantisiz)
    {
        var sutun = Gorunum.Columns.AddVisible(alan, baslik);
        if (baglantisiz)
            sutun.UnboundDataType = typeof(int);
        sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
    }
}
