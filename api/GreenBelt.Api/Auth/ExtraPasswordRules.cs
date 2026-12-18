using GreenBelt.Data;
using Microsoft.AspNetCore.Identity;

namespace GreenBelt.Api.Auth;

/// <summary>
/// Password rules on top of Identity's built-in length/character rules (configured in AuthSetup).
/// Carried over from the old app's CustomPasswordPolicy.
/// </summary>
public class ExtraPasswordRules : IPasswordValidator<AppUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
    {
        var errors = new List<IdentityError>();
        password ??= "";

        var localPart = (user.Email ?? user.UserName ?? "").Split('@')[0];
        if (localPart.Length >= 3 && password.Contains(localPart, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(new IdentityError { Code = "PasswordContainsUserName", Description = "Password cannot contain your user name." });
        }

        if (password.Contains("123", StringComparison.Ordinal))
        {
            errors.Add(new IdentityError { Code = "PasswordContainsSequence", Description = "Password cannot contain the sequence 123." });
        }

        return Task.FromResult(errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed([.. errors]));
    }
}
