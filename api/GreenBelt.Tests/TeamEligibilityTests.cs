using GreenBelt.Domain;
using GreenBelt.Domain.Entities;

namespace GreenBelt.Tests;

public class TeamEligibilityTests
{
    // A short race: stages 1-3 on Saturday, 4-6 on Sunday, three runners (bibs 1-3).
    static readonly int[] Saturday = [1, 2, 3];

    static EligibilityEntry Entry(int stage, int? bib, bool dnf = false, string? runner = null) =>
        new(stage, stage <= 3 ? RaceDay.Saturday : RaceDay.Sunday, bib, runner, dnf);

    static EligibilityCheck Check(params EligibilityEntry[] entries) => TeamEligibility.Check(entries, Saturday);

    [Fact]
    public void Everyone_running_one_stage_each_day_is_eligible() =>
        Assert.Equal(EligibilityCheck.Clear, Check(Entry(1, 1), Entry(2, 2), Entry(3, 3), Entry(4, 3), Entry(5, 1), Entry(6, 2)), Same);

    [Fact]
    public void Partway_through_with_nothing_wrong_is_eligible() => Assert.Equal(EligibilityCheck.Clear, Check(Entry(1, 1), Entry(2, 2)), Same);

    [Fact]
    public void No_runner_on_a_stage_rules_the_team_out() =>
        Assert.Equal("No runner on stage 2", Check(Entry(1, 1), Entry(2, null), Entry(3, 3)).Out);

    [Fact]
    public void A_runner_who_didnt_finish_rules_the_team_out() =>
        Assert.Equal("Sam Jones (bib 2) didn't finish stage 2", Check(Entry(1, 1), Entry(2, 2, dnf: true, runner: "Sam Jones")).Out);

    [Fact]
    public void A_runner_on_two_stages_the_same_day_is_for_the_organisers_to_decide()
    {
        var check = Check(Entry(1, 1), Entry(2, 2), Entry(3, 1));
        Assert.Null(check.Out);
        Assert.Equal(["Bib 1 ran stages 1 and 3 on Saturday"], check.ToDecide);
    }

    [Fact]
    public void A_runner_on_three_stages_the_same_day_is_listed_once() =>
        Assert.Equal(["Bib 1 ran stages 1, 2 and 3 on Saturday"], Check(Entry(1, 1), Entry(2, 1), Entry(3, 1)).ToDecide);

    [Fact]
    public void A_sunday_runner_who_didnt_run_on_saturday_is_for_the_organisers_to_decide()
    {
        var check = Check(Entry(1, 1), Entry(2, 2), Entry(3, 3), Entry(4, 1), Entry(5, 4));
        Assert.Null(check.Out);
        Assert.Equal(["Bib 4 ran stage 5 without running a Saturday stage"], check.ToDecide);
    }

    [Fact]
    public void A_sunday_runner_isnt_judged_while_a_saturday_result_is_missing() =>
        Assert.Empty(Check(Entry(1, 1), Entry(2, 2), Entry(4, 3)).ToDecide);

    [Fact]
    public void The_earliest_reason_rules_the_team_out() =>
        Assert.Equal("No runner on stage 1", Check(Entry(1, null), Entry(2, 2, dnf: true)).Out);

    [Fact]
    public void Substitutions_are_listed_in_stage_order() =>
        Assert.Equal(
            ["Bib 1 ran stages 1 and 3 on Saturday", "Bib 4 ran stage 4 without running a Saturday stage", "Bib 5 ran stage 6 without running a Saturday stage"],
            Check(Entry(1, 1), Entry(2, 2), Entry(3, 1), Entry(4, 4), Entry(5, 2), Entry(6, 5)).ToDecide);

    // What the public pages show, once the organisers' decision is applied.

    static readonly EligibilityCheck Substitution = new(null, ["Bib 4 ran stage 5 without running a Saturday stage"]);
    static readonly EligibilityCheck DidNotFinish = new("Bib 2 didn't finish stage 2", []);

    [Fact]
    public void A_substitution_doesnt_count_against_the_team_until_the_organisers_decide() =>
        Assert.Null(TeamEligibility.NotEligibleReason(Substitution, EligibilityDecision.None, null));

    [Fact]
    public void Allowing_a_substitution_keeps_the_team_eligible() =>
        Assert.Null(TeamEligibility.NotEligibleReason(Substitution, EligibilityDecision.Allowed, "Injured on stage 3"));

    [Fact]
    public void Allowing_doesnt_overrule_a_did_not_finish() =>
        Assert.Equal("Bib 2 didn't finish stage 2", TeamEligibility.NotEligibleReason(DidNotFinish, EligibilityDecision.Allowed, null));

    [Fact]
    public void The_organisers_can_rule_out_any_team_with_their_reason()
    {
        Assert.Equal("Sub not injured", TeamEligibility.NotEligibleReason(Substitution, EligibilityDecision.NotEligible, " Sub not injured "));
        Assert.Equal("Broke race rules", TeamEligibility.NotEligibleReason(EligibilityCheck.Clear, EligibilityDecision.NotEligible, "Broke race rules"));
        Assert.Equal("Broke race rules", TeamEligibility.NotEligibleReason(DidNotFinish, EligibilityDecision.NotEligible, "Broke race rules"));
    }

    static readonly EligibilityCheckComparer Same = new();

    /// <summary>Records compare lists by reference, so compare the contents.</summary>
    sealed class EligibilityCheckComparer : IEqualityComparer<EligibilityCheck>
    {
        public bool Equals(EligibilityCheck? x, EligibilityCheck? y) =>
            x?.Out == y?.Out && (x?.ToDecide ?? []).SequenceEqual(y?.ToDecide ?? []);

        public int GetHashCode(EligibilityCheck obj) => obj.Out?.GetHashCode() ?? 0;
    }
}
