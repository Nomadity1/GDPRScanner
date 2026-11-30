namespace GDPRScanner.Domain.Entities.Forms;

// Observed wording is kept separate from an inferred UI function, never a legal processing purpose.
public sealed record FormIdentification
{
    public string? Name { get; init; }
    public string? NameSource { get; init; }
    public string? Purpose { get; init; }
    public string? PurposeSource { get; init; }
    public string? Evidence { get; init; }
}
