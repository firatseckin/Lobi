using DevExpress.XtraEditors;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>Takım ve oyuncu listelerinin üst şeridi: solda oyun sekmeleri, sağda arama kutusu.</summary>
internal sealed class SuzmeSeridi : Control
{
    private const string Hepsi = "";

    private readonly SekmeSeridi _sekmeler = new();
    private readonly SearchControl _ara = new();
    private IReadOnlyList<(Oyun Oyun, int Sayi)> _oyunlar = [];
    private string _secili = Hepsi;
    private bool _temizleniyor;

    /// <param name="ipucu">Arama kutusu boşken yazan metin ("Takım ara").</param>
    public SuzmeSeridi(string ipucu)
    {
        SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = LogicalToDeviceUnits(56);
        _ara.Properties.NullValuePrompt = ipucu;
        _ara.Properties.AutoHeight = false;
        _ara.Properties.Appearance.Font = EkranOgeleri.GovdeYazisi();
        _ara.AccessibleName = ipucu;
        _ara.EditValueChanged += (_, _) => { if (!_temizleniyor) Degisti?.Invoke(); };
        _sekmeler.Secildi += kod =>
        {
            _secili = kod;
            SekmeleriGoster();
            Degisti?.Invoke();
        };
        Controls.AddRange(new Control[] { _sekmeler, _ara });
    }

    /// <summary>Kullanıcı sekme ya da arama değiştirdi.</summary>
    public event Action? Degisti;

    public string Aranan => _ara.Text;

    /// <summary>Seçili oyun; "Hepsi" seçiliyse null.</summary>
    public int? OyunId => int.TryParse(_secili, out int id) ? id : null;

    /// <param name="oyunlar">Listede kaydı olan oyunlar ve kayıt sayıları.</param>
    public void Goster(IReadOnlyList<(Oyun Oyun, int Sayi)> oyunlar)
    {
        _oyunlar = oyunlar;
        if (oyunlar.All(o => o.Oyun.Id != OyunId))
            _secili = Hepsi; // seçili oyunun son kaydı silindi
        SekmeleriGoster();
    }

    /// <summary>Aramayı ve oyun seçimini kaldırır; bütün kayıtlar yeniden görünür.</summary>
    public void Temizle()
    {
        _temizleniyor = true;
        try
        {
            _secili = Hepsi;
            _ara.Text = string.Empty;
        }
        finally
        {
            _temizleniyor = false;
        }

        SekmeleriGoster();
        Degisti?.Invoke();
    }

    /// <summary>Süzgece uyan kayıt yokken listenin yerinde görünecek açıklama ve "Aramayı temizle" düğmesi.</summary>
    /// <param name="tur">Aranan şey: "takım", "oyuncu".</param>
    public BosBilgi SonucYok(string tur)
    {
        string? oyun = _oyunlar.FirstOrDefault(o => o.Oyun.Id == OyunId).Oyun?.Ad;
        return new BosBilgi("search", $"Aramaya uyan {tur} yok",
            oyun is null ? $"\"{Aranan}\" hiçbir kayıtta geçmiyor." : $"\"{Aranan}\", {oyun} sekmesinde geçmiyor. Başka bir oyunda olabilir.",
            "Aramayı temizle", Temizle);
    }

    private void SekmeleriGoster()
    {
        SekmeleriDoldur(o => o.Ad);
        if (_sekmeler.IstenenGenislik > SekmeYeri)
            SekmeleriDoldur(o => o.Kisaltma); // dar pencere ya da çok oyun
        _sekmeler.Width = Math.Min(_sekmeler.IstenenGenislik, SekmeYeri);
    }

    private void SekmeleriDoldur(Func<Oyun, string> ad)
    {
        var sekmeler = _oyunlar.Select(o => new Sekme(o.Oyun.Id.ToString(), $"{ad(o.Oyun)}  {o.Sayi}"));
        _sekmeler.Goster([new Sekme(Hepsi, $"Hepsi  {_oyunlar.Sum(o => o.Sayi)}"), .. sekmeler], _secili, "Oyun");
    }

    private int SekmeYeri => Math.Max(0, _ara.Left - LogicalToDeviceUnits(5) - LogicalToDeviceUnits(12));

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        int ara = Math.Min(O(260), Width / 3);
        _ara.Bounds = new Rectangle(Width - ara, O(6), ara, O(36));
        _sekmeler.SetBounds(O(5), O(4), _sekmeler.Width, O(40));
        SekmeleriGoster();
    }
}
