using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Data;
using DevExpress.Utils;

namespace Lobi.UI.Formlar;

/// <summary>Tüm turnuvaların maçları tek listede; turnuvaya göre gruplanır, buradan da sonuç girilir.</summary>
public class MaclarFormu : ListeFormu
{
    private const string TurAlani = "TurAdi";
    private const string SkorAlani = "Skor";
    private readonly MacServisi _servis = new();

    public MaclarFormu()
    {
        Text = "Maçlar";
        ButonuKaldir(BtnYeni);
        ButonuAdlandir(BtnDuzenle, "Sonuç gir", Simgeler.Onayla);
        ButonuAdlandir(BtnSil, "Sonucu sil");
        ButonEkle("Canlı panel", "monitor-play", CanliPaneliAc);
        ButonEkle("Fikstür", Simgeler.Takvim, FiksturuAc);

        var turnuva = Gorunum.Columns.AddField("Turnuva.Ad");
        turnuva.Caption = "Turnuva";
        turnuva.GroupIndex = 0;

        // Tur içinde maç sırası korunur.
        var turNo = Gorunum.Columns.AddField(nameof(Mac.Tur));
        turNo.SortOrder = ColumnSortOrder.Ascending;
        turNo.SortIndex = 0;
        var eslesme = Gorunum.Columns.AddField(nameof(Mac.EslesmeNo));
        eslesme.SortOrder = ColumnSortOrder.Ascending;
        eslesme.SortIndex = 1;

        var tur = Gorunum.Columns.AddVisible(TurAlani, "Tur");
        tur.UnboundDataType = typeof(string);
        tur.OptionsColumn.AllowSort = DefaultBoolean.False;

        var tarih = Gorunum.Columns.AddVisible(nameof(Mac.Tarih), "Tarih");
        tarih.DisplayFormat.FormatType = FormatType.DateTime;
        tarih.DisplayFormat.FormatString = "dd.MM.yyyy HH:mm";

        var takim1 = Gorunum.Columns.AddVisible("Takim1.Ad", "Takım 1");
        takim1.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
        takim1.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;

        var skor = Gorunum.Columns.AddVisible(SkorAlani, "Skor");
        skor.UnboundDataType = typeof(string);
        skor.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        skor.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
        skor.AppearanceCell.Font = new Font("Segoe UI Semibold", 10f);

        Gorunum.Columns.AddVisible("Takim2.Ad", "Takım 2");
        Gorunum.Columns.AddVisible("Turnuva.Oyun.Kisaltma", "Oyun");
        Gorunum.Columns.AddVisible(nameof(Mac.Durum), "Durum");

        Gorunum.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not Mac mac)
                return;
            if (e.Column.FieldName == TurAlani)
                e.Value = mac.Turnuva.TurAdi(mac.Tur);
            else if (e.Column.FieldName == SkorAlani)
                e.Value = Metinler.Skor(mac);
        };
        Gorunum.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column.FieldName == nameof(Mac.Durum) && e.Value is MacDurumu durum)
                e.DisplayText = Metinler.Durum(durum);
        };
        Gorunum.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName is SkorAlani or nameof(Mac.Durum) && Gorunum.GetRow(e.RowHandle) is Mac { Durum: MacDurumu.Canli })
            {
                e.Appearance.ForeColor = TasarimRenkleri.Secili.CanliMetin;
                e.Appearance.FontStyleDelta = FontStyle.Bold;
                return;
            }

            if (Gorunum.GetRow(e.RowHandle) is not Mac { Kazanan: { } kazanan } mac)
                return;
            if ((e.Column.FieldName == "Takim1.Ad" && kazanan.Id == mac.Takim1Id) ||
                (e.Column.FieldName == "Takim2.Ad" && kazanan.Id == mac.Takim2Id))
                e.Appearance.FontStyleDelta = FontStyle.Bold;
        };
    }

    protected override void Yukle() => Izgara.DataSource = _servis.Listele();

    private protected override BosBilgi BosBilgisi() => new BosBilgi(Simgeler.Takvim, "Henüz maç yok",
        "Maçları Lobi çıkarır: turnuva kurulunca ya da kayıtları kapanınca fikstürdeki bütün maçlar burada sıralanır.",
        "Turnuvalara git", () => (ParentForm as AnaForm)?.EkranAc<TurnuvalarFormu>());

    protected override void SeciliyiDuzenle()
    {
        if (SeciliKayit<Mac>() is { } mac)
            SonucIslemleri.SonucGir(this, mac.Id, VerileriYenile);
    }

    protected override void SeciliyiSil()
    {
        if (SeciliKayit<Mac>() is { } mac)
            SonucIslemleri.SonucuSil(this, mac.Id, mac.ToString(), mac.Turnuva is ElemeTurnuvasi, VerileriYenile);
    }

    /// <summary>Paneli açar; başlamamış maç orada "Canlı başlat" ile başlatılır.</summary>
    private void CanliPaneliAc()
    {
        if (SeciliKayit<Mac>() is { } mac)
            CanliMacFormu.Ac(ParentForm, mac.Id);
    }

    private void FiksturuAc()
    {
        if (SeciliKayit<Mac>() is { } mac)
            FiksturFormu.Ac(ParentForm, mac.TurnuvaId);
    }
}
