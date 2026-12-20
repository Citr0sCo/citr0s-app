import {inject, Injectable} from "@angular/core";
import {HttpClient} from "@angular/common/http";
import {map, Observable} from "rxjs";
import {environment} from "../../environments/environment";
import {ActivityPlatform, IActivityFeed, IPlatformLibrary, IPlatformProfile, PresenceStatus} from "./types/activity-feed.type";
import {IActivityFeedResponse, IPlatformLibraryResponse, IPlatformProfileResponse} from "./types/activity-feed-response.type";

const PRESENCE_STATUSES: PresenceStatus[] = ['online', 'away', 'offline'];

@Injectable()
export class ActivityService {

    private readonly _httpClient: HttpClient = inject(HttpClient);

    public getActivity(): Observable<IActivityFeed> {
        return this._httpClient.get<IActivityFeedResponse>(`${environment.apiBaseUrl}/api/activity`)
            .pipe(
                map((response: IActivityFeedResponse): IActivityFeed => {
                    return {
                        entries: (response.Entries ?? []).map((entry) => ({
                            platform: entry.Platform as ActivityPlatform,
                            titleId: entry.TitleId,
                            title: entry.Title,
                            imageUrls: entry.ImageUrls ?? [],
                            storeUrl: entry.StoreUrl,
                            lastPlayed: entry.LastPlayed ? new Date(entry.LastPlayed) : null,
                            recentMinutes: entry.RecentMinutes,
                            lifetimeMinutes: entry.LifetimeMinutes,
                            recentIsPartial: entry.RecentIsPartial
                        })),
                        platforms: (response.Platforms ?? []).map((platform) => ({
                            platform: platform.Platform as ActivityPlatform,
                            lastUpdatedAt: platform.LastUpdatedAt ? new Date(platform.LastUpdatedAt) : null,
                            isStale: platform.IsStale,
                            profile: platform.Profile ? this.mapProfile(platform.Profile) : null,
                            library: platform.Library ? this.mapLibrary(platform.Library) : null
                        }))
                    };
                })
            );
    }

    private mapProfile(profile: IPlatformProfileResponse): IPlatformProfile {
        const status = PRESENCE_STATUSES.find((known) => known === profile.Status) ?? null;
        return {
            name: profile.Name,
            url: profile.Url,
            avatarUrl: profile.AvatarUrl ?? null,
            status,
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
