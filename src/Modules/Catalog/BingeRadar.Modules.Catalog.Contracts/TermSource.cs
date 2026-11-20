namespace BingeRadar.Modules.Catalog.Contracts;

/// <summary>Where a taxonomy term assignment came from. A provider re-import replaces only <see cref="Provider"/> terms.</summary>
public enum TermSource
{
    Provider,
    Ai,
    Editor,
}
