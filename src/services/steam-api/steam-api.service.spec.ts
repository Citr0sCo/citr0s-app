import {TestBed} from '@angular/core/testing';
import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {SteamApiService} from './steam-api.service';
import {ISteamUserProfile} from './types/steam-user-profile.type';
import {ISteamUserProfileDecoration} from './types/steam-user-profile-decoration.type';
import {ISteamOwnedGameStats} from './types/steam-owned-game-stats.type';
import {environment} from '../../environments/environment';

describe('SteamApiService', () => {
    let service: SteamApiService;
    let httpTesting: HttpTestingController;

    beforeEach(() => {
        TestBed.configureTestingModule({
            providers: [SteamApiService, provideHttpClient(), provideHttpClientTesting()]
        });
        service = TestBed.inject(SteamApiService);
        httpTesting = TestBed.inject(HttpTestingController);
    });

    afterEach(() => httpTesting.verify());

    it('should read the API\'s configured account\'s profile, with no Steam ID of its own', () => {
        let profile: ISteamUserProfile | undefined;
        service.getUserProfile().subscribe((result) => profile = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/steam/profile`).flush({
            HasError: false,
            Username: 'Player',
            AvatarUrl: 'https://avatars.example.com/a.jpg',
            ProfileUrl: 'https://steamcommunity.com/id/player',
            Status: 1,
            LastOnline: '2026-12-20T12:00:00'
        });

        expect(profile?.username).toBe('Player');
        expect(profile?.profileUrl).toBe('https://steamcommunity.com/id/player');
    });

    it('should read the decoration and library stats from the account-free routes', () => {
        let decoration: ISteamUserProfileDecoration | undefined;
        let stats: ISteamOwnedGameStats | undefined;
        service.getUserProfileDecoration().subscribe((result) => decoration = result);
        service.getOwnedGameStats().subscribe((result) => stats = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/steam/decoration`).flush({
            HasError: false,
            AvatarBorder: 'https://example.com/frame.png',
            ProfileBackground: 'https://example.com/background.mp4'
        });
        httpTesting.expectOne(`${environment.apiBaseUrl}/api/steam/stats`).flush({
            HasError: false,
            TotalOwned: 10,
            Played: 6,
            NeverPlayed: 4,
            RecentlyActive: 2,
            PlayedPercentage: 60,
            NeverPlayedPercentage: 40
        });

        expect(decoration?.avatarBorder).toBe('https://example.com/frame.png');
        expect(stats?.totalOwned).toBe(10);
        expect(stats?.playedPercentage).toBe(60);
    });
});
