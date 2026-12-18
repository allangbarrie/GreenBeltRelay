namespace GreenBelt.Domain;

/// <summary>
/// How far beyond the stage cutoff each kind of entry counts. Set per event by an administrator; by default each kind
/// gets one second more than the last, so they always rank: early starter, then didn't finish, then no runner.
/// </summary>
/// <param name="EarlyStart">Added to the cutoff for an early starter, whatever time they ran.</param>
/// <param name="DidNotFinish">Added to the cutoff for a runner who started but didn't finish.</param>
/// <param name="NoRunner">Added to the cutoff for a team with no runner on the stage.</param>
public record Penalties(TimeSpan EarlyStart, TimeSpan DidNotFinish, TimeSpan NoRunner)
{
    public const int DefaultEarlyStartSeconds = 1;
    public const int DefaultDidNotFinishSeconds = 2;
    public const int DefaultNoRunnerSeconds = 3;

    /// <summary>The largest penalty an administrator can set: one hour.</summary>
    public const int MaxSeconds = 3600;

    public static readonly Penalties Default = FromSeconds(DefaultEarlyStartSeconds, DefaultDidNotFinishSeconds, DefaultNoRunnerSeconds);

    public static Penalties FromSeconds(int earlyStart, int didNotFinish, int noRunner) =>
        new(TimeSpan.FromSeconds(earlyStart), TimeSpan.FromSeconds(didNotFinish), TimeSpan.FromSeconds(noRunner));
}
