import {TestBed} from '@angular/core/testing';
import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {ActivityService} from './activity.service';
import {IActivityFeed} from './types/activity-feed.type';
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
            recentIsPartial: false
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
            lastOnline: new Date('2026-12-19T22:10:00Z')
        });
        expect(feed?.platforms[0].library).toEqual({
            playedCount: 218,
            recentlyActiveCount: 3,
            totalPlaytimeMinutes: 60000,
            gamerscore: null,
            achievementsUnlocked: null,
            trophyLevel: 294,
            trophies: {platinum: 10, gold: 98, silver: 439, bronze: 2157}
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

        expect(feed?.platforms[0].profile).toEqual({name: 'Citr0s', url: 'https://x', avatarUrl: null, status: null, lastOnline: null});
    });
});
