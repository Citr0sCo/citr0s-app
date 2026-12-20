import {inject, Injectable} from "@angular/core";
import {HttpClient} from "@angular/common/http";
import {map, Observable} from "rxjs";
import {environment} from "../../environments/environment";
import {ActivityPlatform, IActivityFeed} from "./types/activity-feed.type";
import {IActivityFeedResponse} from "./types/activity-feed-response.type";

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
                            isStale: platform.IsStale
                        }))
                    };
                })
            );
    }
}
