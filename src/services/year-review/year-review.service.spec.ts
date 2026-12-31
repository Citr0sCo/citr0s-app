import {TestBed} from '@angular/core/testing';
import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {YearReviewService} from './year-review.service';
import {IYearReview, IYearReviewYears} from './types/year-review.type';
import {environment} from '../../environments/environment';

describe('YearReviewService', () => {
    let service: YearReviewService;
    let httpTesting: HttpTestingController;

    beforeEach(() => {
        TestBed.configureTestingModule({
            providers: [YearReviewService, provideHttpClient(), provideHttpClientTesting()]
        });
        service = TestBed.inject(YearReviewService);
        httpTesting = TestBed.inject(HttpTestingController);
    });

    afterEach(() => httpTesting.verify());

    it('should map the list of years', () => {
        let years: IYearReviewYears | undefined;
        service.getYears().subscribe((result) => years = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/year-review`).flush({HasError: false, Years: [2026, 2025], CurrentYear: 2026});

        expect(years).toEqual({years: [2026, 2025], currentYear: 2026});
    });

    it('should map a full review from PascalCase', () => {
        let review: IYearReview | undefined;
        service.getReview(2026).subscribe((result) => review = result);

        const game = {Platform: 'psn', TitleId: 'p1', Title: 'Astro Bot', ImageUrl: null, Minutes: 300, Share: 0.6, Genres: ['Platformer']};
        httpTesting.expectOne(`${environment.apiBaseUrl}/api/year-review/2026`).flush({
            HasError: false,
            Review: {
                Year: 2026,
                IsPartial: true,
                IsSaved: false,
                GeneratedAt: '2026-12-20T12:00:00Z',
                TimeZone: 'Europe/London',
                Playtime: {
                    TrackedFrom: '2026-12-20',
                    TotalMinutes: 500,
                    GamesPlayed: 2,
                    DaysPlayed: 1,
                    LongestStreak: {Days: 1, From: '2026-12-20', To: '2026-12-20'},
                    BusiestDay: {Date: '2026-12-20', Minutes: 500},
                    Platforms: [{Platform: 'psn', Minutes: 300, GamesPlayed: 1}],
                    TopGames: [game],
                    Months: [{Month: 12, Minutes: 500, GamesPlayed: 2, TopGame: game, Days: [
                        {Day: 20, Minutes: 300, Platforms: [{Platform: 'psn', Minutes: 300, GamesPlayed: 1}]},
                        {Day: 21, Minutes: 200}
                    ]}],
                    Weekdays: [{Day: 0, Minutes: 500, Platforms: [{Platform: 'psn', Minutes: 500, GamesPlayed: 2}]}],
                    TimesOfDay: [{Label: 'Evening', FromHour: 18, ToHour: 24, Minutes: 500}],
                    Genres: [{Genre: 'Platformer', Minutes: 300, Share: 1}]
                },
                Achievements: {
                    Total: 3,
                    DaysWithUnlocks: 1,
                    BusiestDay: {Date: '2026-12-20', Count: 3},
                    Platforms: [{Platform: 'xbox', Count: 3}],
                    Months: [{Month: 12, Count: 3}],
                    Weekdays: [{Day: 0, Count: 3}],
                    TopGames: [{Platform: 'xbox', Title: 'Brotato', Count: 3}],
                    Rarest: [{Platform: 'xbox', Title: 'Brotato', Name: 'Hard', IconUrl: null, RarityPercent: 0.5, TrophyType: null, UnlockedAt: '2026-12-20T20:00:00Z'}],
                    Trophies: null,
                    Gamerscore: 60
                }
            }
        });

        expect(review?.isPartial).toBeTrue();
        expect(review?.generatedAt).toEqual(new Date('2026-12-20T12:00:00Z'));
        expect(review?.playtime?.months[0].topGame?.title).toBe('Astro Bot');
        expect(review?.playtime?.weekdays).toEqual([{day: 0, minutes: 500, platforms: [{platform: 'psn', minutes: 500, gamesPlayed: 2}]}]);
        // A review saved before the split existed.
        expect(review?.playtime?.months[0].platforms).toEqual([]);
        expect(review?.playtime?.months[0].days).toEqual([
            {day: 20, minutes: 300, platforms: [{platform: 'psn', minutes: 300, gamesPlayed: 1}]},
            {day: 21, minutes: 200, platforms: []}
        ]);
        expect(review?.playtime?.longestStreak).toEqual({days: 1, from: '2026-12-20', to: '2026-12-20'});
        expect(review?.achievements?.rarest[0].unlockedAt).toEqual(new Date('2026-12-20T20:00:00Z'));
        expect(review?.achievements?.trophies).toBeNull();
        expect(review?.achievements?.gamerscore).toBe(60);
    });

    it('should leave missing sections empty', () => {
        let review: IYearReview | undefined;
        service.getReview(2025).subscribe((result) => review = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/year-review/2025`).flush({
            HasError: false,
            Review: {Year: 2025, IsPartial: false, IsSaved: true, GeneratedAt: '2027-01-01T00:00:00Z', TimeZone: 'UTC', Playtime: null, Achievements: null}
        });

        expect(review?.playtime).toBeNull();
        expect(review?.achievements).toBeNull();
        expect(review?.games).toBeNull();
        expect(review?.community).toBeNull();
        expect(review?.isSaved).toBeTrue();
    });

    it('should map the games of the year', () => {
        let review: IYearReview | undefined;
        service.getReview(2026).subscribe((result) => review = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/year-review/2026`).flush({
            HasError: false,
            Review: {
                Year: 2026, IsPartial: true, IsSaved: false, GeneratedAt: '2026-12-20T12:00:00Z', TimeZone: 'UTC', Playtime: null, Achievements: null,
                Games: {
                    GamesPlayed: 2,
                    Platforms: [{Platform: 'psn', Count: 2}],
                    Games: [
                        {Platform: 'psn', TitleId: 'p1', Title: 'Astro Bot', ImageUrl: 'https://img/a.png', ArtUrl: 'https://img/a-hero.jpg', Genres: ['Platformer'], Minutes: 0, Unlocks: 4, LastPlayed: '2026-06-03T20:00:00Z'},
                        {Platform: 'psn', TitleId: 'p2', Title: 'GT7', ImageUrl: null, ArtUrl: null, Genres: null, Minutes: 0, Unlocks: 0, LastPlayed: null, ReleaseDate: '2022-03-04'}
                    ],
                    Genres: [{Genre: 'Platformer', Games: 1, Share: 1}],
                    Releases: {GamesDated: 1, ReleasedThisYear: 0, MedianYear: 2022, Oldest: {Platform: 'psn', TitleId: 'p2', Title: 'GT7', ReleaseDate: '2022-03-04'}}
                }
            }
        });

        expect(review?.games).toEqual({
            gamesPlayed: 2,
            platforms: [{platform: 'psn', count: 2}],
            games: [
                {platform: 'psn', titleId: 'p1', title: 'Astro Bot', imageUrl: 'https://img/a.png', artUrl: 'https://img/a-hero.jpg', genres: ['Platformer'], minutes: 0, unlocks: 4, lastPlayed: new Date('2026-06-03T20:00:00Z'), releaseDate: null},
                {platform: 'psn', titleId: 'p2', title: 'GT7', imageUrl: null, artUrl: null, genres: [], minutes: 0, unlocks: 0, lastPlayed: null, releaseDate: '2022-03-04'}
            ],
            genres: [{genre: 'Platformer', games: 1, share: 1}],
            releases: {gamesDated: 1, releasedThisYear: 0, medianYear: 2022, oldest: {platform: 'psn', titleId: 'p2', title: 'GT7', releaseDate: '2022-03-04'}}
        });
    });

    it('should map the comparison with other players', () => {
        let review: IYearReview | undefined;
        service.getReview(2026).subscribe((result) => review = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/year-review/2026`).flush({
            HasError: false,
            Review: {
                Year: 2026, IsPartial: true, IsSaved: false, GeneratedAt: '2026-12-20T12:00:00Z', TimeZone: 'UTC', Playtime: null, Achievements: null, Games: null,
                Community: {
                    Games: [
                        {Platform: 'steam', TitleId: '1', Title: 'Hades II', ImageUrl: 'https://img/h.png', ArtUrl: null, Unlocked: 32, AchievementCount: 50, Completion: 64, AverageCompletion: 18.4, LifetimeMinutes: 1500, AverageMinutes: 6000, MedianMinutes: 2400},
                        {Platform: 'psn', TitleId: 'NPWR1', Title: 'Astro Bot', TimeToBeat: {MainMinutes: 700, Submissions: 5}}
                    ],
                    CompletionCompared: 2, CompletionAboveAverage: 1, PlaytimeCompared: 1, PlaytimeAboveAverage: 0,
                    UnlocksWithRarity: 13, RareUnlocks: 4, RareBelowPercent: 10, AverageUnlockRarity: 21.37
                }
            }
        });

        expect(review?.community).toEqual({
            games: [
                {platform: 'steam', titleId: '1', title: 'Hades II', imageUrl: 'https://img/h.png', artUrl: null, unlocked: 32, achievementCount: 50, completion: 64, averageCompletion: 18.4, lifetimeMinutes: 1500, averageMinutes: 6000, medianMinutes: 2400, timeToBeat: null},
                {platform: 'psn', titleId: 'NPWR1', title: 'Astro Bot', imageUrl: null, artUrl: null, unlocked: null, achievementCount: null, completion: null, averageCompletion: null, lifetimeMinutes: null, averageMinutes: null, medianMinutes: null, timeToBeat: {mainMinutes: 700, extrasMinutes: null, completionistMinutes: null, submissions: 5}}
            ],
            completionCompared: 2, completionAboveAverage: 1, playtimeCompared: 1, playtimeAboveAverage: 0,
            unlocksWithRarity: 13, rareUnlocks: 4, rareBelowPercent: 10, averageUnlockRarity: 21.37
        });
    });

    it('should default the comparison counts when they are missing', () => {
        let review: IYearReview | undefined;
        service.getReview(2026).subscribe((result) => review = result);

        httpTesting.expectOne(`${environment.apiBaseUrl}/api/year-review/2026`).flush({
            HasError: false,
            Review: {Year: 2026, IsPartial: true, IsSaved: false, GeneratedAt: '2026-12-20T12:00:00Z', TimeZone: 'UTC', Community: {}}
        });

        expect(review?.community).toEqual({
            games: [], completionCompared: 0, completionAboveAverage: 0, playtimeCompared: 0, playtimeAboveAverage: 0,
            unlocksWithRarity: 0, rareUnlocks: 0, rareBelowPercent: 10, averageUnlockRarity: null
        });
    });
});
