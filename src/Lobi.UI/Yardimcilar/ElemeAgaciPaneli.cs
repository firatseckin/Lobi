using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Eleme ağacını gösteren kaydırılabilir panel. Ağaç pencereden küçükse ortalanır, büyükse kaydırma çubukları çıkar.
/// Bir maç kutusuna çift tıklanınca <see cref="MacCiftTiklandi"/> olayı o maçın Id'siyle tetiklenir.
/// </summary>
public class ElemeAgaciPaneli : XtraScrollableControl
{
    private readonly Tuval _tuval;
    private ElemeTurnuvasi? _turnuva;
    private int? _seciliMac;

    public ElemeAgaciPaneli()
    {
        _tuval = new Tuval(this);
        Controls.Add(_tuval);
        Resize += (_, _) => Ortala();

        EventHandler temaDegisti = (_, _) => _tuval.Invalidate();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        Disposed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    /// <summary>Kutusuna çift tıklanan maçın Id'si.</summary>
    public event EventHandler<int>? MacCiftTiklandi;

    /// <summary>Kutusuna bir kez tıklanan maçın Id'si; seçimi göstermek <see cref="SeciliMac"/>'ı yazan ekrana aittir.</summary>
    public event EventHandler<int>? MacSecildi;

    /// <summary>Kutusu mor çerçeveyle gösterilen maç.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int? SeciliMac
    {
        get => _seciliMac;
        set
        {
            if (_seciliMac == value)
                return;
            _seciliMac = value;
            _tuval.Invalidate();
        }
    }

    public void Goster(ElemeTurnuvasi turnuva)
    {
        _turnuva = turnuva;
        var boyut = ElemeAgaciCizici.Boyut(turnuva.Katilimcilar.Count);
        _tuval.Size = new Size((int)Math.Ceiling(boyut.Width * Olcek), (int)Math.Ceiling(boyut.Height * Olcek));
        AutoScrollMinSize = _tuval.Size;
        Ortala();
        _tuval.Invalidate();
    }

    /// <summary>Ekran ölçeği (%100 = 1, %150 = 1.5). Ağaç 96 DPI'a göre tasarlandı.</summary>
    private float Olcek => DeviceDpi / 96f;

    private void Ortala()
    {
        int x = Math.Max(0, (ClientSize.Width - _tuval.Width) / 2);
        int y = Math.Max(0, (ClientSize.Height - _tuval.Height) / 2);
        _tuval.Location = new Point(x + AutoScrollPosition.X, y + AutoScrollPosition.Y);
    }

    /// <summary>Ağacın çizildiği iç yüzey.</summary>
    private sealed class Tuval : Control
    {
        private readonly ElemeAgaciPaneli _panel;
        private IReadOnlyList<AgacKutusu> _kutular = Array.Empty<AgacKutusu>();

        public Tuval(ElemeAgaciPaneli panel)
        {
            _panel = panel;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_panel._turnuva is null)
                return;
            e.Graphics.ScaleTransform(_panel.Olcek, _panel.Olcek);
            _kutular = ElemeAgaciCizici.Ciz(e.Graphics, Point.Empty, _panel._turnuva, AgacRenkleri.Temadan());

            // Seçim PDF'e de giden ağaç çizimine karışmaz, üstüne çizilir.
            if (_panel._seciliMac is int secili && _kutular.FirstOrDefault(k => k.MacId == secili) is { } kutu)
            {
                using var yol = CizimKontrolu.Yuvarlak(RectangleF.Inflate(kutu.Alan, 3, 3), 10);
                using var kalem = new Pen(TasarimRenkleri.Secili.MorMetin, 2f);
                e.Graphics.DrawPath(kalem, yol);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (KutuBul(e.Location)?.MacId is int macId)
                _panel.MacSecildi?.Invoke(_panel, macId);
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = KutuBul(e.Location)?.MacId is not null ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (KutuBul(e.Location)?.MacId is int macId)
                _panel.MacCiftTiklandi?.Invoke(_panel, macId);
            base.OnMouseDoubleClick(e);
        }

        /// <summary>Fare noktasını (ekran pikseli) ağaç koordinatına çevirip altındaki kutuyu bulur.</summary>
        private AgacKutusu? KutuBul(Point nokta)
        {
            float o = _panel.Olcek;
            var p = new PointF(nokta.X / o, nokta.Y / o);
            return _kutular.FirstOrDefault(k => k.Alan.Contains(Point.Round(p)));
        }
    }
}
