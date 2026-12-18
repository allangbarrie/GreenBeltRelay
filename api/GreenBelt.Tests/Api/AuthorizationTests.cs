using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;

namespace GreenBelt.Tests.Api;

/// <summary>Who may do what. Each test names the rule it protects.</summary>
[Collection(ApiCollection.Name)]
public class AuthorizationTests(ApiFactory factory)
{
    const string Admin = DevelopmentSeeder.AdminEmail;
    const string Captain = DevelopmentSeeder.CaptainEmail;          // captains Riverside Runners 1 and 2
    const string OtherCaptain = DevelopmentSeeder.OtherCaptainEmail; // captains Hilltop Harriers

    async Task<int> TeamIdAsync(string name)
    {
        var teams = await factory.CreateClient().GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams");
        return teams!.Single(t => t.Name == name).Id;
    }

    static object NewRunner(string last = "Tester") => new { firstName = "Test", lastName = last, categoryId = 1 };

    // ---- The public can read results ----

    [Theory]
    [InlineData("/api/events")]
    [InlineData("/api/events/1/stages")]
    [InlineData("/api/events/1/teams")]
    [InlineData("/api/stages/1/results")]
    [InlineData("/api/categories")]
    public async Task Public_pages_need_no_sign_in(string url)
    {
        var response = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---- ...but can't change anything or see team details ----

    [Fact]
    public async Task Anonymous_users_cannot_create_events()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/events", new { name = "X", year = 2040, startDate = "2040-05-01" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_users_cannot_see_a_teams_runners()
    {
        var response = await factory.CreateClient().GetAsync($"/api/teams/{await TeamIdAsync("Hilltop Harriers")}");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Self_registration_is_disabled()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", new { email = "intruder@example.com", password = "Sneaky-Pass9" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Registration_is_not_advertised_in_the_api_docs()
    {
        var doc = await factory.CreateClient().GetStringAsync("/openapi/v1.json");
        Assert.DoesNotContain("/api/auth/register", doc);
        Assert.Contains("/api/auth/login", doc);
    }

    // ---- Signing in ----

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = Admin, password = "Wrong-Passw0rd" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_reports_roles_and_captained_teams()
    {
        var client = await factory.SignedInClientAsync(Captain);
        var me = await client.GetFromJsonAsync<CurrentUserDto>("/api/auth/me");

        Assert.Equal(Captain, me!.Email);
        Assert.Equal(["Captain"], me.Roles);
        Assert.Equal(["Riverside Runners 1", "Riverside Runners 2"], me.Teams.Select(t => t.Name));
    }

    [Fact]
    public async Task Cookie_sign_in_and_sign_out()
    {
        var client = factory.CreateClient(); // keeps cookies between requests, like a browser

        var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=true", new { email = Admin, password = DevelopmentSeeder.DevPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    // ---- Captains: only their own teams, and nothing admin ----

    [Fact]
    public async Task Captains_cannot_create_events()
    {
        var client = await factory.SignedInClientAsync(Captain);
        var response = await client.PostAsJsonAsync("/api/events", new { name = "X", year = 2041, startDate = "2041-05-01" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Captains_cannot_manage_accounts()
    {
        var client = await factory.SignedInClientAsync(Captain);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/users")).StatusCode);
    }

    [Fact]
    public async Task Captains_see_their_own_team_but_not_others()
    {
        var client = await factory.SignedInClientAsync(Captain);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/teams/{await TeamIdAsync("Riverside Runners 1")}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/teams/{await TeamIdAsync("Hilltop Harriers")}")).StatusCode);
    }

    [Fact]
    public async Task Captains_add_runners_to_their_own_team_only()
    {
        var client = await factory.SignedInClientAsync(Captain);

        var own = await client.PostAsJsonAsync($"/api/teams/{await TeamIdAsync("Riverside Runners 2")}/runners", NewRunner());
        Assert.Equal(HttpStatusCode.Created, own.StatusCode);

        var other = await client.PostAsJsonAsync($"/api/teams/{await TeamIdAsync("Hilltop Harriers")}/runners", NewRunner());
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
    }

    [Fact]
    public async Task Captains_cannot_edit_or_delete_another_teams_runner()
    {
        var other = await factory.SignedInClientAsync(OtherCaptain);
        var hilltop = await other.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{await TeamIdAsync("Hilltop Harriers")}");
        var runnerId = hilltop!.Runners[0].Id;

        var client = await factory.SignedInClientAsync(Captain);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/runners/{runnerId}", NewRunner("Hijacked"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/runners/{runnerId}")).StatusCode);
    }

    [Fact]
    public async Task Captains_cannot_delete_teams_even_their_own()
    {
        var client = await factory.SignedInClientAsync(Captain);
        var response = await client.DeleteAsync($"/api/teams/{await TeamIdAsync("Riverside Runners 1")}");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---- Administrators ----

    [Fact]
    public async Task Admins_can_see_any_team()
    {
        var client = await factory.SignedInClientAsync(Admin);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/teams/{await TeamIdAsync("Hilltop Harriers")}")).StatusCode);
    }

    [Fact]
    public async Task Admin_creates_a_captain_and_assigns_a_team()
    {
        var admin = await factory.SignedInClientAsync(Admin);
        var created = await admin.PostAsJsonAsync("/api/users", new { email = "new.captain@example.com", password = "Fresh-Start9", role = "Captain" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var user = await created.Content.ReadFromJsonAsync<UserDto>();

        var teamId = await TeamIdAsync("Meadow Milers");
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/teams/{teamId}/captain", new { userId = user!.Id })).StatusCode);

        var captain = await factory.SignedInClientAsync("new.captain@example.com", "Fresh-Start9");
        Assert.Equal(HttpStatusCode.OK, (await captain.GetAsync($"/api/teams/{teamId}")).StatusCode);
    }

    [Theory]
    [InlineData("short1A")]          // too short
    [InlineData("alllowercase9")]    // no capital
    [InlineData("Weak-Pass123")]     // contains 123
    [InlineData("Weakling-Pass9")]   // contains the user name "weakling"
    public async Task Weak_passwords_are_refused(string password)
    {
        var admin = await factory.SignedInClientAsync(Admin);
        var response = await admin.PostAsJsonAsync("/api/users", new { email = "weakling@example.com", password, role = "Captain" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Admins_cannot_delete_themselves()
    {
        var admin = await factory.SignedInClientAsync(Admin);
        var me = await admin.GetFromJsonAsync<CurrentUserDto>("/api/auth/me");
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/users/{me!.Id}")).StatusCode);
    }

    [Fact]
    public async Task Accounts_lock_after_five_wrong_passwords()
    {
        var admin = await factory.SignedInClientAsync(Admin);
        await admin.PostAsJsonAsync("/api/users", new { email = "forgetful@example.com", password = "Right-Pass9", role = "Captain" });

        var client = factory.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            await client.PostAsJsonAsync("/api/auth/login", new { email = "forgetful@example.com", password = "Wrong-Pass9" });
        }

        var correct = await client.PostAsJsonAsync("/api/auth/login", new { email = "forgetful@example.com", password = "Right-Pass9" });
        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
    }
}
