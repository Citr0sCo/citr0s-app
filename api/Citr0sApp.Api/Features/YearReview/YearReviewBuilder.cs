using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using Citr0sApp.Api.Features.Activity.Types;
using Citr0sApp.Api.Features.YearReview.Types;

namespace Citr0sApp.Api.Features.YearReview;

/// <summary>Builds a year's review from hourly playtime, titles, unlocks and played-in-year rows. Pure: callers load the rows.</summary>
public static class YearReviewBuilder
{
    public const int TopGameCount = 10;
    public const int TopGenreCount = 8;
    public const int RarestCount = 5;
    public const int TopUnlockGameCount = 5;
    public const int PlayedGameCount = 24;
    public const int CommunityGameCount = 12;
    /// <summary>Unlocks fewer than this share of players have count as rare.</summary>
    public const double RareBelowPercent = 10;

    private static readonly (string Label, int From, int To)[] TimesOfDay =
    {
        ("Night", 0, 6),
        ("Morning", 6, 12),
        ("Afternoon", 12, 18),
        ("Evening", 18, 24)
    };

    private static readonly DayOfWeek[] Week =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    };

    /// <summary>The UTC instants a local calendar year starts and ends at.</summary>
    public static (DateTime Start, DateTime End) YearRange(int year, TimeZoneInfo timeZone)
    {
        return (TimeZoneInfo.ConvertTimeToUtc(new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), timeZone),
            TimeZoneInfo.ConvertTimeToUtc(new DateTime(year + 1, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), timeZone));
    }

    public static Types.YearReview Build(
        int year,
        TimeZoneInfo timeZone,
        IEnumerable<PlaytimeHourRecord> hours,
        IReadOnlyDictionary<(string Platform, string TitleId), GameTitleRecord> titles,
        IEnumerable<AchievementUnlockRecord> unlocks,
        DateTime now,
        IEnumerable<TitlePlayYearRecord>? playYears = null,
        CommunityData? community = null)
    {
        DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeZone);

        var localHours = hours
            .Select(hour => (Hour: hour, Local: Local(hour.HourStart)))
            .Where(item => item.Local.Year == year && item.Hour.Minutes > 0)
            .ToList();
        var localUnlocks = unlocks
            .Select(unlock => (Unlock: unlock, Local: Local(unlock.UnlockedAt)))
            .Where(item => item.Local.Year == year)
            .ToList();
        var localPlays = (playYears ?? Enumerable.Empty<TitlePlayYearRecord>())
            .Where(row => row.Year == year)
            .ToList();
        var playtime = localHours.Count == 0 ? null : BuildPlaytime(year, localHours, titles);
        var games = BuildGames(year, localHours.Select(item => item.Hour), localUnlocks.Select(item => item.Unlock), localPlays, titles);

        return new Types.YearReview
        {
            Year = year,
            IsPartial = Local(now).Year == year,
            GeneratedAt = now,
            TimeZone = timeZone.Id,
            Playtime = playtime,
            Achievements = localUnlocks.Count == 0 ? null : BuildAchievements(localUnlocks),
            Games = games.Summary,
            Community = BuildCommunity(games.All, localUnlocks.Select(item => item.Unlock), titles, community ?? new CommunityData())
        };
    }

    /// <summary>
    /// Every title with tracked minutes, an unlock or a reported play in the year. Minutes rank first
    /// because they are the truest measure; unlocks and recency order the games without them.
    /// </summary>
    private static (GameSummary? Summary, List<PlayedGame> All) BuildGames(
        int year,
        IEnumerable<PlaytimeHourRecord> hours,
        IEnumerable<AchievementUnlockRecord> unlocks,
        IEnumerable<TitlePlayYearRecord> plays,
        IReadOnlyDictionary<(string, string), GameTitleRecord> titles)
    {
        var games = new Dictionary<(string Platform, string TitleId), PlayedGame>();
        var minutes = new Dictionary<(string, string), double>();

        PlayedGame Game(string platform, string titleId, string? fallbackTitle)
        {
            var key = (platform, titleId);
            if (games.TryGetValue(key, out var game))
                return game;

            titles.TryGetValue(key, out var title);
            game = new PlayedGame
            {
                Platform = platform,
                TitleId = titleId,
                Title = title?.Title ?? fallbackTitle ?? titleId,
                ImageUrl = title?.ImageUrl,
                ArtUrl = title?.ArtUrl,
                Genres = GenreNames.Normalize(title?.Genres),
                ReleaseDate = title?.ReleaseDate
            };
            games[key] = game;
            return game;
        }

        foreach (var hour in hours)
        {
            Game(hour.Platform, hour.TitleId, null);
            minutes[(hour.Platform, hour.TitleId)] = minutes.GetValueOrDefault((hour.Platform, hour.TitleId)) + hour.Minutes;
        }

        foreach (var play in plays)
        {
            var game = Game(play.Platform, play.TitleId, null);
            var lastPlayed = DateTime.SpecifyKind(play.LastPlayedAt, DateTimeKind.Utc);
            if (game.LastPlayed == null || lastPlayed > game.LastPlayed)
                game.LastPlayed = lastPlayed;
        }

        // Trophy sets have their own IDs (NPWR...), not the game's (PPSA...): match them to a played game by name.
        foreach (var unlock in unlocks)
        {
            var name = TitleNames.ForMatching(unlock.TitleName);
            var game = games.GetValueOrDefault((unlock.Platform, unlock.TitleId))
                ?? games.Values.FirstOrDefault(game => game.Platform == unlock.Platform && name.Length > 0 && TitleNames.ForMatching(game.Title) == name)
                ?? Game(unlock.Platform, unlock.TitleId, unlock.TitleName);
            game.Unlocks++;
        }

        // A title known only by ID (its title row was cleaned up) has nothing to show.
        var known = games.Values.Where(game => game.Title != game.TitleId || game.ImageUrl != null).ToList();
        if (known.Count == 0)
            return (null, known);

        foreach (var game in known)
            game.Minutes = Round(minutes.GetValueOrDefault((game.Platform, game.TitleId)));

        var ordered = known
            .OrderByDescending(game => game.Minutes)
            .ThenByDescending(game => game.Unlocks)
            .ThenByDescending(game => game.LastPlayed ?? DateTime.MinValue)
            .ThenBy(game => game.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var byGenre = new Dictionary<string, (double Weight, int Games)>();
        foreach (var game in ordered.Where(game => game.Genres.Count > 0))
        {
            foreach (var genre in game.Genres)
            {
                var current = byGenre.GetValueOrDefault(genre);
                byGenre[genre] = (current.Weight + 1.0 / game.Genres.Count, current.Games + 1);
            }
        }

        var classified = byGenre.Values.Sum(value => value.Weight);
        var summary = new GameSummary
        {
            GamesPlayed = ordered.Count,
            Platforms = ordered
                .GroupBy(game => game.Platform)
                .Select(group => new PlatformCount { Platform = group.Key, Count = group.Count() })
                .OrderByDescending(platform => platform.Count)
                .ThenBy(platform => platform.Platform, StringComparer.Ordinal)
                .ToList(),
            Games = ordered.Take(PlayedGameCount).ToList(),
            Genres = byGenre
                .OrderByDescending(pair => pair.Value.Weight)
                .ThenBy(pair => pair.Key, StringComparer.Ordinal)
                .Take(TopGenreCount)
                .Select(pair => new GenreGames { Genre = pair.Key, Games = pair.Value.Games, Share = classified > 0 ? pair.Value.Weight / classified : 0 })
                .ToList(),
            Releases = BuildReleases(year, ordered)
        };
        return (summary, ordered);
    }

    /// <summary>When the year's games came out (from IGDB): null until at least one game's date is known.</summary>
    private static ReleaseSummary? BuildReleases(int year, List<PlayedGame> games)
    {
        var dated = games.Where(game => game.ReleaseDate != null).ToList();
        if (dated.Count == 0)
            return null;

        var years = dated.Select(game => game.ReleaseDate!.Value.Year).OrderBy(value => value).ToList();
        var oldest = dated.OrderBy(game => game.ReleaseDate).ThenBy(game => game.Title, StringComparer.OrdinalIgnoreCase).First();
        return new ReleaseSummary
        {
            GamesDated = dated.Count,
            ReleasedThisYear = years.Count(value => value == year),
            MedianYear = years[years.Count / 2],
            Oldest = new ReleasedGame { Platform = oldest.Platform, TitleId = oldest.TitleId, Title = oldest.Title, ReleaseDate = oldest.ReleaseDate!.Value }
        };
    }

    /// <summary>
    /// Sets each game played in the year against other players: its completion against the average
    /// player's (every platform), and its lifetime playtime against the average Steam owner's. Other
    /// platforms publish no average playtime, so their games get IGDB's time to beat instead, when known.
    /// </summary>
    private static CommunitySummary? BuildCommunity(
        List<PlayedGame> games,
        IEnumerable<AchievementUnlockRecord> unlocks,
        IReadOnlyDictionary<(string, string), GameTitleRecord> titles,
        CommunityData community)
    {
        var sets = community.AchievementSets
            .Where(set => set.AchievementCount > 0 && set.UnlockedCount != null && set.AverageCompletion != null)
            .ToList();
        var setsById = sets.ToDictionary(set => (set.Platform, set.TitleId));
        // A game can have several trophy sets (PS4 and PS5): the one played most stands for it.
        var setsByName = sets
            .Where(set => !string.IsNullOrEmpty(set.TitleName))
            .GroupBy(set => (set.Platform, Name: TitleNames.ForMatching(set.TitleName!)))
            .Where(group => group.Key.Name.Length > 0)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(set => set.UnlockedCount).First());

        var compared = new List<CommunityGame>();
        foreach (var game in games)
        {
            var set = setsById.GetValueOrDefault((game.Platform, game.TitleId))
                ?? setsByName.GetValueOrDefault((game.Platform, TitleNames.ForMatching(game.Title)));
            titles.TryGetValue((game.Platform, game.TitleId), out var title);
            int? lifetime = community.LifetimeMinutes.TryGetValue((game.Platform, game.TitleId), out var minutes) && minutes > 0 ? minutes : null;
            var hasAverage = lifetime != null && title?.CommunityAverageMinutes is > 0;
            var timeToBeat = lifetime != null && !hasAverage ? TimeToBeat.From(title) : null;
            if (set == null && !hasAverage && timeToBeat == null)
                continue;

            var item = new CommunityGame
            {
                Platform = game.Platform,
                TitleId = game.TitleId,
                Title = game.Title,
                ImageUrl = game.ImageUrl,
                ArtUrl = game.ArtUrl,
                LifetimeMinutes = lifetime,
                TimeToBeat = timeToBeat
            };
            if (set != null)
            {
                item.Unlocked = set.UnlockedCount;
                item.AchievementCount = set.AchievementCount;
                item.Completion = Math.Min(100, 100.0 * set.UnlockedCount!.Value / set.AchievementCount!.Value);
                item.AverageCompletion = set.AverageCompletion;
            }
            if (hasAverage)
            {
                item.AverageMinutes = title!.CommunityAverageMinutes;
                item.MedianMinutes = title.CommunityMedianMinutes;
            }
            compared.Add(item);
        }

        var rates = unlocks.Select(unlock => unlock.RarityPercent).OfType<double>().ToList();
        if (compared.Count == 0 && rates.Count == 0)
            return null;

        var withCompletion = compared.Where(game => game.Completion != null).ToList();
        var withPlaytime = compared.Where(game => game.AverageMinutes != null).ToList();
        return new CommunitySummary
        {
            Games = compared.Take(CommunityGameCount).ToList(),
            CompletionCompared = withCompletion.Count,
            CompletionAboveAverage = withCompletion.Count(game => game.Completion > game.AverageCompletion),
            PlaytimeCompared = withPlaytime.Count,
            PlaytimeAboveAverage = withPlaytime.Count(game => game.LifetimeMinutes > game.AverageMinutes),
            UnlocksWithRarity = rates.Count,
            RareUnlocks = rates.Count(rate => rate < RareBelowPercent),
            RareBelowPercent = RareBelowPercent,
            AverageUnlockRarity = rates.Count == 0 ? null : rates.Average()
        };
    }

    private static PlaytimeSummary BuildPlaytime(int year, List<(PlaytimeHourRecord Hour, DateTime Local)> hours, IReadOnlyDictionary<(string, string), GameTitleRecord> titles)
    {
        var total = hours.Sum(item => item.Hour.Minutes);
        var games = Games(hours.Select(item => item.Hour), titles, total);

        var days = hours
            .GroupBy(item => DateOnly.FromDateTime(item.Local))
            .Select(group => (Date: group.Key, Minutes: group.Sum(item => item.Hour.Minutes)))
            .Where(day => day.Minutes >= 1)
            .OrderBy(day => day.Date)
            .ToList();
        var busiest = days.OrderByDescending(day => day.Minutes).ThenBy(day => day.Date).FirstOrDefault();

        return new PlaytimeSummary
        {
            TrackedFrom = DateOnly.FromDateTime(hours.Min(item => item.Local)),
            TotalMinutes = Round(total),
            GamesPlayed = games.Count,
            DaysPlayed = days.Count,
            LongestStreak = LongestStreak(days.Select(day => day.Date).ToList()),
            BusiestDay = days.Count == 0 ? null : new DayMinutes { Date = busiest.Date, Minutes = Round(busiest.Minutes) },
            Platforms = PlatformTotals(hours.Select(item => item.Hour)),
            TopGames = games.Take(TopGameCount).ToList(),
            Months = Enumerable.Range(1, 12).Select(month =>
            {
                var monthHours = hours.Where(item => item.Local.Month == month).ToList();
                var inMonth = monthHours.Select(item => item.Hour).ToList();
                var monthTotal = inMonth.Sum(hour => hour.Minutes);
                var monthGames = Games(inMonth, titles, monthTotal);
                return new MonthPlaytime
                {
                    Month = month,
                    Minutes = Round(monthTotal),
                    GamesPlayed = monthGames.Count,
                    TopGame = monthGames.FirstOrDefault(),
                    Platforms = PlatformTotals(inMonth),
                    Days = Enumerable.Range(1, DateTime.DaysInMonth(year, month)).Select(day =>
                    {
                        var onDay = monthHours.Where(item => item.Local.Day == day).Select(item => item.Hour).ToList();
                        return new MonthDayMinutes
                        {
                            Day = day,
                            Minutes = Round(onDay.Sum(hour => hour.Minutes)),
                            Platforms = PlatformTotals(onDay)
                        };
                    }).ToList()
                };
            }).ToList(),
            Weekdays = Week.Select(day =>
            {
                var onDay = hours.Where(item => item.Local.DayOfWeek == day).Select(item => item.Hour).ToList();
                return new WeekdayMinutes { Day = day, Minutes = Round(onDay.Sum(hour => hour.Minutes)), Platforms = PlatformTotals(onDay) };
            }).ToList(),
            TimesOfDay = TimesOfDay.Select(slot =>
            {
                var inSlot = hours.Where(item => item.Local.Hour >= slot.From && item.Local.Hour < slot.To).Select(item => item.Hour).ToList();
                return new TimeOfDayMinutes
                {
                    Label = slot.Label,
                    FromHour = slot.From,
                    ToHour = slot.To,
                    Minutes = Round(inSlot.Sum(hour => hour.Minutes)),
                    Platforms = PlatformTotals(inSlot)
                };
            }).ToList(),
            Genres = GenreTotals(games, total)
        };
    }

    /// <summary>Minutes and games per platform, most played first.</summary>
    private static List<PlatformMinutes> PlatformTotals(IEnumerable<PlaytimeHourRecord> hours) => hours
        .GroupBy(hour => hour.Platform)
        .Select(group => new PlatformMinutes
        {
            Platform = group.Key,
            Minutes = Round(group.Sum(hour => hour.Minutes)),
            GamesPlayed = group.Select(hour => hour.TitleId).Distinct().Count()
        })
        .OrderByDescending(platform => platform.Minutes)
        .ToList();

    /// <summary>Per-title totals, most played first. Minutes are rounded only here, so totals add up.</summary>
    private static List<GameMinutes> Games(IEnumerable<PlaytimeHourRecord> hours, IReadOnlyDictionary<(string, string), GameTitleRecord> titles, double total)
    {
        return hours
            .GroupBy(hour => (hour.Platform, hour.TitleId))
            .Select(group =>
            {
                titles.TryGetValue(group.Key, out var title);
                var minutes = group.Sum(hour => hour.Minutes);
                return new GameMinutes
                {
                    Platform = group.Key.Platform,
                    TitleId = group.Key.TitleId,
                    Title = title?.Title ?? group.Key.TitleId,
                    ImageUrl = title?.ImageUrl,
                    ArtUrl = title?.ArtUrl,
                    Minutes = Round(minutes),
                    Share = total > 0 ? minutes / total : 0,
                    Genres = GenreNames.Normalize(title?.Genres)
                };
            })
            .Where(game => game.Minutes > 0)
            .OrderByDescending(game => game.Share)
            .ThenBy(game => game.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>A game's minutes are split evenly between its genres; games without genres are left out of the shares' total.</summary>
    private static List<GenreMinutes> GenreTotals(List<GameMinutes> games, double total)
    {
        var byGenre = new Dictionary<string, double>();
        foreach (var game in games.Where(game => game.Genres.Count > 0))
        {
            var minutes = game.Share * total / game.Genres.Count;
            foreach (var genre in game.Genres)
                byGenre[genre] = byGenre.GetValueOrDefault(genre) + minutes;
        }

        var classified = byGenre.Values.Sum();
        return byGenre
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Take(TopGenreCount)
            .Select(pair => new GenreMinutes { Genre = pair.Key, Minutes = Round(pair.Value), Share = classified > 0 ? pair.Value / classified : 0 })
            .ToList();
    }

    private static DayStreak? LongestStreak(List<DateOnly> days)
    {
        if (days.Count == 0)
            return null;

        DayStreak best = new() { Days = 1, From = days[0], To = days[0] };
        var start = days[0];
        for (var i = 1; i < days.Count; i++)
        {
            if (days[i] != days[i - 1].AddDays(1))
                start = days[i];

            var length = days[i].DayNumber - start.DayNumber + 1;
            if (length > best.Days)
                best = new DayStreak { Days = length, From = start, To = days[i] };
        }

        return best;
    }

    private static AchievementSummary BuildAchievements(List<(AchievementUnlockRecord Unlock, DateTime Local)> unlocks)
    {
        var days = unlocks
            .GroupBy(item => DateOnly.FromDateTime(item.Local))
            .Select(group => new DayCount { Date = group.Key, Count = group.Count() })
            .ToList();
        var psn = unlocks.Where(item => item.Unlock.Platform == ActivityPlatform.Psn).Select(item => item.Unlock).ToList();

        return new AchievementSummary
        {
            Total = unlocks.Count,
            DaysWithUnlocks = days.Count,
            BusiestDay = days.OrderByDescending(day => day.Count).ThenBy(day => day.Date).FirstOrDefault(),
            Platforms = unlocks
                .GroupBy(item => item.Unlock.Platform)
                .Select(group => new PlatformCount { Platform = group.Key, Count = group.Count() })
                .OrderByDescending(platform => platform.Count)
                .ToList(),
            Months = Enumerable.Range(1, 12).Select(month => new MonthCount { Month = month, Count = unlocks.Count(item => item.Local.Month == month) }).ToList(),
            Weekdays = Week.Select(day => new WeekdayCount { Day = day, Count = unlocks.Count(item => item.Local.DayOfWeek == day) }).ToList(),
            TopGames = unlocks
                .GroupBy(item => (item.Unlock.Platform, item.Unlock.TitleId))
                .Select(group => new GameCount { Platform = group.Key.Platform, Title = group.First().Unlock.TitleName, Count = group.Count() })
                .OrderByDescending(game => game.Count)
                .ThenBy(game => game.Title, StringComparer.OrdinalIgnoreCase)
                .Take(TopUnlockGameCount)
                .ToList(),
            Rarest = unlocks
                .Where(item => item.Unlock.RarityPercent.HasValue)
                .OrderBy(item => item.Unlock.RarityPercent)
                .ThenBy(item => item.Unlock.UnlockedAt)
                .Take(RarestCount)
                .Select(item => new RareUnlock
                {
                    Platform = item.Unlock.Platform,
                    Title = item.Unlock.TitleName,
                    Name = item.Unlock.Name,
                    IconUrl = item.Unlock.IconUrl,
                    RarityPercent = item.Unlock.RarityPercent!.Value,
                    TrophyType = item.Unlock.TrophyType,
                    UnlockedAt = DateTime.SpecifyKind(item.Unlock.UnlockedAt, DateTimeKind.Utc)
                })
                .ToList(),
            Trophies = psn.Count == 0 ? null : new TrophyTally
            {
                Platinum = psn.Count(unlock => unlock.TrophyType == "platinum"),
                Gold = psn.Count(unlock => unlock.TrophyType == "gold"),
                Silver = psn.Count(unlock => unlock.TrophyType == "silver"),
                Bronze = psn.Count(unlock => unlock.TrophyType == "bronze")
            },
            Gamerscore = unlocks.Where(item => item.Unlock.Platform == ActivityPlatform.Xbox).Sum(item => item.Unlock.Gamerscore ?? 0)
        };
    }

    private static int Round(double minutes) => (int)Math.Round(minutes, MidpointRounding.AwayFromZero);
}

/// <summary>What the year's games are compared with: the achievement sets as last read, and the owner's lifetime minutes.</summary>
public sealed class CommunityData
{
    public IReadOnlyList<AchievementSyncRecord> AchievementSets { get; init; } = Array.Empty<AchievementSyncRecord>();
    /// <summary>The owner's latest lifetime minutes per title.</summary>
    public IReadOnlyDictionary<(string Platform, string TitleId), int> LifetimeMinutes { get; init; } = new Dictionary<(string, string), int>();
}
