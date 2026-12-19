using System.Net;
using System.Net.Http.Json;
using GreenBelt.Api.Contracts;
using GreenBelt.Api.Development;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GreenBelt.Tests.Api;

[Collection(ApiCollection.Name)]
public class TeamListImportTests(ApiFactory factory)
{
    // Unique per run, so the tests don't depend on each other's leftovers.
    static readonly string Run = Guid.NewGuid().ToString("N")[..6];

    [Fact]
    public async Task Preview_checks_every_row_and_saves_nothing()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var existing = (await admin.GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams"))!;
        var list = $"""
            Team,Category,Captain email
            Preview Harriers {Run},Open,new-{Run}@example.com
            Preview Joggers {Run},Women,{DevelopmentSeeder.CaptainEmail}
            Preview Ramblers {Run},Veterans,
            {existing[0].Name},Open,
            ,Open,
            Preview Bad {Run},Sprinters,
            Preview Email {Run},Open,not-an-email
            Preview Harriers {Run},Mixed,
            """;

        var response = await admin.PostAsJsonAsync("/api/events/1/teams/import/preview", new { text = list });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preview = (await response.Content.ReadFromJsonAsync<TeamImportPreviewDto>(ApiFactory.Json))!;

        Assert.Equal((3, 1, 4, 1), (preview.New, preview.Skipped, preview.Errors, preview.NewCaptains));
        var rows = preview.Rows.ToDictionary(r => r.Line);
        Assert.Equal(["Creates a captain account. Send the invite from Accounts when you're ready."], rows[2].Notes);
        Assert.True(rows[2].NewCaptain);
        Assert.Equal(["The captain already has an account."], rows[3].Notes);
        Assert.False(rows[3].NewCaptain);
        Assert.Equal(["No captain yet: one can be assigned later."], rows[4].Notes);
        Assert.Equal(TeamImportStatus.Skipped, rows[5].Status);
        Assert.Equal("No team name.", rows[6].Error);
        Assert.StartsWith("Unknown category \"Sprinters\". Use one of: Open, Women, Mixed, Veterans, Super Vets.", rows[7].Error);
        Assert.Equal("\"not-an-email\" isn't an email address.", rows[8].Error);
        Assert.Equal($"Preview Harriers {Run} is also on row 2.", rows[9].Error);

        // Each new team gets a whole free block of 15 numbers, in list order.
        var firsts = new[] { rows[2], rows[3], rows[4] }.Select(r => r.FirstBib!.Value).ToList();
        Assert.All(new[] { rows[2], rows[3], rows[4] }, r => Assert.Equal(r.FirstBib + 14, r.LastBib));
        Assert.Equal(firsts.Order(), firsts);

        var after = (await admin.GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams"))!;
        Assert.Equal(existing.Count, after.Count);
    }

    [Fact]
    public async Task Saving_adds_teams_bibs_and_captains_without_passwords_and_a_second_run_skips_them()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var email = $"captain-{Run}@example.com";
        var list = $"""
            Save Harriers {Run},Open,{email}
            Save Joggers {Run},Mixed,{email}
            Save Bad {Run},Nope,
            """;
        var teamIds = new List<int>();
        string? userId = null;

        try
        {
            var result = await (await admin.PostAsJsonAsync("/api/events/1/teams/import", new { text = list }))
                .Content.ReadFromJsonAsync<TeamImportResultDto>(ApiFactory.Json);
            Assert.Equal(new TeamImportResultDto(TeamsAdded: 2, CaptainsCreated: 1, Skipped: 0, Errors: 1), result);

            var teams = (await admin.GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams"))!
                .Where(t => t.Name.EndsWith(Run) && t.Name.StartsWith("Save ")).ToList();
            teamIds.AddRange(teams.Select(t => t.Id));
            Assert.Equal(2, teams.Count);
            var detail = (await admin.GetFromJsonAsync<TeamDetailDto>($"/api/teams/{teams[0].Id}"))!;
            Assert.Equal(15, detail.Bibs.Count);

            var user = (await admin.GetFromJsonAsync<List<UserDto>>("/api/users"))!.Single(u => u.Email == email);
            userId = user.Id;
            Assert.Equal(["Captain"], user.Roles);
            Assert.Equal(2, user.Teams.Count);
            Assert.False(user.HasPassword);
            Assert.Null(user.InvitedAt);

            // Importing the same list again changes nothing.
            var again = await (await admin.PostAsJsonAsync("/api/events/1/teams/import", new { text = list }))
                .Content.ReadFromJsonAsync<TeamImportResultDto>(ApiFactory.Json);
            Assert.Equal(new TeamImportResultDto(0, 0, 2, 1), again);
        }
        finally
        {
            foreach (var id in teamIds)
            {
                await admin.DeleteAsync($"/api/teams/{id}");
            }

            if (userId is not null)
            {
                await admin.DeleteAsync($"/api/users/{userId}");
            }
        }
    }

    [Fact]
    public async Task Invites_email_captains_without_a_password_once()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        var email = $"invite-{Run}@example.com";
        await admin.PostAsJsonAsync("/api/events/1/teams/import", new { text = $"Invite Harriers {Run},Open,{email}" });
        var teamId = (await admin.GetFromJsonAsync<List<TeamSummaryDto>>("/api/events/1/teams"))!.Single(t => t.Name == $"Invite Harriers {Run}").Id;
        var userId = (await admin.GetFromJsonAsync<List<UserDto>>("/api/users"))!.Single(u => u.Email == email).Id;

        try
        {
            factory.Emails.Sent.Clear();
            var sent = await (await admin.PostAsJsonAsync("/api/users/invites", new { userIds = (string[]?)null }))
                .Content.ReadFromJsonAsync<SendInvitesDto>(ApiFactory.Json);
            Assert.Equal(new SendInvitesDto(Sent: 1, AlreadyActive: 0, EmailWorking: true), sent);

            var (to, content) = Assert.Single(factory.Emails.Sent);
            Assert.Equal(email, to);
            Assert.Contains($"Invite Harriers {Run}", content.Text);
            Assert.Contains("/reset-password?email=", content.Text);
            Assert.Contains("The link works once, for 48 hours.", content.Text);
            Assert.NotNull((await admin.GetFromJsonAsync<List<UserDto>>("/api/users"))!.Single(u => u.Id == userId).InvitedAt);

            // "Send all" doesn't repeat invites, and accounts that have a password are left alone...
            var none = await (await admin.PostAsJsonAsync("/api/users/invites", new { userIds = (string[]?)null }))
                .Content.ReadFromJsonAsync<SendInvitesDto>(ApiFactory.Json);
            Assert.Equal(0, none!.Sent);
            var captainId = (await admin.GetFromJsonAsync<List<UserDto>>("/api/users"))!.Single(u => u.Email == DevelopmentSeeder.CaptainEmail).Id;

            // ...but asking for one by name resends it.
            var resent = await (await admin.PostAsJsonAsync("/api/users/invites", new { userIds = new[] { userId, captainId } }))
                .Content.ReadFromJsonAsync<SendInvitesDto>(ApiFactory.Json);
            Assert.Equal(new SendInvitesDto(1, 1, true), resent);
            Assert.Equal(2, factory.Emails.Sent.Count);
        }
        finally
        {
            await admin.DeleteAsync($"/api/teams/{teamId}");
            await admin.DeleteAsync($"/api/users/{userId}");
        }
    }

    [Fact]
    public async Task Only_admins_can_import_or_invite()
    {
        var captain = await factory.SignedInClientAsync(DevelopmentSeeder.CaptainEmail);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.PostAsJsonAsync("/api/events/1/teams/import/preview", new { text = "A,Open" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.PostAsJsonAsync("/api/events/1/teams/import", new { text = "A,Open" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await captain.PostAsJsonAsync("/api/users/invites", new { })).StatusCode);
    }

    [Fact]
    public async Task A_list_for_a_missing_event_or_one_too_long_is_refused()
    {
        var admin = await factory.SignedInClientAsync(DevelopmentSeeder.AdminEmail);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync("/api/events/9999/teams/import/preview", new { text = "A,Open" })).StatusCode);

        var tooMany = string.Join("\n", Enumerable.Range(1, 301).Select(i => $"Team {i},Open"));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/events/1/teams/import/preview", new { text = tooMany })).StatusCode);
    }

    [Fact]
    public void Password_links_including_invites_last_48_hours()
    {
        var options = factory.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;
        Assert.Equal(TimeSpan.FromHours(48), options.TokenLifespan);
    }
}
