export type ActivityPlatform = 'steam' | 'psn' | 'xbox';

export interface IActivityEntry {
    platform: ActivityPlatform;
    titleId: string;
    title: string;
    /** Cover candidates in preference order; the view falls back through them, then to a placeholder. */
    imageUrls: string[];
    storeUrl: string | null;
    lastPlayed: Date | null;
    /** Minutes in the last two weeks; null when the platform does not report playtime. */
    recentMinutes: number | null;
    lifetimeMinutes: number | null;
    /** True when recentMinutes covers less than two weeks of tracking. */
    recentIsPartial: boolean;
}

export type PresenceStatus = 'online' | 'away' | 'offline';

export interface IPlatformProfile {
    name: string;
    url: string;
    avatarUrl: string | null;
    /** Null when the platform did not say (a failed or throttled presence lookup). */
    status: PresenceStatus | null;
    /** The later of the platform's last-online time and the newest game played. */
    lastOnline: Date | null;
}

export interface ITrophyCounts {
    platinum: number;
    gold: number;
    silver: number;
    bronze: number;
}

/** Console collection stats: played titles only (consoles never report owned games). Unreported fields are null. */
export interface IPlatformLibrary {
    playedCount: number;
    recentlyActiveCount: number;
    totalPlaytimeMinutes: number | null;
    gamerscore: number | null;
    achievementsUnlocked: number | null;
    trophyLevel: number | null;
    trophies: ITrophyCounts | null;
}

export interface IActivityPlatformStatus {
    platform: ActivityPlatform;
    lastUpdatedAt: Date | null;
    isStale: boolean;
    profile: IPlatformProfile | null;
    library: IPlatformLibrary | null;
}

export interface IActivityFeed {
    entries: IActivityEntry[];
    platforms: IActivityPlatformStatus[];
}
