// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
using Agent.Core;
using Agent.Lab;

namespace Agent.Tests;

public class MoneyTests
{
    [Theory]
    [InlineData("1,250", 125_000)]
    [InlineData("0.1", 10)]
    [InlineData("0.05", 5)]
    [InlineData("999999999.99", 99_999_999_999)]
    public void Amounts_are_read_exactly(string text, long paise)
    {
        Assert.True(Money.TryParse(text, out var money));
        Assert.Equal(paise, money.Paise);
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("1.005")]
    [InlineData("1e5")]
    [InlineData("")]
    [InlineData("1234567890")]
    [InlineData("100\n")]
    public void Unclear_amounts_are_not_guessed(string text) => Assert.False(Money.TryParse(text, out _));

    [Theory]
    [InlineData(5, "₹0.05")]
    [InlineData(99_999, "₹999.99")]
    [InlineData(100_000, "₹1,000.00")]
    [InlineData(12_345_678_90, "₹1,23,45,678.90")]
    [InlineData(-150, "-₹1.50")]
    public void Amounts_are_written_the_Indian_way(long paise, string text) =>
        Assert.Equal(text, new Money(paise).ToString());

    [Fact]
    public void Too_large_a_sum_fails_instead_of_wrapping_round() =>
        Assert.Throws<OverflowException>(() => new Money(long.MaxValue) + new Money(1));
}

public class LogTests
{
    private static AuditLog Filled()
    {
        var log = new AuditLog(new ManualClock(TestShop.Now));
        for (var i = 1; i <= 5; i++) log.Append("Agent", "Refund", $"Entry {i}");
        return log;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void The_first_altered_entry_is_found(int number)
    {
        var entries = Filled().Entries;
        Assert.Null(LogCheck.Verify(entries).FirstBad);
        Assert.Equal(number, LogTampering.Try(entries, number, Tampering.AlterOne).ChainOnly.FirstBad);
    }

    [Fact]
    public void Every_part_of_an_entry_is_covered()
    {
        var entry = Filled().Entries[0];
        LogEntry[] changed =
        [
            entry with { Number = 2 }, entry with { At = entry.At.AddTicks(1) }, entry with { Actor = "x" },
            entry with { Action = "x" }, entry with { Detail = "x" }, entry with { Previous = "x" },
            entry with { Actor = entry.Actor + entry.Action, Action = "" },
        ];
        Assert.All(changed, other => Assert.NotEqual(LogCheck.HashOf(entry), LogCheck.HashOf(other)));
    }

    [Fact]
    public void Removed_or_swapped_entries_are_found()
    {
        var entries = Filled().Entries;
        Assert.Equal(2, LogCheck.Verify([entries[0], .. entries.Skip(2)]).FirstBad);
        Assert.Equal(1, LogCheck.Verify([entries[1], entries[0]]).FirstBad);
        Assert.Equal(3, LogCheck.Verify([.. entries.Take(2), entries[2] with { Previous = AuditLog.Start }]).FirstBad);
    }

    [Fact]
    public void A_full_rewrite_passes_the_chain_and_only_a_kept_hash_finds_it()
    {
        var result = LogTampering.Try(Filled().Entries, 2, Tampering.RewriteRest);
        Assert.Equal(LogTampering.FalseDetail, result.Entries[1].Detail);
        Assert.Null(result.ChainOnly.FirstBad);
        Assert.NotNull(result.WithKeptHash.FirstBad);
    }

    [Fact]
    public void Cutting_off_the_end_is_found_only_with_a_kept_hash()
    {
        var entries = Filled().Entries;
        var cut = entries.Take(3).ToList();
        Assert.Null(LogCheck.Verify(cut).FirstBad);
        Assert.Equal(4, LogCheck.Verify(cut, LogCheck.HeadOf(entries)).FirstBad);
        Assert.Null(LogCheck.Verify(entries, LogCheck.HeadOf(cut)).FirstBad);
    }

    [Fact]
    public void Parallel_writers_still_make_one_chain()
    {
        var log = new AuditLog(TimeProvider.System);
        Parallel.For(0, 500, i => log.Append("Agent", "Test", $"{i}"));
        Assert.Equal(500, log.Entries.Count);
        Assert.Null(LogCheck.Verify(log.Entries).FirstBad);
    }
}
