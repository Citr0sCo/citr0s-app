import {ActivityPlatform} from "../../activity/types/activity-feed.type";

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
    minutes: number;
    share: number;
    genres: string[];
}

export interface IPlaytimeSummary {
    trackedFrom: string;
    totalMinutes: number;
    gamesPlayed: number;
    daysPlayed: number;
    longestStreak: { days: number, from: string, to: string } | null;
    busiestDay: { date: string, minutes: number } | null;
    platforms: { platform: ActivityPlatform, minutes: number, gamesPlayed: number }[];
    topGames: IGameMinutes[];
    months: { month: number, minutes: number, gamesPlayed: number, topGame: IGameMinutes | null }[];
    weekdays: { day: Weekday, minutes: number }[];
    timesOfDay: { label: string, fromHour: number, toHour: number, minutes: number }[];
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

export interface IYearReview {
    year: number;
    isPartial: boolean;
    isSaved: boolean;
    generatedAt: Date;
    timeZone: string;
    playtime: IPlaytimeSummary | null;
    achievements: IAchievementSummary | null;
}
