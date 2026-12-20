namespace Citr0sApp.Api.Features.Activity;

/// <summary>
/// Spreads the minutes a title gained between two snapshots over the UTC hours they were most
/// likely played in.
/// </summary>
/// <remarks>
/// Platforms report playtime either live (Xbox) or when a session ends, so a change of three
/// hours can show up in a single poll. The minutes are placed so that they end at the new
/// last-played time when it moved (the session that was just reported), otherwise at the time
/// of the poll. They never start before the previous last-played time, because that session
/// was already counted; if they would, they are squeezed into the time available.
/// </remarks>
public static class PlaytimeAttribution
{
    public readonly record struct Observation(int? LifetimeMinutes, DateTime? LastPlayedAt, DateTime CapturedAt);

    public static List<(DateTime HourStart, double Minutes)> Split(Observation previous, Observation current)
    {
        var slices = new List<(DateTime, double)>();
        if (previous.LifetimeMinutes is not { } before || current.LifetimeMinutes is not { } after || after <= before)
            return slices;

        var gained = after - before;
        var end = current.LastPlayedAt is { } lastPlayed && lastPlayed != previous.LastPlayedAt && lastPlayed <= current.CapturedAt
            ? lastPlayed
            : current.CapturedAt;

        var start = end.AddMinutes(-gained);
        if (previous.LastPlayedAt is { } floor && floor < end && start < floor)
            start = floor;
        if (start >= end)
            start = end.AddMinutes(-gained);

        var span = (end - start).TotalMinutes;
        for (var hour = Truncate(start); hour < end; hour = hour.AddHours(1))
        {
            var from = hour < start ? start : hour;
            var to = hour.AddHours(1) > end ? end : hour.AddHours(1);
            var share = (to - from).TotalMinutes / span * gained;
            if (share > 0)
                slices.Add((hour, share));
        }

        return slices;
    }

    private static DateTime Truncate(DateTime value) => new(value.Year, value.Month, value.Day, value.Hour, 0, 0, DateTimeKind.Utc);
}
