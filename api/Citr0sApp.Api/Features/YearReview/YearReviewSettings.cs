namespace Citr0sApp.Api.Features.YearReview;

/// <summary>The time zone days, weekdays and hours are counted in: ASPNETCORE_YEAR_REVIEW_TIMEZONE, default Europe/London.</summary>
public sealed class YearReviewSettings
{
    public const string DefaultTimeZone = "Europe/London";

    public YearReviewSettings(TimeZoneInfo timeZone)
    {
        TimeZone = timeZone;
    }

    public TimeZoneInfo TimeZone { get; }

    public static YearReviewSettings FromEnvironment(ILogger logger)
    {
        var configured = Environment.GetEnvironmentVariable("ASPNETCORE_YEAR_REVIEW_TIMEZONE");
        var id = string.IsNullOrWhiteSpace(configured) ? DefaultTimeZone : configured.Trim();

        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var timeZone))
            return new YearReviewSettings(timeZone);

        logger.LogWarning("Time zone {TimeZone} was not found (is tzdata installed?); the year in review counts days in UTC.", id);
        return new YearReviewSettings(TimeZoneInfo.Utc);
    }
}
