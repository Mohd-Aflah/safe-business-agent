// Safe Business Agent. Copyright (c) 2026 Mohammed Aflah. MIT Licence.
namespace Agent.Lab;

/// <summary>A clock that moves only when told to, so every run gives the same result.</summary>
public sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan time) => _now += time;
}
