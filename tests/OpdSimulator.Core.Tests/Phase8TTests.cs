using OpdSimulator.Core.Calendar;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Core.Stages;
using Serilog;

namespace OpdSimulator.Core.Tests;

using Engine = OpdSimulator.Core.Engine.Engine;

/// <summary>
/// Phase 8T.1 — the horizon counts OPERATING SESSIONS, not calendar days
/// (FR-SIM-12, D-199).
/// </summary>
/// <remarks>
/// <para>
/// These tests exist because the old behaviour was not merely mislabelled — it
/// produced different numbers. From a Saturday start, asking for 4 days ran
/// Saturday, Monday and Tuesday with an empty Sunday in between, so the run
/// covered 3 real sessions and a closed block contributed a zero backlog and a
/// zero drain to every multi-day average.
/// </para>
/// <para>
/// The clock arithmetic is deliberately unchanged (CONTEXT §5.1): a day block is
/// still 1440 minutes and a weekday is still <c>(StartDayOfWeek + block) mod 7</c>.
/// Only the resolution of "how many days did the user ask for" changed.
/// </para>
/// </remarks>
public sealed class Phase8TTests
{
    private static readonly ILogger Log = new LoggerConfiguration()
        .MinimumLevel.Warning()
        .CreateLogger();

    // λ0 = 0.5/min; Reception ρ = 0.33, Screening ρ = 0.25, Doctor ρ ≈ 0.146 — all
    // stable, so a multi-session run's differences are calendar arithmetic rather
    // than queue blow-up.
    private static NetworkTopology ClinicNetwork()
        => new NetworkTopology(0.5, new[]
        {
            new StageSpec("Reception", serverCount: 1, serviceRate: 1.5),
            new StageSpec("Screening", serverCount: 2, serviceRate: 1.0),
            new StageSpec("Doctor", serverCount: 3, serviceRate: 0.8),
        }, exitStageIndex: 1, exitProbability: 0.3);


    [Fact]
    public void EnumerateSessions_FourFromSaturday_SkipsSunday()
    {
        var calendar = new ClinicCalendar(startDayOfWeek: DayOfWeek.Saturday);

        var sessions = calendar.EnumerateSessions(4);

        Assert.Equal(
            new[]
            {
                (1, 0, DayOfWeek.Saturday), (2, 2, DayOfWeek.Monday),
                (3, 3, DayOfWeek.Tuesday), (4, 4, DayOfWeek.Wednesday),
            },
            sessions.Select(s => (s.Ordinal, s.BlockIndex, s.DayOfWeek)));
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, 4, new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday })]
    [InlineData(DayOfWeek.Friday, 4, new[] { DayOfWeek.Saturday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday })]
    [InlineData(DayOfWeek.Saturday, 3, new[] { DayOfWeek.Saturday, DayOfWeek.Monday, DayOfWeek.Tuesday })]
    [InlineData(DayOfWeek.Sunday, 2, new[] { DayOfWeek.Monday, DayOfWeek.Tuesday })]
    public void EnumerateSessions_FromAnyStart_ReturnsOnlyOpenWeekdays(
        DayOfWeek start, int count, DayOfWeek[] expected)
    {
        var calendar = new ClinicCalendar(startDayOfWeek: start);

        var sessions = calendar.EnumerateSessions(count);

        Assert.Equal(expected, sessions.Select(s => s.DayOfWeek));
        Assert.All(sessions, s => Assert.True(calendar.IsOpenDay(s.DayOfWeek), $"{s.DayOfWeek} is a closed weekday"));
    }

    [Fact]
    public void EnumerateSessions_OrphanalBlock_StartsAtTheNextOpenDay()
    {
        // A custom schedule open only on Sunday: the run still has to produce a
        // session, and it must be the Sunday rather than nothing at all.
        var calendar = new ClinicCalendar(
            openDays: new[] { DayOfWeek.Sunday }, startDayOfWeek: DayOfWeek.Monday);

        var session = Assert.Single(calendar.EnumerateSessions(1));

        Assert.Equal((1, 6, DayOfWeek.Sunday), (session.Ordinal, session.BlockIndex, session.DayOfWeek));
    }

    [Fact]
    public void EnumerateSessions_HorizonBeyondAWeek_StepsOverEveryClosedDay()
    {
        // 12 sessions spans three full weeks: the block index is what proves the
        // closed days were stepped over rather than truncated.
        var calendar = new ClinicCalendar();

        var sessions = calendar.EnumerateSessions(12);

        // From Monday the 12th open weekday is block 15: blocks 4, 6, 11 and 13 are
        // the Fridays and Sundays stepped over on the way.
        Assert.Equal(12, sessions.Count);
        Assert.Equal(Enumerable.Range(1, 12), sessions.Select(s => s.Ordinal));
        Assert.Equal(15, sessions[^1].BlockIndex);
        Assert.Equal(16, sessions[^1].BlockIndex + 1);
        Assert.Equal(4, sessions[^1].BlockIndex + 1 - sessions.Count); // the closed blocks stepped over

        // The invariant that matters for a stepped-over horizon: every block between
        // two consecutive sessions is a CLOSED weekday. If one were open, that day
        // would have been a session and the request would have been satisfied earlier.
        for (int i = 1; i < sessions.Count; i++)
        {
            for (int block = sessions[i - 1].BlockIndex + 1; block < sessions[i].BlockIndex; block++)
            {
                Assert.False(calendar.IsOpenDay(calendar.DayOfWeekAt(block)),
                    $"block {block} ({calendar.DayOfWeekAt(block)}) is open, so it must have been a session");
            }
        }
    }

    [Fact]
    public void EnumerateSessions_ZeroOrNegative_Throws()
    {
        var calendar = new ClinicCalendar();

        Assert.Throws<ArgumentOutOfRangeException>(() => calendar.EnumerateSessions(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => calendar.EnumerateSessions(-3));
    }











    private static string Abbreviate(DayOfWeek day) => day.ToString()[..3];
}