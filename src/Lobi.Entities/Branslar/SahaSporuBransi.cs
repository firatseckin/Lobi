namespace Lobi.Entities;

/// <summary>Saha sporu (halı saha): skor atılan gol sayısıdır; istatistikler gol ve asisttir.</summary>
public sealed class SahaSporuBransi : Brans
{
    public override string Ad => "Saha sporu";

    public override string SkorBirimi => "Gol";

    public override bool HaritaKullanir => false;

    public override bool GolOlayiKullanir => true;

    public override IReadOnlyList<IstatistikAlani> IstatistikAlanlari { get; } =
    [
        new("G", "Gol", YuksekIyi: true),
        new("A", "Asist", YuksekIyi: true)
    ];
}
