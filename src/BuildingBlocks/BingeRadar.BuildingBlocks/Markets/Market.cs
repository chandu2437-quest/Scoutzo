namespace BingeRadar.BuildingBlocks.Markets;

/// <summary>A country BingeRadar serves, with the content languages it focuses on there.</summary>
/// <param name="Country">ISO 3166-1 alpha-2, upper case (e.g. <c>US</c>, <c>IN</c>).</param>
/// <param name="Languages">ISO 639-1 codes, most relevant first.</param>
public sealed record Market(string Country, string Name, IReadOnlyList<string> Languages);
