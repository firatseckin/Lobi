namespace Lobi.Entities;

/// <summary>E-spor: skor kazanılan harita sayısıdır; istatistikler kill, death ve asisttir.</summary>
public sealed class EsporBransi : Brans
{
    public override string Ad => "E-spor";

    public override string SkorBirimi => "Harita";

    public override bool HaritaKullanir => true;

    public override bool GolOlayiKullanir => false;

    public override IReadOnlyList<IstatistikAlani> IstatistikAlanlari { get; } =
    [
        new("K", "Kill", YuksekIyi: true),
        new("D", "Death", YuksekIyi: false),
        new("A", "Asist", YuksekIyi: true)
    ];
}
