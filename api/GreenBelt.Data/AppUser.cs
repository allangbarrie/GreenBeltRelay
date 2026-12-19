using Microsoft.AspNetCore.Identity;

namespace GreenBelt.Data;

/// <summary>A login: an administrator or a team captain. Uses the standard ASP.NET Identity tables.</summary>
public class AppUser : IdentityUser
{
    /// <summary>
    /// When the account holder was last emailed a link to choose their password. Accounts added from a team list
    /// have no password until then; the email is sent when an administrator presses Send invites.
    /// </summary>
    public DateTimeOffset? InvitedAt { get; set; }
}
