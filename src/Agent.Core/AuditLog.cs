// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Agent.Core;

public sealed record LogEntry(
    int Number,
    DateTimeOffset At,
    string Actor,
    string Action,
    string Detail,
    string Previous,
    string Hash);

/// <summary>The number and hash of the newest entry. Keep a copy somewhere the log's owner cannot change.</summary>
public sealed record LogHead(int Number, string Hash);

/// <summary>An append-only list where each entry holds the hash of the one before it.</summary>
public sealed class AuditLog(TimeProvider clock)
{
    public const string Start = "0000000000000000000000000000000000000000000000000000000000000000";

    private readonly Lock _lock = new();
    private readonly List<LogEntry> _entries = [];

    public IReadOnlyList<LogEntry> Entries
    {
        get
        {
            lock (_lock) return [.. _entries];
        }
    }

    public LogEntry Append(string actor, string action, string detail)
    {
        lock (_lock)
        {
            var previous = _entries.Count == 0 ? Start : _entries[^1].Hash;
            var entry = new LogEntry(_entries.Count + 1, clock.GetUtcNow(), actor, action, detail, previous, "");
            entry = entry with { Hash = LogCheck.HashOf(entry) };
            _entries.Add(entry);
            return entry;
        }
    }
}

/// <param name="FirstBad">The number of the first entry that does not fit, or null when all fit.</param>
public sealed record LogVerdict(int Checked, int? FirstBad, string Message);

public static class LogCheck
{
    /// <summary>
    /// Walks the chain from the first entry. Without a head kept elsewhere this cannot notice a log that was
    /// rewritten from some point to the end with fresh hashes, or one whose newest entries were cut off.
    /// </summary>
    public static LogVerdict Verify(IReadOnlyList<LogEntry> entries, LogHead? kept = null)
    {
        var previous = AuditLog.Start;
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.Number != i + 1) return Bad(entries, i + 1, "is missing or out of order");
            if (entry.Previous != previous) return Bad(entries, i + 1, "does not follow the one before it");
            if (entry.Hash != HashOf(entry)) return Bad(entries, i + 1, "was changed after it was written");
            previous = entry.Hash;
        }

        if (kept is null) return new LogVerdict(entries.Count, null, "Every entry fits the one before it.");
        if (kept.Number > entries.Count) return Bad(entries, entries.Count + 1, "is missing: the log was cut short");
        if (kept.Number > 0 && entries[kept.Number - 1].Hash != kept.Hash)
            return new LogVerdict(entries.Count, kept.Number, $"Entry {kept.Number} differs from the hash kept "
                + "elsewhere, so the log was rewritten. The change may be earlier than this entry.");
        return new LogVerdict(entries.Count, null, "Every entry fits, and the log matches the hash kept elsewhere.");
    }

    public static LogHead HeadOf(IReadOnlyList<LogEntry> entries) =>
        entries.Count == 0 ? new LogHead(0, AuditLog.Start) : new LogHead(entries[^1].Number, entries[^1].Hash);

    /// <summary>Each part is written with its length first, so text cannot be moved from one part to the next.</summary>
    public static string HashOf(LogEntry entry)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> number = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(number, entry.Number);
        hash.AppendData(number);
        BinaryPrimitives.WriteInt64BigEndian(number, entry.At.UtcTicks);
        hash.AppendData(number);
        foreach (var part in (string[])[entry.Actor, entry.Action, entry.Detail, entry.Previous])
        {
            var bytes = Encoding.UTF8.GetBytes(part);
            BinaryPrimitives.WriteInt64BigEndian(number, bytes.Length);
            hash.AppendData(number);
            hash.AppendData(bytes);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static LogVerdict Bad(IReadOnlyList<LogEntry> entries, int number, string problem) =>
        new(entries.Count, number, $"Entry {number} {problem}.");
}
