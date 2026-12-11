namespace RYAP.Core;

/// <summary>Who sent the last joke from this browser, remembered to fill in the next one.</summary>
public sealed record Teller(string Email, string Name, string Location);
