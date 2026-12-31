import {ActivityPlatform, ITimeToBeat} from "../../activity/types/activity-feed.type";

/** Monday first, as the API sends them. JavaScript's 0 = Sunday numbering. */
export type Weekday = 0 | 1 | 2 | 3 | 4 | 5 | 6;

export interface IYearReviewYears {
    years: number[];
    currentYear: number;
}

export interface IGameMinutes {
    platform: ActivityPlatform;
    titleId: string;
    title: string;
    imageUrl: string | null;
    /** Wide artwork for backgrounds; fall back to imageUrl. */
    artUrl: string | null;
    minutes: number;
    share: number;
    genres: string[];
}

/** A game played in the year, known from playtime, unlocks or the platform's last-played date. */
export interface IPlayedGame {
    platform: ActivityPlatform;
    titleId: string;
    title: string;
    imageUrl: string | null;
    artUrl: string | null;
    genres: string[];
    /** Tracked minutes; 0 when no hourly playtime was tracked for it. */
    minutes: number;
    unlocks: number;
    lastPlayed: Date | null;
    /** When the game first came out ("yyyy-MM-dd"), from IGDB; null when unknown. */
    releaseDate: string | null;
}

/** When the year's games came out, from IGDB; the figures cover only the games with a known date. */
export interface IReleaseSummary {
    gamesDated: number;
    releasedThisYear: number;
    medianYear: number;
    oldest: { platform: ActivityPlatform, titleId: string, title: string, releaseDate: string };
}

export interface IGameSummary {
    gamesPlayed: number;
    platforms: { platform: ActivityPlatform, count: number }[];
    /** Most played first, then most unlocks, then most recent. */
    games: IPlayedGame[];
    /** Genres by how many of the year's games they cover. */
    genres: { genre: string, games: number, share: number }[];
    releases: IReleaseSummary | null;
}

export interface IPlatformMinutes {
    platform: ActivityPlatform;
    minutes: number;
    gamesPlayed: number;
}

export interface IMonthDayMinutes {
    day: number;
    minutes: number;
    platforms: IPlatformMinutes[];
}

export interface IPlaytimeSummary {
    trackedFrom: string;
    totalMinutes: number;
    gamesPlayed: number;
    daysPlayed: number;
    longestStreak: { days: number, from: string, to: string } | null;
    busiestDay: { date: string, minutes: number } | null;
    platforms: IPlatformMinutes[];
    topGames: IGameMinutes[];
    months: { month: number, minutes: number, gamesPlayed: number, topGame: IGameMinutes | null, platforms: IPlatformMinutes[], days: IMonthDayMinutes[] }[];
    weekdays: { day: Weekday, minutes: number, platforms: IPlatformMinutes[] }[];
    timesOfDay: { label: string, fromHour: number, toHour: number, minutes: number, platforms: IPlatformMinutes[] }[];
    genres: { genre: string, minutes: number, share: number }[];
}

export interface IRareUnlock {
    platform: ActivityPlatform;
    title: string;
    name: string | null;
    iconUrl: string | null;
    rarityPercent: number;
    trophyType: string | null;
    unlockedAt: Date;
}

export interface IAchievementSummary {
    total: number;
    daysWithUnlocks: number;
    busiestDay: { date: string, count: number } | null;
    platforms: { platform: ActivityPlatform, count: number }[];
    months: { month: number, count: number }[];
    weekdays: { day: Weekday, count: number }[];
    topGames: { platform: ActivityPlatform, title: string, count: number }[];
    rarest: IRareUnlock[];
    trophies: { platinum: number, gold: number, silver: number, bronze: number } | null;
    gamerscore: number;
}

/** A game of the year against other players; either comparison may be missing. */
export interface ICommunityGame {
    platform: ActivityPlatform;
    titleId: string;
    title: string;
    imageUrl: string | null;
    artUrl: string | null;
    /** Achievements unlocked ever, of achievementCount. */
    unlocked: number | null;
    achievementCount: number | null;
    /** The owner's and the average player's share of the achievements, 0-100. */
    completion: number | null;
    averageCompletion: number | null;
    /** Lifetime minutes: the owner's on any platform, and the average and median Steam owner's (SteamSpy). */
    lifetimeMinutes: number | null;
    averageMinutes: number | null;
    medianMinutes: number | null;
    /** IGDB's time to beat, for games with lifetime minutes but no average. */
    timeToBeat: ITimeToBeat | null;
}

export interface ICommunitySummary {
    games: ICommunityGame[];
    completionCompared: number;
    completionAboveAverage: number;
    playtimeCompared: number;
    playtimeAboveAverage: number;
    unlocksWithRarity: number;
    rareUnlocks: number;
    rareBelowPercent: number;
    /** On average, the share of players who have each of the year's unlocks, 0-100. */
    averageUnlockRarity: number | null;
}

export interface IYearReview {
    year: number;
    isPartial: boolean;
    isSaved: boolean;
    generatedAt: Date;
    timeZone: string;
    playtime: IPlaytimeSummary | null;
    achievements: IAchievementSummary | null;
    games: IGameSummary | null;
    community: ICommunitySummary | null;
}
