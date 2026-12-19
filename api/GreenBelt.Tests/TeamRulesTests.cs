using GreenBelt.Domain;
using GreenBelt.Domain.Entities;

namespace GreenBelt.Tests;

public class TeamRulesTests
{
    static readonly TeamCategory Open = new() { Id = 1, Name = "Open" };
    static readonly TeamCategory Women = new() { Id = 2, Name = "Women", WomenOnly = true };
    static readonly TeamCategory Mixed = new() { Id = 3, Name = "Mixed", MinimumWomen = 2 };
    static readonly TeamCategory Veterans = new() { Id = 4, Name = "Veterans", MinimumAge = 35 };
    static readonly TeamCategory SuperVets = new() { Id = 5, Name = "Super Vets", MinimumAge = 55 };

    static TeamRules.Member Man(string name, int age = 0) => new(name, age == 0 ? "Senior Men" : $"V{age} Men", Sex.Male, age);
    static TeamRules.Member Woman(string name, int age = 0) => new(name, age == 0 ? "Senior Women" : $"V{age} Women", Sex.Female, age);

    [Fact]
    public void Describes_each_category_in_words()
    {
        Assert.Equal("Any sex, any age.", TeamRules.Describe(Open));
        Assert.Equal("Women only, any age.", TeamRules.Describe(Women));
        Assert.Equal("At least 2 women, any age.", TeamRules.Describe(Mixed));
        Assert.Equal("Any sex, every runner V35 or older.", TeamRules.Describe(Veterans));
        Assert.Equal("Any sex, every runner V55 or older.", TeamRules.Describe(SuperVets));
    }

    [Fact]
    public void Open_takes_anyone()
    {
        Assert.Empty(TeamRules.Check(Open, [Man("Alex"), Woman("Jo", 65)]));
    }

    [Fact]
    public void Women_teams_warn_about_each_man()
    {
        Assert.Empty(TeamRules.Check(Women, [Woman("Jo"), Woman("Sam", 45)]));
        Assert.Equal(
            ["Women teams are women only: Alex (Senior Men) and Chris (V45 Men) are not."],
            TeamRules.Check(Women, [Woman("Jo"), Man("Alex"), Man("Chris", 45)]));
    }

    [Fact]
    public void Mixed_teams_need_two_women()
    {
        Assert.Empty(TeamRules.Check(Mixed, [Man("Alex"), Woman("Jo"), Woman("Sam", 55)]));
        Assert.Equal(["Mixed teams need at least 2 women: this team has 1."], TeamRules.Check(Mixed, [Man("Alex"), Woman("Jo")]));
    }

    [Fact]
    public void Veteran_teams_need_everyone_in_a_V_category()
    {
        Assert.Empty(TeamRules.Check(Veterans, [Man("Alex", 35), Woman("Jo", 65)]));
        Assert.Equal(
            ["Veterans teams need every runner to be V35 or older: Sam (Senior Women) is not."],
            TeamRules.Check(Veterans, [Man("Alex", 35), Woman("Sam")]));
    }

    [Fact]
    public void Super_vet_teams_need_everyone_V55_or_older()
    {
        Assert.Empty(TeamRules.Check(SuperVets, [Man("Alex", 55), Woman("Jo", 65)]));
        Assert.Equal(
            ["Super Vets teams need every runner to be V55 or older: Chris (V45 Men) is not."],
            TeamRules.Check(SuperVets, [Man("Alex", 55), Man("Chris", 45)]));
    }

    [Fact]
    public void A_team_with_no_runners_yet_has_nothing_to_warn_about()
    {
        Assert.Empty(TeamRules.Check(Mixed, []));
    }
}
