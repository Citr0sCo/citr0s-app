import {inject, Injectable} from "@angular/core";
import {HttpClient} from "@angular/common/http";
import {map, Observable} from "rxjs";
import {environment} from "../../environments/environment";
import {ActivityPlatform, ITimeToBeat} from "../activity/types/activity-feed.type";
import {IAchievementSummary, ICommunitySummary, IGameMinutes, IGameSummary, IPlatformMinutes, IPlaytimeSummary, IYearReview, IYearReviewYears, Weekday} from "./types/year-review.type";

/* The API keeps .NET's PascalCase names; these are its shapes, loosely typed and mapped below. */
type Json = Record<string, any>; // eslint-disable-line @typescript-eslint/no-explicit-any

@Injectable()
export class YearReviewService {

    private readonly _httpClient: HttpClient = inject(HttpClient);

    public getYears(): Observable<IYearReviewYears> {
        return this._httpClient.get<Json>(`${environment.apiBaseUrl}/api/year-review`)
            .pipe(map((response) => ({years: response['Years'] ?? [], currentYear: response['CurrentYear']})));
    }

    public getReview(year: number): Observable<IYearReview> {
        return this._httpClient.get<Json>(`${environment.apiBaseUrl}/api/year-review/${year}`)
            .pipe(map((response) => YearReviewService.mapReview(response['Review'])));
    }

    public static mapReview(review: Json): IYearReview {
        return {
            year: review['Year'],
            isPartial: review['IsPartial'],
            isSaved: review['IsSaved'],
            generatedAt: new Date(review['GeneratedAt']),
            timeZone: review['TimeZone'],
            playtime: review['Playtime'] ? YearReviewService.mapPlaytime(review['Playtime']) : null,
            achievements: review['Achievements'] ? YearReviewService.mapAchievements(review['Achievements']) : null,
            games: review['Games'] ? YearReviewService.mapGames(review['Games']) : null,
            community: review['Community'] ? YearReviewService.mapCommunity(review['Community']) : null
        };
    }

    private static mapCommunity(community: Json): ICommunitySummary {
        return {
            games: (community['Games'] ?? []).map((game: Json) => ({
                platform: game['Platform'] as ActivityPlatform,
                titleId: game['TitleId'],
                title: game['Title'],
                imageUrl: game['ImageUrl'] ?? null,
                artUrl: game['ArtUrl'] ?? null,
                unlocked: game['Unlocked'] ?? null,
                achievementCount: game['AchievementCount'] ?? null,
                completion: game['Completion'] ?? null,
                averageCompletion: game['AverageCompletion'] ?? null,
                lifetimeMinutes: game['LifetimeMinutes'] ?? null,
                averageMinutes: game['AverageMinutes'] ?? null,
                medianMinutes: game['MedianMinutes'] ?? null,
                timeToBeat: YearReviewService.mapTimeToBeat(game['TimeToBeat'])
            })),
            completionCompared: community['CompletionCompared'] ?? 0,
            completionAboveAverage: community['CompletionAboveAverage'] ?? 0,
            playtimeCompared: community['PlaytimeCompared'] ?? 0,
            playtimeAboveAverage: community['PlaytimeAboveAverage'] ?? 0,
            unlocksWithRarity: community['UnlocksWithRarity'] ?? 0,
            rareUnlocks: community['RareUnlocks'] ?? 0,
            rareBelowPercent: community['RareBelowPercent'] ?? 10,
            averageUnlockRarity: community['AverageUnlockRarity'] ?? null
        };
    }

    private static mapTimeToBeat(times: Json | null | undefined): ITimeToBeat | null {
        return times ? {
            mainMinutes: times['MainMinutes'] ?? null,
            extrasMinutes: times['ExtrasMinutes'] ?? null,
            completionistMinutes: times['CompletionistMinutes'] ?? null,
            submissions: times['Submissions'] ?? 0
        } : null;
    }

    private static mapGames(games: Json): IGameSummary {
        return {
            gamesPlayed: games['GamesPlayed'],
            platforms: (games['Platforms'] ?? []).map((platform: Json) => ({platform: platform['Platform'] as ActivityPlatform, count: platform['Count']})),
            games: (games['Games'] ?? []).map((game: Json) => ({
                platform: game['Platform'] as ActivityPlatform,
                titleId: game['TitleId'],
                title: game['Title'],
                imageUrl: game['ImageUrl'] ?? null,
                artUrl: game['ArtUrl'] ?? null,
                genres: game['Genres'] ?? [],
                minutes: game['Minutes'] ?? 0,
                unlocks: game['Unlocks'] ?? 0,
                lastPlayed: game['LastPlayed'] ? new Date(game['LastPlayed']) : null,
                releaseDate: game['ReleaseDate'] ?? null
            })),
            genres: (games['Genres'] ?? []).map((genre: Json) => ({genre: genre['Genre'], games: genre['Games'], share: genre['Share']})),
            releases: games['Releases']
                ? {
                    gamesDated: games['Releases']['GamesDated'],
                    releasedThisYear: games['Releases']['ReleasedThisYear'],
                    medianYear: games['Releases']['MedianYear'],
                    oldest: {
                        platform: games['Releases']['Oldest']['Platform'] as ActivityPlatform,
                        titleId: games['Releases']['Oldest']['TitleId'],
                        title: games['Releases']['Oldest']['Title'],
                        releaseDate: games['Releases']['Oldest']['ReleaseDate']
                    }
                }
                : null
        };
    }

    private static mapGame(game: Json): IGameMinutes {
        return {
            platform: game['Platform'] as ActivityPlatform,
            titleId: game['TitleId'],
            title: game['Title'],
            imageUrl: game['ImageUrl'] ?? null,
            artUrl: game['ArtUrl'] ?? null,
            minutes: game['Minutes'],
            share: game['Share'],
            genres: game['Genres'] ?? []
        };
    }

    /** Reviews saved before the split existed have no platforms here. */
    private static mapPlatforms(period: Json): IPlatformMinutes[] {
        return (period['Platforms'] ?? []).map((platform: Json) => ({
            platform: platform['Platform'] as ActivityPlatform,
            minutes: platform['Minutes'],
            gamesPlayed: platform['GamesPlayed']
        }));
    }

    private static mapPlaytime(playtime: Json): IPlaytimeSummary {
        const streak = playtime['LongestStreak'];
        const busiest = playtime['BusiestDay'];
        return {
            trackedFrom: playtime['TrackedFrom'],
            totalMinutes: playtime['TotalMinutes'],
            gamesPlayed: playtime['GamesPlayed'],
            daysPlayed: playtime['DaysPlayed'],
            longestStreak: streak ? {days: streak['Days'], from: streak['From'], to: streak['To']} : null,
            busiestDay: busiest ? {date: busiest['Date'], minutes: busiest['Minutes']} : null,
            platforms: YearReviewService.mapPlatforms(playtime),
            topGames: (playtime['TopGames'] ?? []).map(YearReviewService.mapGame),
            months: (playtime['Months'] ?? []).map((month: Json) => ({
                month: month['Month'],
                minutes: month['Minutes'],
                gamesPlayed: month['GamesPlayed'],
                topGame: month['TopGame'] ? YearReviewService.mapGame(month['TopGame']) : null,
                platforms: YearReviewService.mapPlatforms(month),
                days: (month['Days'] ?? []).map((day: Json) => ({
                    day: day['Day'],
                    minutes: day['Minutes'],
                    platforms: YearReviewService.mapPlatforms(day)
                }))
            })),
            weekdays: (playtime['Weekdays'] ?? []).map((day: Json) => ({day: day['Day'] as Weekday, minutes: day['Minutes'], platforms: YearReviewService.mapPlatforms(day)})),
            timesOfDay: (playtime['TimesOfDay'] ?? []).map((slot: Json) => ({
                label: slot['Label'],
                fromHour: slot['FromHour'],
                toHour: slot['ToHour'],
                minutes: slot['Minutes'],
                platforms: YearReviewService.mapPlatforms(slot)
            })),
            genres: (playtime['Genres'] ?? []).map((genre: Json) => ({genre: genre['Genre'], minutes: genre['Minutes'], share: genre['Share']}))
        };
    }

    private static mapAchievements(achievements: Json): IAchievementSummary {
        const busiest = achievements['BusiestDay'];
        const trophies = achievements['Trophies'];
        return {
            total: achievements['Total'],
            daysWithUnlocks: achievements['DaysWithUnlocks'],
            busiestDay: busiest ? {date: busiest['Date'], count: busiest['Count']} : null,
            platforms: (achievements['Platforms'] ?? []).map((platform: Json) => ({platform: platform['Platform'] as ActivityPlatform, count: platform['Count']})),
            months: (achievements['Months'] ?? []).map((month: Json) => ({month: month['Month'], count: month['Count']})),
            weekdays: (achievements['Weekdays'] ?? []).map((day: Json) => ({day: day['Day'] as Weekday, count: day['Count']})),
            topGames: (achievements['TopGames'] ?? []).map((game: Json) => ({platform: game['Platform'] as ActivityPlatform, title: game['Title'], count: game['Count']})),
            rarest: (achievements['Rarest'] ?? []).map((unlock: Json) => ({
                platform: unlock['Platform'] as ActivityPlatform,
                title: unlock['Title'],
                name: unlock['Name'] ?? null,
                iconUrl: unlock['IconUrl'] ?? null,
                rarityPercent: unlock['RarityPercent'],
                trophyType: unlock['TrophyType'] ?? null,
                unlockedAt: new Date(unlock['UnlockedAt'])
            })),
            trophies: trophies
                ? {platinum: trophies['Platinum'], gold: trophies['Gold'], silver: trophies['Silver'], bronze: trophies['Bronze']}
                : null,
            gamerscore: achievements['Gamerscore'] ?? 0
        };
    }
}
