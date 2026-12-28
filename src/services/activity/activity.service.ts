import {inject, Injectable} from "@angular/core";
import {HttpClient} from "@angular/common/http";
import {map, Observable} from "rxjs";
import {environment} from "../../environments/environment";
import {
    ActivityPlatform,
    IActivityEntry,
    IActivityFeed,
    IActivityPlatformStatus,
    IPlatformLibrary,
    IPlatformProfile,
    IRecentGames,
    IRecentUnlock,
    PresenceStatus
} from "./types/activity-feed.type";
import {
    IActivityEntryResponse,
    IActivityFeedResponse,
    IActivityPlatformStatusResponse,
    IPlatformLibraryResponse,
    IPlatformProfileResponse,
    IRecentGamesResponse,
    IRecentUnlockResponse
} from "./types/activity-feed-response.type";

const PRESENCE_STATUSES: PresenceStatus[] = ['online', 'away', 'offline'];

@Injectable()
export class ActivityService {

    private readonly _httpClient: HttpClient = inject(HttpClient);

    public getActivity(): Observable<IActivityFeed> {
        return this._httpClient.get<IActivityFeedResponse>(`${environment.apiBaseUrl}/api/activity`)
            .pipe(
                map((response: IActivityFeedResponse): IActivityFeed => {
                    return {
                        entries: (response.Entries ?? []).map((entry) => this.mapEntry(entry)),
                        platforms: (response.Platforms ?? []).map((platform) => this.mapStatus(platform))
                    };
                })
            );
    }

    /** One platform's recent games with achievement progress and community figures. */
    public getRecentGames(platform: ActivityPlatform): Observable<IRecentGames> {
        return this._httpClient.get<IRecentGamesResponse>(`${environment.apiBaseUrl}/api/activity/${platform}`)
            .pipe(
                map((response: IRecentGamesResponse): IRecentGames => ({
                    platform: response.Platform as ActivityPlatform,
                    status: response.Status ? this.mapStatus(response.Status) : null,
                    games: (response.Games ?? []).map((game) => ({
                        ...this.mapEntry(game),
                        artUrl: game.ArtUrl ?? null,
                        genres: game.Genres ?? [],
                        achievements: game.Achievements
                            ? {
                                unlocked: game.Achievements.Unlocked,
                                total: game.Achievements.Total,
                                completion: game.Achievements.Completion,
                                averageCompletion: game.Achievements.AverageCompletion ?? null,
                                syncedAt: new Date(game.Achievements.SyncedAt),
                                latestUnlocks: (game.Achievements.LatestUnlocks ?? []).map((unlock) => this.mapUnlock(unlock)),
                                rarestUnlock: game.Achievements.RarestUnlock ? this.mapUnlock(game.Achievements.RarestUnlock) : null
                            }
                            : null,
                        community: game.Community
                            ? {averageMinutes: game.Community.AverageMinutes, medianMinutes: game.Community.MedianMinutes ?? null}
                            : null,
                        timeToBeat: game.TimeToBeat
                            ? {
                                mainMinutes: game.TimeToBeat.MainMinutes ?? null,
                                extrasMinutes: game.TimeToBeat.ExtrasMinutes ?? null,
                                completionistMinutes: game.TimeToBeat.CompletionistMinutes ?? null,
                                submissions: game.TimeToBeat.Submissions
                            }
                            : null,
                        releaseDate: game.ReleaseDate ?? null,
                        rating: game.Rating ?? null,
                        ratingCount: game.RatingCount ?? null
                    }))
                }))
            );
    }

    private mapEntry(entry: IActivityEntryResponse): IActivityEntry {
        return {
            platform: entry.Platform as ActivityPlatform,
            titleId: entry.TitleId,
            title: entry.Title,
            imageUrls: entry.ImageUrls ?? [],
            storeUrl: entry.StoreUrl,
            lastPlayed: entry.LastPlayed ? new Date(entry.LastPlayed) : null,
            recentMinutes: entry.RecentMinutes,
            lifetimeMinutes: entry.LifetimeMinutes,
            recentIsPartial: entry.RecentIsPartial,
            lifetimeIsTracked: entry.LifetimeIsTracked ?? false
        };
    }

    private mapStatus(platform: IActivityPlatformStatusResponse): IActivityPlatformStatus {
        return {
            platform: platform.Platform as ActivityPlatform,
            lastUpdatedAt: platform.LastUpdatedAt ? new Date(platform.LastUpdatedAt) : null,
            isStale: platform.IsStale,
            profile: platform.Profile ? this.mapProfile(platform.Profile) : null,
            library: platform.Library ? this.mapLibrary(platform.Library) : null
        };
    }

    private mapUnlock(unlock: IRecentUnlockResponse): IRecentUnlock {
        return {
            name: unlock.Name ?? null,
            iconUrl: unlock.IconUrl ?? null,
            unlockedAt: new Date(unlock.UnlockedAt),
            rarityPercent: unlock.RarityPercent ?? null,
            trophyType: unlock.TrophyType ?? null,
            gamerscore: unlock.Gamerscore ?? null
        };
    }

    private mapProfile(profile: IPlatformProfileResponse): IPlatformProfile {
        const status = PRESENCE_STATUSES.find((known) => known === profile.Status) ?? null;
        return {
            name: profile.Name,
            url: profile.Url,
            avatarUrl: profile.AvatarUrl ?? null,
            status,
            currentGame: profile.CurrentGame ?? null,
            lastOnline: profile.LastOnline ? new Date(profile.LastOnline) : null
        };
    }

    private mapLibrary(library: IPlatformLibraryResponse): IPlatformLibrary {
        return {
            playedCount: library.PlayedCount,
            recentlyActiveCount: library.RecentlyActiveCount,
            totalPlaytimeMinutes: library.TotalPlaytimeMinutes,
            gamerscore: library.Gamerscore,
            achievementsUnlocked: library.AchievementsUnlocked,
            trophyLevel: library.TrophyLevel,
            trackedSince: library.TrackedSince ?? null,
            daysPlayed: library.DaysPlayed ?? null,
            trophies: library.Trophies
                ? {
                    platinum: library.Trophies.Platinum,
                    gold: library.Trophies.Gold,
                    silver: library.Trophies.Silver,
                    bronze: library.Trophies.Bronze
                }
                : null
        };
    }
}
