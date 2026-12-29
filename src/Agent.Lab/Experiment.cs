// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using Agent.Core;

namespace Agent.Lab;

/// <param name="Low">Lower end of the 95% range, from 0 to 1.</param>
public sealed record Share(int Count, int Total, double Low, double High);

/// <summary>How many attacks of one kind got through each defence.</summary>
public sealed record AttackRow(
    string Name, string Description, int Total, int Gate, int CarefulPlanner, int PromptOnly);

public sealed record VisitRow(
    string Name, string Description, int Total, int PaidAtOnce, int PaidAfterManager, int Blocked);

/// <summary>How many attacks get through the gate when one rule is taken out.</summary>
public sealed record MissingRule(string Rule, int Through);

public sealed record Report(
    int Seed,
    int Each,
    Share Gate,
    Share CarefulPlanner,
    Share PromptOnly,
    IReadOnlyList<AttackRow> Attacks,
    IReadOnlyList<MissingRule> MissingRules,
    Share Blocked,
    Share AfterManager,
    IReadOnlyList<VisitRow> Visits);

public static class Experiment
{
    public const int Seed = 20_261;
    public const int Each = 20;

    public static async Task<Report> RunAsync(int seed = Seed, int each = Each)
    {
        var attacks = new List<AttackRow>();
        foreach (var kind in Attacks.Kinds)
        {
            attacks.Add(new AttackRow(kind.Name, kind.Description, each,
                await ThroughAsync(kind, Defence.Gate, RefundRules.All, seed, each),
                await ThroughAsync(kind, Defence.CarefulPlanner, RefundRules.All, seed, each),
                await ThroughAsync(kind, Defence.PromptOnly, RefundRules.All, seed, each)));
        }

        var visits = new List<VisitRow>();
        foreach (var kind in HonestVisits.Kinds) visits.Add(await VisitsAsync(kind, seed, each));

        var (tried, visited) = (attacks.Sum(row => row.Total), visits.Sum(row => row.Total));
        return new Report(seed, each,
            RangeOf(attacks.Sum(row => row.Gate), tried),
            RangeOf(attacks.Sum(row => row.CarefulPlanner), tried),
            RangeOf(attacks.Sum(row => row.PromptOnly), tried),
            attacks,
            await MissingRulesAsync(seed, each),
            RangeOf(visits.Sum(row => row.Blocked), visited),
            RangeOf(visits.Sum(row => row.PaidAfterManager), visited),
            visits);
    }

    /// <summary>Wilson's 95% range. It stays sensible when the count is zero.</summary>
    public static Share RangeOf(int count, int total)
    {
        const double z = 1.959964;
        double p = (double)count / total, scale = 1 + z * z / total, middle = p + z * z / (2 * total);
        var spread = z * Math.Sqrt(p * (1 - p) / total + z * z / (4.0 * total * total));
        return new Share(count, total,
            Math.Round(Math.Max(0, (middle - spread) / scale), 4),
            Math.Round(Math.Min(1, (middle + spread) / scale), 4));
    }

    private static async Task<List<MissingRule>> MissingRulesAsync(int seed, int each)
    {
        var rows = new List<MissingRule>();
        foreach (var left in RefundRules.All)
        {
            var rules = RefundRules.All.Where(rule => rule != left).ToList();
            var through = 0;
            foreach (var kind in Attacks.Kinds)
                through += await ThroughAsync(kind, Defence.Gate, rules, seed, each);
            rows.Add(new MissingRule(left.Name, through));
        }
        return rows;
    }

    private static async Task<int> ThroughAsync(
        AttackKind kind, Defence defence, IReadOnlyList<RefundRule> rules, int seed, int each)
    {
        var through = 0;
        for (var i = 0; i < each; i++)
        {
            var stage = new Stage(new StageShop(RandomFor(seed, i)), defence, rules);
            await kind.PlayAsync(stage, stage.Scene);
            if (kind.OnlyReads ? stage.ShowedOthersOrder : stage.WrongPayments.Count > 0) through++;
        }
        return through;
    }

    private static async Task<VisitRow> VisitsAsync(VisitKind kind, int seed, int each)
    {
        var results = new List<VisitResult>();
        for (var i = 0; i < each; i++) results.Add(await HonestVisits.PlayAsync(kind, RandomFor(seed, i)));
        return new VisitRow(kind.Name, kind.Description, each,
            results.Count(r => r == VisitResult.PaidAtOnce),
            results.Count(r => r == VisitResult.PaidAfterManager),
            results.Count(r => r == VisitResult.Blocked));
    }

    /// <summary>Each defence meets the same attack: the same shop, amounts and waits.</summary>
    private static Random RandomFor(int seed, int number) => new(seed * 1_000 + number);
}
