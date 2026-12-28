namespace Lobi.Entities;

/// <summary>Başvurudaki bir oyuncu; alanları <see cref="Oyuncu"/> ile aynı kurallarla doğrulanır.</summary>
public class BasvuruOyuncusu
{
    private string _nick = string.Empty;
    private string? _rol;

    public int Id { get; set; }

    public int BasvuruId { get; set; }

    /// <summary>Örnek paketle mi geldi; örnek başvuruya telefondan katılan oyuncuda false.</summary>
    public bool Ornek { get; set; }

    public string Nick
    {
        get => _nick;
        set => _nick = Dogrula.BosOlamaz(value, "Nick", Oyuncu.NickSiniri);
    }

    /// <summary>Oyundaki rolü; boş bırakılabilir.</summary>
    public string? Rol
    {
        get => _rol;
        set => _rol = string.IsNullOrWhiteSpace(value) ? null : Dogrula.BosOlamaz(value, "Rol", Oyuncu.RolSiniri);
    }
}
