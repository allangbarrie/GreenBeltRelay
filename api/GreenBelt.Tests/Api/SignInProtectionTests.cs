using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using GreenBelt.Api.Development;
using GreenBelt.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GreenBelt.Tests.Api;

/// <summary>Administrators' emailed sign-in codes, the per-address limit and account lockout.</summary>
[Collection(ApiCollection.Name)]
public class SignInProtectionTests(ApiFactory factory)
{
    const string Password = DevelopmentSeeder.DevPassword;

    /// <summary>The app as it runs for real: codes for admins, and a high limit so these tests don't hit it.</summary>
    WebApplicationFactory<Program> WithTwoFactor() =>
        factory.WithWebHostBuilder(b => b.UseSetting("SignInProtection:AdminTwoFactor", "true"));

    static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password = Password, bool cookies = false) =>
        client.PostAsJsonAsync($"/api/auth/login{(cookies ? "?useCookies=true" : "")}", new { email, password });

    static async Task<string?> ProblemDetailAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>())?.Detail;

    /// <summary>The newest sign-in code emailed to an address.</summary>
    string LatestCode(string email)
    {
        lock (factory.Emails.Sent)
        {
            var mail = factory.Emails.Sent.Last(m => m.To == email && m.Content.Subject.Contains("sign-in code"));
            return Regex.Match(mail.Content.Text, @"\b\d{6}\b").Value;
        }
    }

    [Fact]
    public async Task An_administrators_password_alone_does_not_sign_in()
    {
        var client = WithTwoFactor().CreateClient();

        var login = await LoginAsync(client, DevelopmentSeeder.AdminEmail);

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("RequiresTwoFactor", await ProblemDetailAsync(login));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task The_emailed_code_finishes_an_administrators_sign_in()
    {
        var client = WithTwoFactor().CreateClient();
        await LoginAsync(client, DevelopmentSeeder.AdminEmail);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/two-factor/send-code", null)).StatusCode);
        var code = LatestCode(DevelopmentSeeder.AdminEmail);
        Assert.Matches(@"^\d{6}$", code);

        // A wrong code is refused...
        var wrong = await client.PostAsJsonAsync("/api/auth/two-factor/verify", new { code = code == "000000" ? "111111" : "000000" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal("InvalidCode", await ProblemDetailAsync(wrong));

        // ...the right one gives a token that works on admin pages.
        var verify = await client.PostAsJsonAsync("/api/auth/two-factor/verify", new { code });
        verify.EnsureSuccessStatusCode();
        var token = await verify.Content.ReadFromJsonAsync<ApiFactory.TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task A_trusted_device_skips_the_code_next_time()
    {
        var client = WithTwoFactor().CreateClient(); // keeps cookies, like a browser
        await LoginAsync(client, DevelopmentSeeder.AdminEmail, cookies: true);
        await client.PostAsync("/api/auth/two-factor/send-code", null);
        var verify = await client.PostAsJsonAsync("/api/auth/two-factor/verify?useCookies=true", new { code = LatestCode(DevelopmentSeeder.AdminEmail), trustDevice = true });
        verify.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users")).StatusCode);

        await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, DevelopmentSeeder.AdminEmail, cookies: true)).StatusCode);
    }

    [Fact]
    public async Task Captains_sign_in_with_just_their_password()
    {
        var login = await LoginAsync(WithTwoFactor().CreateClient(), DevelopmentSeeder.CaptainEmail);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task No_code_is_sent_without_the_password_step()
    {
        var response = await WithTwoFactor().CreateClient().PostAsync("/api/auth/two-factor/send-code", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Too_many_attempts_from_one_address_are_refused_for_a_minute()
    {
        var client = factory.WithWebHostBuilder(b => b.UseSetting("SignInProtection:AttemptsPerMinute", "3")).CreateClient();

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, "nobody@example.com", "Wrong-Password1")).StatusCode);
        }

        var refused = await LoginAsync(client, DevelopmentSeeder.CaptainEmail); // even the right password
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.NotNull(refused.Headers.RetryAfter);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/forgotPassword", new { email = "x@example.com" })).StatusCode);

        // Public pages aren't limited.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/events")).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        const string email = "lockout-test@example.com";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.CreateAsync(new AppUser { UserName = email, Email = email, EmailConfirmed = true }, Password);
        }

        var client = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(client, email, "Wrong-Password1");
        }

        var locked = await LoginAsync(client, email); // the right password, too late
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal("LockedOut", await ProblemDetailAsync(locked));
    }
}
