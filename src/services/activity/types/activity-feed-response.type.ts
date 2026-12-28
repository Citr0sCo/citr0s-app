/** Payload shape returned by the backend's /api/activity endpoint (PascalCase on the wire). */
export interface IActivityEntryResponse {
    Platform: string;
    TitleId: string;
    Title: string;
    ImageUrls: string[];
    StoreUrl: string | null;
    LastPlayed: string | null;
    RecentMinutes: number | null;
    LifetimeMinutes: number | null;
    RecentIsPartial: boolean;
    /** True when LifetimeMinutes is only what the dashboard recorded (Nintendo). */
    LifetimeIsTracked?: boolean;
}

export interface IPlatformProfileResponse {
    Name: string;
    Url: string;
    AvatarUrl?: string | null;
    Status?: string | null;
    CurrentGame?: string | null;
    LastOnline?: string | null;
}

export interface IPlatformLibraryResponse {
    PlayedCount: number;
    RecentlyActiveCount: number;
    TotalPlaytimeMinutes: number | null;
    Gamerscore: number | null;
    AchievementsUnlocked: number | null;
    TrophyLevel: number | null;
    Trophies: { Platinum: number; Gold: number; Silver: number; Bronze: number } | null;
    /** Nintendo: "yyyy-MM-dd", the console-local day tracking began. */
    TrackedSince?: string | null;
    DaysPlayed?: number | null;
}

export interface IActivityPlatformStatusResponse {
    Platform: string;
    LastUpdatedAt: string | null;
    IsStale: boolean;
    Profile?: IPlatformProfileResponse | null;
    Library?: IPlatformLibraryResponse | null;
}

export interface IActivityFeedResponse {
    HasError: boolean;
    Entries: IActivityEntryResponse[];
    Platforms: IActivityPlatformStatusResponse[];
}

export interface IRecentUnlockResponse {
    Name: string | null;
    IconUrl: string | null;
    UnlockedAt: string;
    RarityPercent: number | null;
    TrophyType: string | null;
    Gamerscore: number | null;
}

export interface IGameAchievementsResponse {
    Unlocked: number;
    Total: number;
    Completion: number;
    AverageCompletion: number | null;
    SyncedAt: string;
    LatestUnlocks: IRecentUnlockResponse[];
    RarestUnlock: IRecentUnlockResponse | null;
}

export interface IRecentGameResponse extends IActivityEntryResponse {
    ArtUrl: string | null;
    Genres: string[];
    Achievements: IGameAchievementsResponse | null;
    Community: { AverageMinutes: number; MedianMinutes: number | null } | null;
    TimeToBeat?: { MainMinutes: number | null; ExtrasMinutes: number | null; CompletionistMinutes: number | null; Submissions: number } | null;
    ReleaseDate?: string | null;
    Rating?: number | null;
    RatingCount?: number | null;
}

/** Payload shape returned by /api/activity/{platform}. */
export interface IRecentGamesResponse {
    HasError: boolean;
    Platform: string;
    Status: IActivityPlatformStatusResponse | null;
    Games: IRecentGameResponse[];
}
