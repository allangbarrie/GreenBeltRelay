using GreenBelt.Domain;
using GreenBelt.Domain.Entities;

namespace GreenBelt.Tests;

public class TeamEligibilityTests
{
    // A short race: stages 1-3 on Saturday, 4-6 on Sunday, three runners (bibs 1-3).
    static readonly int[] Saturday = [1, 2, 3];

    static EligibilityEntry Entry(int stage, int? bib, bool dnf = false, string? runner = null) =>
        new(stage, stage <= 3 ? RaceDay.Saturday : RaceDay.Sunday, bib, runner, dnf);

    static string? Check(params EligibilityEntry[] entries) => TeamEligibility.Check(entries, Saturday);

    [Fact]
    public void Everyone_running_one_stage_each_day_is_eligible() =>
        Assert.Null(Check(Entry(1, 1), Entry(2, 2), Entry(3, 3), Entry(4, 3), Entry(5, 1), Entry(6, 2)));

    [Fact]
    public void Partway_through_with_nothing_wrong_is_eligible() => Assert.Null(Check(Entry(1, 1), Entry(2, 2)));

    [Fact]
    public void No_runner_on_a_stage_is_not_eligible() =>
        Assert.Equal("No runner on stage 2", Check(Entry(1, 1), Entry(2, null), Entry(3, 3)));

    [Fact]
    public void A_runner_who_didnt_finish_is_not_eligible() =>
        Assert.Equal("Sam Jones (bib 2) didn't finish stage 2", Check(Entry(1, 1), Entry(2, 2, dnf: true, runner: "Sam Jones")));

    [Fact]
    public void A_runner_on_two_stages_the_same_day_is_not_eligible() =>
        Assert.Equal("Bib 1 ran stages 1 and 3 on Saturday", Check(Entry(1, 1), Entry(2, 2), Entry(3, 1)));

    [Fact]
    public void A_sunday_runner_who_didnt_run_on_saturday_is_not_eligible() =>
        Assert.Equal("Bib 4 ran stage 5 without running a Saturday stage", Check(Entry(1, 1), Entry(2, 2), Entry(3, 3), Entry(4, 1), Entry(5, 4)));

    [Fact]
    public void A_sunday_runner_isnt_judged_while_a_saturday_result_is_missing() =>
        Assert.Null(Check(Entry(1, 1), Entry(2, 2), Entry(4, 3)));

    [Fact]
    public void The_earliest_reason_is_given() =>
        Assert.Equal("No runner on stage 1", Check(Entry(1, null), Entry(2, 2, dnf: true)));
}
