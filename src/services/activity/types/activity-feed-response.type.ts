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
}

export interface IPlatformProfileResponse {
    Name: string;
    Url: string;
    AvatarUrl?: string | null;
    Status?: string | null;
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
