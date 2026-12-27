import {SteamUserStatus} from "./steam-user-status.type";

export interface ISteamUserProfile {
    avatarUrl: string;
    gameExtraInfo: string | null;
    gameId: number | null;
    lastOnline: Date;
    profileUrl: string;
    status: SteamUserStatus;
    username: string;
}