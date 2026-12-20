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
        expect(feed?.platforms).toEqual([{platform: 'steam', lastUpdatedAt: null, isStale: true}]);
    });
});
