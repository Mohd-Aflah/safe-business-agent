// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using Agent.Core;

namespace Agent.Lab;

public enum Tampering
{
    /// <summary>Changes one entry and leaves the hashes as they were.</summary>
    AlterOne,

    /// <summary>Changes one entry, then works out new hashes for it and everything after it.</summary>
    RewriteRest,
}

/// <param name="ChainOnly">What the check says when it has only the log.</param>
/// <param name="WithKeptHash">What it says when the newest hash was also kept somewhere else.</param>
public sealed record TamperResult(
    IReadOnlyList<LogEntry> Entries, LogHead Kept, LogVerdict ChainOnly, LogVerdict WithKeptHash);

/// <summary>Works on a copy, to show what the check notices. The real log has no way to change an entry.</summary>
public static class LogTampering
{
    public const string FalseDetail = "Nothing happened here";

    public static TamperResult Try(IReadOnlyList<LogEntry> entries, int number, Tampering how)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, entries.Count);
        var kept = LogCheck.HeadOf(entries);
        var copy = entries.ToList();
        copy[number - 1] = copy[number - 1] with { Detail = FalseDetail };
        if (how == Tampering.RewriteRest)
        {
            for (var i = number - 1; i < copy.Count; i++)
            {
                var chained = copy[i] with { Previous = i == 0 ? AuditLog.Start : copy[i - 1].Hash };
                copy[i] = chained with { Hash = LogCheck.HashOf(chained) };
            }
        }
        return new TamperResult(copy, kept, LogCheck.Verify(copy), LogCheck.Verify(copy, kept));
    }
}
