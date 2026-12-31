using Citr0sApp.Api.Data.Records;
using Citr0sApp.Api.Features.Activity;
using Citr0sApp.Api.Features.YearReview;
using NUnit.Framework;

namespace HomeBoxLanding.Api.Tests.Features.YearReview;

[TestFixture]
public sealed class YearReviewBuilderTests
{
    private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
    private static readonly DateTime Now = new(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly Dictionary<(string, string), GameTitleRecord> Titles = new()
    {
        [(ActivityPlatform.Steam, "20")] = Title(ActivityPlatform.Steam, "20", "Dirt Town", "Action|Racing"),
        [(ActivityPlatform.Psn, "PPSA1")] = Title(ActivityPlatform.Psn, "PPSA1", "GTA VI", "ACTION|ADVENTURE"),
        [(ActivityPlatform.Xbox, "9")] = Title(ActivityPlatform.Xbox, "9", "Forza", null)
    };

    [Test]
    public void TotalsPlaytimeByGamePlatformAndMonth()
    {
        var review = Build(2026,
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 1, 5, 20), 60),
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 1, 6, 20), 60),
            Hour(ActivityPlatform.Steam, "20", Utc(2026, 1, 6, 21), 30),
            Hour(ActivityPlatform.Steam, "20", Utc(2026, 2, 1, 10), 45.4),
            Hour(ActivityPlatform.Xbox, "9", Utc(2026, 2, 2, 10), 20));

        var playtime = review.Playtime!;
        Assert.That(playtime.TotalMinutes, Is.EqualTo(215));
        Assert.That(playtime.GamesPlayed, Is.EqualTo(3));
        Assert.That(playtime.TopGames.Select(game => (game.Title, game.Minutes)), Is.EqualTo(new[] { ("GTA VI", 120), ("Dirt Town", 75), ("Forza", 20) }));
        Assert.That(playtime.TopGames[0].Share, Is.EqualTo(120 / 215.4).Within(0.0001));
        Assert.That(playtime.Platforms.Select(platform => (platform.Platform, platform.Minutes)),
            Is.EqualTo(new[] { (ActivityPlatform.Psn, 120), (ActivityPlatform.Steam, 75), (ActivityPlatform.Xbox, 20) }));

        Assert.That(playtime.Months, Has.Count.EqualTo(12));
        Assert.That(playtime.Months[0].Minutes, Is.EqualTo(150));
        Assert.That(playtime.Months[0].TopGame!.Title, Is.EqualTo("GTA VI"));
        Assert.That(playtime.Months[1].TopGame!.Title, Is.EqualTo("Dirt Town"));
        Assert.That(playtime.Months[1].GamesPlayed, Is.EqualTo(2));
        Assert.That(playtime.Months[2].TopGame, Is.Null);
        Assert.That(playtime.TrackedFrom, Is.EqualTo(new DateOnly(2026, 1, 5)));
    }

    [Test]
    public void SplitsMonthsWeekdaysAndTimesOfDayByPlatform()
    {
        // Friday evening on both, Saturday afternoon on Steam only; then a Friday in August.
        var playtime = Build(2026,
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 7, 3, 18), 40),
            Hour(ActivityPlatform.Steam, "20", Utc(2026, 7, 3, 19), 30),
            Hour(ActivityPlatform.Steam, "20", Utc(2026, 7, 4, 13), 50),
            Hour(ActivityPlatform.Xbox, "9", Utc(2026, 8, 7, 18), 20)).Playtime!;

        static IEnumerable<(string, int)> Split(IEnumerable<Citr0sApp.Api.Features.YearReview.Types.PlatformMinutes> platforms) => platforms.Select(platform => (platform.Platform, platform.Minutes));
        Assert.That(Split(playtime.Months[6].Platforms), Is.EqualTo(new[] { (ActivityPlatform.Steam, 80), (ActivityPlatform.Psn, 40) }));
        Assert.That(Split(playtime.Months[7].Platforms), Is.EqualTo(new[] { (ActivityPlatform.Xbox, 20) }));
        Assert.That(playtime.Months[8].Platforms, Is.Empty);

        var julyDays = playtime.Months[6].Days;
        Assert.That(julyDays, Has.Count.EqualTo(31));
        Assert.That((julyDays[0].Day, julyDays[0].Minutes), Is.EqualTo((1, 0)));
        Assert.That(julyDays[0].Platforms, Is.Empty);
        Assert.That((julyDays[2].Day, julyDays[2].Minutes), Is.EqualTo((3, 70)));
        Assert.That(Split(julyDays[2].Platforms), Is.EqualTo(new[] { (ActivityPlatform.Psn, 40), (ActivityPlatform.Steam, 30) }));
        Assert.That((julyDays[3].Day, julyDays[3].Minutes), Is.EqualTo((4, 50)));
        Assert.That(Split(julyDays[3].Platforms), Is.EqualTo(new[] { (ActivityPlatform.Steam, 50) }));
        Assert.That(Split(playtime.Months[7].Days[6].Platforms), Is.EqualTo(new[] { (ActivityPlatform.Xbox, 20) }));
        Assert.That(Split(playtime.Weekdays.Single(day => day.Day == DayOfWeek.Friday).Platforms),
            Is.EqualTo(new[] { (ActivityPlatform.Psn, 40), (ActivityPlatform.Steam, 30), (ActivityPlatform.Xbox, 20) }));
        Assert.That(Split(playtime.TimesOfDay.Single(slot => slot.Label == "Afternoon").Platforms), Is.EqualTo(new[] { (ActivityPlatform.Steam, 50) }));
    }

    [Test]
    public void CountsDaysWeekdaysAndHoursInTheLocalTimeZone()
    {
        // 23:30 UTC on Friday 3 July is 00:30 on Saturday 4 July in London (BST).
        var review = Build(2026,
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 7, 3, 23), 30),
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 7, 4, 14), 60),
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 7, 5, 18), 90),
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 7, 7, 18), 10));

        var playtime = review.Playtime!;
        Assert.That(playtime.Weekdays.Select(day => day.Day).First(), Is.EqualTo(DayOfWeek.Monday));
        Assert.That(playtime.Weekdays.Single(day => day.Day == DayOfWeek.Saturday).Minutes, Is.EqualTo(90));
        Assert.That(playtime.Weekdays.Single(day => day.Day == DayOfWeek.Friday).Minutes, Is.Zero);
        Assert.That(playtime.TimesOfDay.Select(slot => (slot.Label, slot.Minutes)),
            Is.EqualTo(new[] { ("Night", 30), ("Morning", 0), ("Afternoon", 60), ("Evening", 100) }));
        Assert.That(playtime.DaysPlayed, Is.EqualTo(3));
        Assert.That(playtime.LongestStreak!.Days, Is.EqualTo(2));
        Assert.That(playtime.LongestStreak.From, Is.EqualTo(new DateOnly(2026, 7, 4)));
        Assert.That(playtime.BusiestDay!.Date, Is.EqualTo(new DateOnly(2026, 7, 4)));
        Assert.That(playtime.BusiestDay.Minutes, Is.EqualTo(90));
    }

    [Test]
    public void SplitsAGamesMinutesBetweenItsGenresAndSkipsGamesWithoutAny()
    {
        var review = Build(2026,
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 3, 1, 10), 60),
            Hour(ActivityPlatform.Steam, "20", Utc(2026, 3, 2, 10), 40),
            Hour(ActivityPlatform.Xbox, "9", Utc(2026, 3, 3, 10), 500));

        // Action 30 + 20, Adventure 30, Racing 20; Forza has no genres.
        Assert.That(review.Playtime!.Genres.Select(genre => (genre.Genre, genre.Minutes)),
            Is.EqualTo(new[] { ("Action", 50), ("Adventure", 30), ("Racing", 20) }));
        Assert.That(review.Playtime.Genres[0].Share, Is.EqualTo(0.5).Within(0.0001));
    }

    [Test]
    public void KeepsOnlyTheYearsRowsByLocalDate()
    {
        // 31 Dec 2025 23:30 UTC is still 2025 in London (GMT); 31 Dec 2026 23:00 UTC is 2026.
        var review = Build(2026,
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2025, 12, 31, 23), 30),
            Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 12, 31, 23), 15));

        Assert.That(review.Playtime!.TotalMinutes, Is.EqualTo(15));
    }

    [Test]
    public void SummarisesUnlocksWithTrophiesGamerscoreAndTheRarest()
    {
        var review = Build(2026, Array.Empty<PlaytimeHourRecord>(),
            Unlock(ActivityPlatform.Psn, "NPWR1", "GTA VI", "1", Utc(2026, 5, 2, 20), 62.4, "bronze"),
            Unlock(ActivityPlatform.Psn, "NPWR1", "GTA VI", "2", Utc(2026, 5, 2, 21), 4.8, "gold"),
            Unlock(ActivityPlatform.Psn, "NPWR1", "GTA VI", "3", Utc(2026, 9, 9, 9), 1.2, "platinum"),
            Unlock(ActivityPlatform.Xbox, "9", "Forza", "a", Utc(2026, 9, 10, 9), 0.27, gamerscore: 100),
            Unlock(ActivityPlatform.Steam, "20", "Dirt Town", "WIN", Utc(2026, 9, 11, 9), null));

        Assert.That(review.Playtime, Is.Null);
        var achievements = review.Achievements!;
        Assert.That(achievements.Total, Is.EqualTo(5));
        Assert.That(achievements.DaysWithUnlocks, Is.EqualTo(4));
        Assert.That(achievements.BusiestDay!.Date, Is.EqualTo(new DateOnly(2026, 5, 2)));
        Assert.That(achievements.Months[4].Count, Is.EqualTo(2));
        Assert.That(achievements.Months[8].Count, Is.EqualTo(3));
        Assert.That(achievements.TopGames[0].Title, Is.EqualTo("GTA VI"));
        Assert.That(achievements.Rarest.Select(unlock => unlock.RarityPercent), Is.EqualTo(new[] { 0.27, 1.2, 4.8, 62.4 }));
        Assert.That(achievements.Trophies!.Platinum, Is.EqualTo(1));
        Assert.That(achievements.Trophies.Gold, Is.EqualTo(1));
        Assert.That(achievements.Trophies.Bronze, Is.EqualTo(1));
        Assert.That(achievements.Gamerscore, Is.EqualTo(100));
        Assert.That(achievements.Platforms.Select(platform => (platform.Platform, platform.Count)).First(), Is.EqualTo((ActivityPlatform.Psn, 3)));
    }

    [Test]
    public void MarksTheCurrentYearAsPartial()
    {
        Assert.That(Build(2027, Hour(ActivityPlatform.Psn, "PPSA1", Utc(2027, 1, 2, 10), 5)).IsPartial, Is.True);
        Assert.That(Build(2026, Hour(ActivityPlatform.Psn, "PPSA1", Utc(2026, 1, 2, 10), 5)).IsPartial, Is.False);
    }

    [Test]
    public void ListsEveryGameOfTheYearFromPlaytimeUnlocksAndReportedPlays()
    {
        var titles = new Dictionary<(string, string), GameTitleRecord>(Titles)
        {
            [(ActivityPlatform.Psn, "PPSA2")] = Title(ActivityPlatform.Psn, "PPSA2", "Grand Theft Auto® VI", "ACTION"),
            [(ActivityPlatform.Steam, "30")] = Title(ActivityPlatform.Steam, "30", "Puzzler", "Puzzle")
        };
        titles[(ActivityPlatform.Psn, "PPSA2")].ArtUrl = "https://image.api.playstation.com/gta-hero.jpg";
        var plays = new[]
        {
            Play(ActivityPlatform.Psn, "PPSA2", new DateTime(2026, 11, 1, 20, 0, 0, DateTimeKind.Utc)),
            Play(ActivityPlatform.Steam, "30", new DateTime(2026, 3, 1, 20, 0, 0, DateTimeKind.Utc)),
            Play(ActivityPlatform.Steam, "gone", new DateTime(2026, 3, 1, 20, 0, 0, DateTimeKind.Utc)),
            Play(ActivityPlatform.Steam, "20", new DateTime(2025, 12, 1, 20, 0, 0, DateTimeKind.Utc))
        };
        var unlocks = new[]
        {
            // A trophy set (NPWR) of the PPSA2 game, matched by name.
            Unlock(ActivityPlatform.Psn, "NPWR9", "Grand Theft Auto VI", "1", Utc(2026, 11, 1, 21), 50),
            Unlock(ActivityPlatform.Psn, "NPWR9", "Grand Theft Auto VI", "2", Utc(2026, 11, 2, 21), 50),
            Unlock(ActivityPlatform.Xbox, "77", "Halo", "3", Utc(2026, 4, 2, 21), 50)
        };

        var games = YearReviewBuilder.Build(2026, London, new[] { Hour(ActivityPlatform.Steam, "20", Utc(2026, 5, 1, 20), 30) }, titles, unlocks, Now, plays).Games!;

        // Minutes first, then unlocks, then the latest play; "gone" (no title row) and last year's play are left out.
        Assert.That(games.Games.Select(game => (game.Title, game.Minutes, game.Unlocks)), Is.EqualTo(new[]
        {
            ("Dirt Town", 30, 0),
            ("Grand Theft Auto® VI", 0, 2),
            ("Halo", 0, 1),
            ("Puzzler", 0, 0)
        }));
        Assert.That(games.GamesPlayed, Is.EqualTo(4));
        Assert.That(games.Games[1].ArtUrl, Is.EqualTo("https://image.api.playstation.com/gta-hero.jpg"));
        Assert.That(games.Games[1].LastPlayed, Is.EqualTo(new DateTime(2026, 11, 1, 20, 0, 0, DateTimeKind.Utc)));
        Assert.That(games.Platforms.Select(platform => (platform.Platform, platform.Count)),
            Is.EqualTo(new[] { (ActivityPlatform.Steam, 2), (ActivityPlatform.Psn, 1), (ActivityPlatform.Xbox, 1) }));

        // Dirt Town counts half to Action and half to Racing; GTA and Puzzler count fully; Halo has no genres.
        Assert.That(games.Genres.Select(genre => (genre.Genre, genre.Games)), Is.EqualTo(new[] { ("Action", 2), ("Puzzle", 1), ("Racing", 1) }));
        Assert.That(games.Genres[0].Share, Is.EqualTo(1.5 / 3).Within(0.0001));
    }

    [Test]
    public void ComparesCompletionOnEveryPlatformAndSteamPlaytimeWithOtherPlayers()
    {
        var titles = new Dictionary<(string, string), GameTitleRecord>(Titles)
        {
            [(ActivityPlatform.Steam, "20")] = Title(ActivityPlatform.Steam, "20", "Dirt Town", null)
        };
        titles[(ActivityPlatform.Steam, "20")].CommunityAverageMinutes = 600;
        titles[(ActivityPlatform.Steam, "20")].CommunityMedianMinutes = 300;
        var community = new CommunityData
        {
            AchievementSets = new[]
            {
                Set(ActivityPlatform.Steam, "20", "Dirt Town", 10, 5, 20),
                Set(ActivityPlatform.Xbox, "9", "Forza", 20, 1, 30),
                // Two trophy sets for one game (PS4 and PS5), matched by name: the one played most counts.
                Set(ActivityPlatform.Psn, "NPWR1", "GTA VI", 50, 2, 10),
                Set(ActivityPlatform.Psn, "NPWR2", "GTA VI", 40, 0, 30),
                Set(ActivityPlatform.Xbox, "77", "Unplayed", 10, 10, 50)
            },
            LifetimeMinutes = new Dictionary<(string, string), int> { [(ActivityPlatform.Steam, "20")] = 900, [(ActivityPlatform.Xbox, "9")] = 43 }
        };
        var hours = new[] { Hour(ActivityPlatform.Steam, "20", Utc(2026, 5, 1, 20), 60), Hour(ActivityPlatform.Xbox, "9", Utc(2026, 5, 2, 20), 30) };
        var unlocks = new[]
        {
            Unlock(ActivityPlatform.Steam, "20", "Dirt Town", "a", Utc(2026, 6, 1, 20), 5),
            Unlock(ActivityPlatform.Xbox, "9", "Forza", "b", Utc(2026, 6, 2, 20), 40),
            Unlock(ActivityPlatform.Xbox, "9", "Forza", "c", Utc(2026, 6, 3, 20), null),
            Unlock(ActivityPlatform.Xbox, "9", "Forza", "d", Utc(2025, 6, 3, 20), 1)
        };
        var plays = new[] { Play(ActivityPlatform.Psn, "PPSA1", new DateTime(2026, 11, 1, 20, 0, 0, DateTimeKind.Utc)) };

        var result = YearReviewBuilder.Build(2026, London, hours, titles, unlocks, Now, plays, community).Community!;

        Assert.That(result.Games.Select(game => (game.Title, game.Unlocked, game.AchievementCount, game.Completion, game.AverageCompletion)), Is.EqualTo(new[]
        {
            ("Dirt Town", (int?)5, (int?)10, (double?)50, (double?)20),
            ("Forza", 1, 20, 5, 30),
            ("GTA VI", 2, 50, 4, 10)
        }));
        Assert.That((result.Games[0].LifetimeMinutes, result.Games[0].AverageMinutes, result.Games[0].MedianMinutes), Is.EqualTo(((int?)900, (int?)600, (int?)300)));
        Assert.That((result.Games[1].LifetimeMinutes, result.Games[1].AverageMinutes), Is.EqualTo(((int?)43, (int?)null)), "Only Steam has an average, but the owner's time shows anyway.");
        Assert.That(result.Games[2].LifetimeMinutes, Is.Null, "No total reported.");
        Assert.That((result.CompletionCompared, result.CompletionAboveAverage, result.PlaytimeCompared, result.PlaytimeAboveAverage), Is.EqualTo((3, 1, 1, 1)));

        // Only this year's unlocks with a known rate: 5% and 40%.
        Assert.That((result.UnlocksWithRarity, result.RareUnlocks, result.AverageUnlockRarity), Is.EqualTo((2, 1, (double?)22.5)));
    }

    [Test]
    public void ComparesWithTheTimeToBeatOnlyWithoutAnAveragePlaytime()
    {
        var titles = new Dictionary<(string, string), GameTitleRecord>
        {
            [(ActivityPlatform.Steam, "20")] = Title(ActivityPlatform.Steam, "20", "Dirt Town", null),
            [(ActivityPlatform.Nintendo, "zelda")] = Title(ActivityPlatform.Nintendo, "zelda", "Ocarina of Time", null),
            [(ActivityPlatform.Nintendo, "untimed")] = Title(ActivityPlatform.Nintendo, "untimed", "Untimed", null)
        };
        titles[(ActivityPlatform.Steam, "20")].CommunityAverageMinutes = 600;
        titles[(ActivityPlatform.Steam, "20")].TimeToBeatMainMinutes = 300;
        titles[(ActivityPlatform.Nintendo, "zelda")].TimeToBeatMainMinutes = 1800;
        titles[(ActivityPlatform.Nintendo, "zelda")].TimeToBeatSubmissions = 5;
        var community = new CommunityData { LifetimeMinutes = titles.Keys.ToDictionary(key => key, _ => 75) };
        var hours = new[]
        {
            Hour(ActivityPlatform.Steam, "20", Utc(2026, 5, 1, 20), 50),
            Hour(ActivityPlatform.Nintendo, "zelda", Utc(2026, 5, 2, 20), 40),
            Hour(ActivityPlatform.Nintendo, "untimed", Utc(2026, 5, 3, 20), 30)
        };

        var result = YearReviewBuilder.Build(2026, London, hours, titles, Array.Empty<AchievementUnlockRecord>(), Now, null, community).Community!;

        // The untimed game has neither achievements, an average nor a time to beat: nothing to compare.
        Assert.That(result.Games.Select(game => (game.Title, game.LifetimeMinutes, game.AverageMinutes, game.TimeToBeat?.MainMinutes, game.TimeToBeat?.Submissions)), Is.EqualTo(new[]
        {
            ("Dirt Town", (int?)75, (int?)600, (int?)null, (int?)null),
            ("Ocarina of Time", 75, null, 1800, 5)
        }));
        Assert.That((result.PlaytimeCompared, result.PlaytimeAboveAverage), Is.EqualTo((1, 0)), "A time to beat is not an average.");
    }

    [Test]
    public void HasNoCommunitySectionWithoutAnythingToCompare()
    {
        var titles = new Dictionary<(string, string), GameTitleRecord>(Titles);
        titles[(ActivityPlatform.Steam, "20")] = Title(ActivityPlatform.Steam, "20", "Dirt Town", null);
        titles[(ActivityPlatform.Steam, "20")].CommunityAverageMinutes = 600;

        // Steam figures without the owner's lifetime minutes, and a set without the average player's completion.
        var community = new CommunityData { AchievementSets = new[] { Set(ActivityPlatform.Steam, "20", "Dirt Town", 10, 5, null) } };
        var review = YearReviewBuilder.Build(2026, London, new[] { Hour(ActivityPlatform.Steam, "20", Utc(2026, 5, 1, 20), 60) }, titles,
            new[] { Unlock(ActivityPlatform.Steam, "20", "Dirt Town", "a", Utc(2026, 6, 1, 20), null) }, Now, null, community);

        Assert.That(review.Community, Is.Null);
    }

    [Test]
    public void SaysWhenTheYearsGamesCameOutWhenIgdbKnows()
    {
        var titles = new Dictionary<(string, string), GameTitleRecord>(Titles)
        {
            [(ActivityPlatform.Psn, "PPSA2")] = Title(ActivityPlatform.Psn, "PPSA2", "Grand Theft Auto VI", null),
            [(ActivityPlatform.Nintendo, "zelda")] = Title(ActivityPlatform.Nintendo, "zelda", "Ocarina of Time", null),
            [(ActivityPlatform.Steam, "30")] = Title(ActivityPlatform.Steam, "30", "Undated", null),
            // Its own copy: the shared titles must not gain a release date.
            [(ActivityPlatform.Steam, "20")] = Title(ActivityPlatform.Steam, "20", "Dirt Town", "Action|Racing")
        };
        titles[(ActivityPlatform.Psn, "PPSA2")].ReleaseDate = new DateOnly(2026, 11, 19);
        titles[(ActivityPlatform.Nintendo, "zelda")].ReleaseDate = new DateOnly(1998, 11, 21);
        titles[(ActivityPlatform.Steam, "20")].ReleaseDate = new DateOnly(2024, 6, 1);
        var plays = new[] { "PPSA2", "zelda", "30" }.Select(id => Play(id == "PPSA2" ? ActivityPlatform.Psn : id == "zelda" ? ActivityPlatform.Nintendo : ActivityPlatform.Steam, id, new DateTime(2026, 12, 1, 20, 0, 0, DateTimeKind.Utc))).ToArray();

        var games = YearReviewBuilder.Build(2026, London, new[] { Hour(ActivityPlatform.Steam, "20", Utc(2026, 5, 1, 20), 30) }, titles, Array.Empty<AchievementUnlockRecord>(), Now, plays).Games!;

        var releases = games.Releases!;
        Assert.That((releases.GamesDated, releases.ReleasedThisYear, releases.MedianYear), Is.EqualTo((3, 1, 2024)));
        Assert.That((releases.Oldest.Title, releases.Oldest.Platform, releases.Oldest.ReleaseDate), Is.EqualTo(("Ocarina of Time", ActivityPlatform.Nintendo, new DateOnly(1998, 11, 21))));
        Assert.That(games.Games.Single(game => game.TitleId == "PPSA2").ReleaseDate, Is.EqualTo(new DateOnly(2026, 11, 19)));
        Assert.That(YearReviewBuilder.Build(2026, London, new[] { Hour(ActivityPlatform.Steam, "x", Utc(2026, 5, 1, 20), 30) }, new Dictionary<(string, string), GameTitleRecord>
        {
            [(ActivityPlatform.Steam, "x")] = Title(ActivityPlatform.Steam, "x", "Undated", null)
        }, Array.Empty<AchievementUnlockRecord>(), Now).Games!.Releases, Is.Null, "no dates, no section");
    }

    [Test]
    public void HasNoGamesSectionWithoutAnyGames()
    {
        Assert.That(Build(2026).Games, Is.Null);
    }

    private static AchievementSyncRecord Set(string platform, string titleId, string name, int count, int unlocked, double? average) => new()
    {
        Platform = platform,
        TitleId = titleId,
        TitleName = name,
        Marker = "m",
        AchievementCount = count,
        UnlockedCount = unlocked,
        AverageCompletion = average
    };

    private static TitlePlayYearRecord Play(string platform, string titleId, DateTime lastPlayed) => new()
    {
        Platform = platform,
        TitleId = titleId,
        Year = lastPlayed.Year,
        LastPlayedAt = lastPlayed
    };

    private static Citr0sApp.Api.Features.YearReview.Types.YearReview Build(int year, params PlaytimeHourRecord[] hours) => Build(year, hours, Array.Empty<AchievementUnlockRecord>());

    private static Citr0sApp.Api.Features.YearReview.Types.YearReview Build(int year, PlaytimeHourRecord[] hours, params AchievementUnlockRecord[] unlocks) =>
        YearReviewBuilder.Build(year, London, hours, Titles, unlocks, Now);

    private static DateTime Utc(int year, int month, int day, int hour) => new(year, month, day, hour, 0, 0, DateTimeKind.Utc);

    private static PlaytimeHourRecord Hour(string platform, string titleId, DateTime hourStart, double minutes) => new()
    {
        Platform = platform,
        TitleId = titleId,
        HourStart = hourStart,
        Minutes = minutes
    };

    private static GameTitleRecord Title(string platform, string titleId, string title, string? genres) => new()
    {
        Platform = platform,
        TitleId = titleId,
        Title = title,
        Genres = genres
    };

    private static AchievementUnlockRecord Unlock(string platform, string titleId, string titleName, string id, DateTime unlockedAt, double? rarity, string? trophyType = null, int? gamerscore = null) => new()
    {
        Platform = platform,
        TitleId = titleId,
        TitleName = titleName,
        AchievementId = id,
        Name = "Achievement " + id,
        UnlockedAt = unlockedAt,
        RarityPercent = rarity,
        TrophyType = trophyType,
        Gamerscore = gamerscore
    };
}
