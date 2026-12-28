import {TestBed} from '@angular/core/testing';
import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {ActivityService} from './activity.service';
import {IActivityFeed, IRecentGames} from './types/activity-feed.type';
import {environment} from '../../environments/environment';

describe('ActivityService', () => {
    let service: ActivityService;
    let httpTesting: HttpTestingController;

    beforeEach(() => {
        TestBed.configureTestingModule({
            providers: [ActivityService, provideHttpClient(), provideHttpClientTesting()]
        });
        service = TestBed.inject(ActivityService);
        httpTesting = TestBed.inject(HttpTestingController);
    });

    afterEach(() => httpTesting.verify());

    it('should map the PascalCase feed to the view model', () => {
        let feed: IActivityFeed | undefined;
        service.getActivity().subscribe((result) => feed = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/activity`).flush({
            HasError: false,
            Entries: [{
                Platform: 'steam',
                TitleId: '20',
                Title: 'Dirt Town',
                ImageUrls: ['https://example.com/header.jpg'],
                StoreUrl: 'https://store.steampowered.com/app/20',
                LastPlayed: '2026-12-19T21:14:00Z',
                RecentMinutes: 90,
                LifetimeMinutes: null,
                RecentIsPartial: false
            }],
            Platforms: [{Platform: 'steam', LastUpdatedAt: null, IsStale: true}]
        });

        expect(feed?.entries[0]).toEqual({
            platform: 'steam',
            titleId: '20',
            title: 'Dirt Town',
            imageUrls: ['https://example.com/header.jpg'],
            storeUrl: 'https://store.steampowered.com/app/20',
            lastPlayed: new Date('2026-12-19T21:14:00Z'),
            recentMinutes: 90,
            lifetimeMinutes: null,
            recentIsPartial: false,
            lifetimeIsTracked: false
        });
        expect(feed?.platforms).toEqual([{platform: 'steam', lastUpdatedAt: null, isStale: true, profile: null, library: null}]);
    });

    it('should map console profiles and library stats', () => {
        let feed: IActivityFeed | undefined;
        service.getActivity().subscribe((result) => feed = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/activity`).flush({
            HasError: false,
            Entries: [],
            Platforms: [{
                Platform: 'psn',
                LastUpdatedAt: '2026-12-20T10:00:00Z',
                IsStale: false,
                Profile: {
                    Name: 'Citr0s',
                    Url: 'https://profile.playstation.com/Citr0s',
                    AvatarUrl: 'https://psn-rsc.prod.dl.playstation.net/avatar.png',
                    Status: 'offline',
                    CurrentGame: 'Horizon Forbidden West',
                    LastOnline: '2026-12-19T22:10:00Z'
                },
                Library: {
                    PlayedCount: 218,
                    RecentlyActiveCount: 3,
                    TotalPlaytimeMinutes: 60000,
                    Gamerscore: null,
                    AchievementsUnlocked: null,
                    TrophyLevel: 294,
                    Trophies: {Platinum: 10, Gold: 98, Silver: 439, Bronze: 2157}
                }
            }]
        });

        expect(feed?.platforms[0].profile).toEqual({
            name: 'Citr0s',
            url: 'https://profile.playstation.com/Citr0s',
            avatarUrl: 'https://psn-rsc.prod.dl.playstation.net/avatar.png',
            status: 'offline',
            currentGame: 'Horizon Forbidden West',
            lastOnline: new Date('2026-12-19T22:10:00Z')
        });
        expect(feed?.platforms[0].library).toEqual({
            playedCount: 218,
            recentlyActiveCount: 3,
            totalPlaytimeMinutes: 60000,
            gamerscore: null,
            achievementsUnlocked: null,
            trophyLevel: 294,
            trophies: {platinum: 10, gold: 98, silver: 439, bronze: 2157},
            trackedSince: null,
            daysPlayed: null
        });
    });

    it('should leave unknown presence empty', () => {
        let feed: IActivityFeed | undefined;
        service.getActivity().subscribe((result) => feed = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/activity`).flush({
            HasError: false,
            Entries: [],
            Platforms: [{Platform: 'xbox', LastUpdatedAt: null, IsStale: false, Profile: {Name: 'Citr0s', Url: 'https://x', Status: 'busy'}}]
        });

        expect(feed?.platforms[0].profile).toEqual({name: 'Citr0s', url: 'https://x', avatarUrl: null, status: null, currentGame: null, lastOnline: null});
    });
    it('should map a platform\'s recent games with achievements and community playtime', () => {
        let recent: IRecentGames | undefined;
        service.getRecentGames('steam').subscribe((result) => recent = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/activity/steam`).flush({
            HasError: false,
            Platform: 'steam',
            Status: {Platform: 'steam', LastUpdatedAt: '2026-12-20T10:00:00Z', IsStale: false},
            Games: [{
                Platform: 'steam',
                TitleId: '20',
                Title: 'Hades II',
                ImageUrls: ['https://example.com/hades.jpg'],
                StoreUrl: null,
                LastPlayed: '2026-12-19T21:14:00Z',
                RecentMinutes: 90,
                LifetimeMinutes: 3000,
                RecentIsPartial: false,
                ArtUrl: 'https://example.com/hades-art.jpg',
                Genres: ['Action'],
                Achievements: {
                    Unlocked: 20,
                    Total: 50,
                    Completion: 40,
                    AverageCompletion: 15.5,
                    SyncedAt: '2026-12-20T09:00:00Z',
                    LatestUnlocks: [{Name: 'First', IconUrl: null, UnlockedAt: '2026-12-19T21:00:00Z', RarityPercent: 2.5, TrophyType: null, Gamerscore: null}],
                    RarestUnlock: null
                },
                Community: {AverageMinutes: 2563, MedianMinutes: 1280}
            }, {
                Platform: 'steam',
                TitleId: '30',
                Title: 'Brotato',
                ImageUrls: [],
                StoreUrl: null,
                LastPlayed: null,
                RecentMinutes: null,
                LifetimeMinutes: null,
                RecentIsPartial: false,
                ArtUrl: null,
                Genres: [],
                Achievements: null,
                Community: null,
                TimeToBeat: {MainMinutes: null, ExtrasMinutes: 600, CompletionistMinutes: null, Submissions: 2}
            }]
        });

        expect(recent?.platform).toBe('steam');
        expect(recent?.status?.lastUpdatedAt).toEqual(new Date('2026-12-20T10:00:00Z'));
        const [hades, brotato] = recent!.games;
        expect(hades.artUrl).toBe('https://example.com/hades-art.jpg');
        expect(hades.genres).toEqual(['Action']);
        expect(hades.achievements).toEqual({
            unlocked: 20,
            total: 50,
            completion: 40,
            averageCompletion: 15.5,
            syncedAt: new Date('2026-12-20T09:00:00Z'),
            latestUnlocks: [{name: 'First', iconUrl: null, unlockedAt: new Date('2026-12-19T21:00:00Z'), rarityPercent: 2.5, trophyType: null, gamerscore: null}],
            rarestUnlock: null
        });
        expect(hades.community).toEqual({averageMinutes: 2563, medianMinutes: 1280});
        expect(brotato.achievements).toBeNull();
        expect(brotato.community).toBeNull();
        expect(hades.timeToBeat).toBeNull();
        expect(brotato.timeToBeat).toEqual({mainMinutes: null, extrasMinutes: 600, completionistMinutes: null, submissions: 2});
    });
});
