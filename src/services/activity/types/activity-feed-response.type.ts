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

export interface IActivityPlatformStatusResponse {
    Platform: string;
    LastUpdatedAt: string | null;
    IsStale: boolean;
}

export interface IActivityFeedResponse {
    HasError: boolean;
    Entries: IActivityEntryResponse[];
    Platforms: IActivityPlatformStatusResponse[];
}
