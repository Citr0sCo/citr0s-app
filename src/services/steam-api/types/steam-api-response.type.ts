import {SteamUserStatus} from './steam-user-status.type';

/** Payload shapes returned by the backend's /api/steam endpoints (PascalCase on the wire). */
export interface ISteamUserProfileResponse {
    AvatarUrl: string;
    LastOnline: Date;
    ProfileUrl: string;
    Status: SteamUserStatus;
    Username: string;
    GameId: number | null;
    GameExtraInfo: string | null;
}

export interface ISteamUserProfileDecorationResponse {
    AvatarBorder: string;
    ProfileBackground: string;
}

export interface ISteamOwnedGameStatsResponse {
    TotalOwned: number;
    Played: number;
    NeverPlayed: number;
    RecentlyActive: number;
    PlayedPercentage: number;
    NeverPlayedPercentage: number;
}

export interface ISteamGameSummaryResponse {
    AppId: number;
    IconUrl: string;
    Name: string;
    PlaytimeForeverInMinutes: number;
    PlaytimeLastTwoWeeksInMinutes: number;
}

export interface ISteamUserActivityResponse {
    Total: number;
    Games: ISteamGameSummaryResponse[];
}
