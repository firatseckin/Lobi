using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils;

namespace Lobi.UI.Formlar;

/// <summary>Turnuvaların listelendiği ekran. Çift tıklama turnuvanın fikstürünü açar.</summary>
public class TurnuvalarFormu : ListeFormu
{
    private const string TakimSayisiAlani = "TakimSayisi";
    private const string IlerlemeAlani = "Ilerleme";
    private readonly TurnuvaServisi _servis = new();

    public TurnuvalarFormu()
    {
        Text = "Turnuvalar";
        ButonuAdlandir(BtnYeni, "Yeni turnuva");
        ButonuAdlandir(BtnDuzenle, "Bilgiler");
        ButonEkle("Fikstür", Simgeler.Takvim, FiksturuAc);
        ButonEkle("Başvurular", "inbox", BasvurulariAc);
        ButonEkle("Duyuru yaz", "megaphone", DuyuruYaz);

        Gorunum.Columns.AddVisible(nameof(Turnuva.Ad), "Turnuva");
        Gorunum.Columns.AddVisible(nameof(Turnuva.FormatAdi), "Format");
        Gorunum.Columns.AddVisible("Oyun.Ad", "Oyun");

        var takim = Gorunum.Columns.AddVisible(TakimSayisiAlani, "Takım");
        takim.UnboundDataType = typeof(int);
        takim.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;

        var ilerleme = Gorunum.Columns.AddVisible(IlerlemeAlani, "Oynanan maç");
        ilerleme.UnboundDataType = typeof(string);
        ilerleme.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;

        Gorunum.Columns.AddVisible(nameof(Turnuva.Durum), "Durum");

        var baslangic = Gorunum.Columns.AddVisible(nameof(Turnuva.BaslangicTarihi), "Başlangıç");
        baslangic.DisplayFormat.FormatType = FormatType.DateTime;
        baslangic.DisplayFormat.FormatString = "dd.MM.yyyy";

        var odul = Gorunum.Columns.AddVisible(nameof(Turnuva.OdulHavuzu), "Ödül havuzu");
        odul.DisplayFormat.FormatType = FormatType.Numeric;
        odul.DisplayFormat.FormatString = Metinler.ParaBicimi;

        Gorunum.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not Turnuva turnuva)
                return;
            if (e.Column.FieldName == TakimSayisiAlani)
                e.Value = turnuva.Katilimcilar.Count;
            else if (e.Column.FieldName == IlerlemeAlani)
                e.Value = turnuva.Maclar.Count == 0
                    ? "Kayıtlar sürüyor"
                    : $"{turnuva.Maclar.Count(m => m.Durum == MacDurumu.Oynandi)} / {turnuva.Maclar.Count}";
        };
        Gorunum.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(Turnuva.Durum) && e.Value is TurnuvaDurumu durum)
                e.DisplayText = Metinler.Durum(durum);
        };
    }

    protected override void Yukle() => Izgara.DataSource = _servis.Listele();

    private protected override BosBilgi BosBilgisi() => new BosBilgi("trophy", "Henüz turnuva yok",
        "Lig ya da eleme kur: takımları seçersen fikstür hemen çıkar, \"Kayıtla topla\" dersen kaptanlar telefondan başvurur.",
        "Yeni turnuva", YeniKayit);

    protected override void SatiraCiftTiklandi() => FiksturuAc();

    protected override void YeniKayit()
    {
        using var form = new TurnuvaOlusturFormu();
        if (form.ShowDialog(this) != DialogResult.OK)
            return;

        VerileriYenile();
        KaydaOdaklan(form.OlusturulanId);
        OlusturulaniAc(ParentForm, this, form);
    }

    /// <summary>Yeni turnuvayı ekranlara duyurur ve açar: kayıtla kurulduysa başvuruları, yoksa fikstürü.</summary>
    internal static void OlusturulaniAc(Form? anaForm, Form kaynak, TurnuvaOlusturFormu form)
    {
        VeriOlaylari.Bildir(kaynak);
        if (form.Kayitla)
            BasvurularFormu.Ac(anaForm, form.OlusturulanId);
        else
            FiksturFormu.Ac(anaForm, form.OlusturulanId);
    }

    private void BasvurulariAc()
    {
        if (SeciliKayit<Turnuva>() is { } secili)
            BasvurularFormu.Ac(ParentForm, secili.Id);
    }

    private void DuyuruYaz()
    {
        if (SeciliKayit<Turnuva>() is { } secili)
            DuyuruFormu.Ac(ParentForm, secili.Id);
    }

    protected override void SeciliyiDuzenle()
    {
        if (SeciliKayit<Turnuva>() is not { } secili)
            return;

        using var form = new TurnuvaBilgiFormu(secili);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            VerileriYenile();
            VeriDegistiBildir();
        }
    }

    protected override void SeciliyiSil()
    {
        if (SeciliKayit<Turnuva>() is not { } secili)
            return;
        if (!Onayla($"{secili.Ad} turnuvası ve {secili.Maclar.Count} maçı silinecek. Takımlar silinmez. Emin misiniz?"))
            return;

        _servis.Sil(secili.Id);
        VerileriYenile();
        VeriDegistiBildir();
    }

    private void FiksturuAc()
    {
        if (SeciliKayit<Turnuva>() is { } secili)
            FiksturFormu.Ac(ParentForm, secili.Id);
    }
}
