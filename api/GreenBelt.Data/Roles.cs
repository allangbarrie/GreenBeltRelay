namespace GreenBelt.Data;

/// <summary>The two kinds of login. Kept as constants so a typo becomes a compile error, not a security hole.</summary>
public static class Roles
{
    /// <summary>Race organisers: manage everything.</summary>
    public const string Administrator = "Administrator";

    /// <summary>Team captains: manage only the teams they captain.</summary>
    public const string Captain = "Captain";

    public static readonly IReadOnlyList<string> All = [Administrator, Captain];
}
