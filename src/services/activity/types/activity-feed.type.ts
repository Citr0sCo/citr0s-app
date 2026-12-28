export type ActivityPlatform = 'steam' | 'psn' | 'xbox' | 'nintendo';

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
    /**
     * True when the platform has no lifetime figure, so lifetimeMinutes is only what the dashboard
     * has recorded since it began tracking (Nintendo).
     */
    lifetimeIsTracked: boolean;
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
    /** The game the platform reports is being played now; null when none or offline. */
    currentGame: string | null;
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
    /**
     * Nintendo: the day ("yyyy-MM-dd") the dashboard began recording. Set when the counts are only
     * what was recorded since then, as the platform shares no library or lifetime figures.
     */
    trackedSince: string | null;
    daysPlayed: number | null;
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

export interface IRecentUnlock {
    name: string | null;
    iconUrl: string | null;
    unlockedAt: Date;
    /** Share of players who have it, 0-100; null when the platform does not say. */
    rarityPercent: number | null;
    trophyType: string | null;
    gamerscore: number | null;
}

export interface IGameAchievements {
    unlocked: number;
    total: number;
    /** 0-100. */
    completion: number;
    /** How much of the set the average player unlocks, 0-100. */
    averageCompletion: number | null;
    syncedAt: Date;
    /** Newest first; only unlocks since 1 January of last year are kept. */
    latestUnlocks: IRecentUnlock[];
    rarestUnlock: IRecentUnlock | null;
}

/** Steam only: how long owners play the game, from SteamSpy's estimates. */
export interface ICommunityPlaytime {
    averageMinutes: number;
    medianMinutes: number | null;
}

/** How long IGDB's players take to beat the game, in minutes; null where no one said. */
export interface ITimeToBeat {
    mainMinutes: number | null;
    extrasMinutes: number | null;
    completionistMinutes: number | null;
    submissions: number;
}

export interface IRecentGame extends IActivityEntry {
    artUrl: string | null;
    genres: string[];
    /** Null until the set has been read, or when the game has none. */
    achievements: IGameAchievements | null;
    community: ICommunityPlaytime | null;
    timeToBeat: ITimeToBeat | null;
    /** When the game first came out ("yyyy-MM-dd"), from IGDB. */
    releaseDate: string | null;
    /** IGDB's rating out of 100 and how many ratings it comes from; null when unrated. */
    rating: number | null;
    ratingCount: number | null;
}

export interface IRecentGames {
    platform: ActivityPlatform;
    status: IActivityPlatformStatus | null;
    /** Most recently played first. */
    games: IRecentGame[];
}
