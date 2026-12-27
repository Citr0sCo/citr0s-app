import {inject, Injectable} from "@angular/core";
import {HttpClient} from "@angular/common/http";
import {map, Observable} from "rxjs";
import {environment} from "../../environments/environment";
import {ISteamUserProfile} from "./types/steam-user-profile.type";
import {ISteamUserProfileDecoration} from "./types/steam-user-profile-decoration.type";
import {ISteamOwnedGameStats} from "./types/steam-owned-game-stats.type";
import {
    ISteamOwnedGameStatsResponse,
    ISteamUserProfileDecorationResponse,
    ISteamUserProfileResponse
} from "./types/steam-api-response.type";

@Injectable()
export class SteamApiService {

    private readonly _httpClient: HttpClient = inject(HttpClient);

    // The account is the API's ASPNETCORE_STEAM_ID, so none is passed from here.
    public getUserProfile(): Observable<ISteamUserProfile> {
        return this._httpClient.get<ISteamUserProfileResponse>(`${environment.apiBaseUrl}/api/steam/profile`)
            .pipe(
                map((response: ISteamUserProfileResponse): ISteamUserProfile => {
                    return {
                        avatarUrl: response.AvatarUrl,
                        gameExtraInfo: response.GameExtraInfo ?? null,
                        gameId: response.GameId ?? null,
                        lastOnline: response.LastOnline,
                        profileUrl: response.ProfileUrl,
                        status: response.Status,
                        username: response.Username,
                    };
                })
            );
    }

    public getUserProfileDecoration(): Observable<ISteamUserProfileDecoration> {
        return this._httpClient.get<ISteamUserProfileDecorationResponse>(`${environment.apiBaseUrl}/api/steam/decoration`)
            .pipe(
                map((response: ISteamUserProfileDecorationResponse): ISteamUserProfileDecoration => {
                    return {
                        avatarBorder: response.AvatarBorder,
                        profileBackground: response.ProfileBackground
                    };
                })
            );
    }

    public getOwnedGameStats(): Observable<ISteamOwnedGameStats> {
        return this._httpClient.get<ISteamOwnedGameStatsResponse>(`${environment.apiBaseUrl}/api/steam/stats`)
            .pipe(
                map((response: ISteamOwnedGameStatsResponse): ISteamOwnedGameStats => {
                    return {
                        totalOwned: response.TotalOwned,
                        played: response.Played,
                        neverPlayed: response.NeverPlayed,
                        recentlyActive: response.RecentlyActive,
                        playedPercentage: response.PlayedPercentage,
                        neverPlayedPercentage: response.NeverPlayedPercentage
                    };
                })
            );
    }
}
