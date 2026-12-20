import {TestBed} from '@angular/core/testing';
import {provideRouter, Router} from '@angular/router';
import {RouterTestingHarness} from '@angular/router/testing';
import {of, throwError} from 'rxjs';
import {YearReviewPageComponent} from './year-review-page.component';
import {YearReviewService} from '../../services/year-review/year-review.service';
import {IYearReview} from '../../services/year-review/types/year-review.type';
import {ColumnChartComponent} from '../../core/charts/column-chart.component';
import {BarListComponent} from '../../core/charts/bar-list.component';

describe('YearReviewPageComponent', () => {
    let harness: RouterTestingHarness;
    let component: YearReviewPageComponent;
    let service: jasmine.SpyObj<YearReviewService>;

    const game = {platform: 'steam' as const, titleId: '1', title: 'Hades II', imageUrl: null, minutes: 600, share: 0.75, genres: ['Action', 'RPG']};
    const review: IYearReview = {
        year: 2026,
        isPartial: true,
        isSaved: false,
        generatedAt: new Date('2026-12-20T12:00:00Z'),
        timeZone: 'Europe/London',
        playtime: {
            trackedFrom: '2026-12-20',
            totalMinutes: 800,
            gamesPlayed: 2,
            daysPlayed: 3,
            longestStreak: {days: 2, from: '2026-12-20', to: '2026-12-21'},
            busiestDay: {date: '2026-12-21', minutes: 400},
            platforms: [{platform: 'steam', minutes: 600, gamesPlayed: 1}, {platform: 'psn', minutes: 200, gamesPlayed: 1}],
            topGames: [game],
            months: [{month: 11, minutes: 0, gamesPlayed: 0, topGame: null}, {month: 12, minutes: 800, gamesPlayed: 2, topGame: game}],
            weekdays: [{day: 1, minutes: 100}, {day: 6, minutes: 700}],
            timesOfDay: [{label: 'Evening', fromHour: 18, toHour: 24, minutes: 800}],
            genres: [{genre: 'Action', minutes: 300, share: 0.5}]
        },
        achievements: {
            total: 12,
            daysWithUnlocks: 4,
            busiestDay: {date: '2026-12-21', count: 6},
            platforms: [{platform: 'psn', count: 10}, {platform: 'xbox', count: 2}],
            months: [{month: 12, count: 12}],
            weekdays: [{day: 6, count: 12}],
            topGames: [{platform: 'psn', title: 'Astro Bot', count: 10}],
            rarest: [{platform: 'psn', title: 'Astro Bot', name: 'Speedrunner', iconUrl: null, rarityPercent: 0.27, trophyType: 'gold', unlockedAt: new Date('2026-12-21T20:00:00Z')}],
            trophies: {platinum: 1, gold: 2, silver: 3, bronze: 4},
            gamerscore: 50
        }
    };

    async function create(years: number[] = [2026, 2025], url: string = '/year-in-review', shown: IYearReview = review): Promise<void> {
        service = jasmine.createSpyObj<YearReviewService>('YearReviewService', ['getYears', 'getReview']);
        service.getYears.and.returnValue(of({years, currentYear: 2026}));
        service.getReview.and.callFake((year: number) => of({...shown, year}));

        await TestBed.configureTestingModule({
            declarations: [YearReviewPageComponent, ColumnChartComponent, BarListComponent],
            providers: [
                provideRouter([{path: 'year-in-review', component: YearReviewPageComponent}, {path: 'year-in-review/:year', component: YearReviewPageComponent}]),
                {provide: YearReviewService, useValue: service}
            ]
        }).compileComponents();

        harness = await RouterTestingHarness.create();
        component = await harness.navigateByUrl(url, YearReviewPageComponent);
        harness.detectChanges();
    }

    function text(): string {
        return (harness.routeNativeElement as HTMLElement).textContent?.replace(/\s+/g, ' ') ?? '';
    }

    it('should show the current year by default', async () => {
        await create();

        expect(service.getReview).toHaveBeenCalledWith(2026);
        expect(component.selectedYear).toBe(2026);
        expect(text()).toContain('2026 in games');
        expect(text()).toContain('13h');
        expect(text()).toContain('So far this year');
        expect(text()).toContain('Playtime is tracked from 20 December 2026');
    });

    it('should open the year in the address', async () => {
        await create([2026, 2025], '/year-in-review/2025');

        expect(service.getReview).toHaveBeenCalledWith(2025);
        expect(component.selectedYear).toBe(2025);
    });

    it('should fall back to the newest year when the address has no data', async () => {
        await create([2025], '/year-in-review/2019');

        expect(service.getReview).toHaveBeenCalledWith(2025);
    });

    it('should navigate when another year is picked', async () => {
        await create();
        const router = TestBed.inject(Router);
        spyOn(router, 'navigate').and.resolveTo(true);

        component.selectYear('2025');

        expect(router.navigate).toHaveBeenCalledWith(['/year-in-review', 2025]);
    });

    it('should show a message when there is no data at all', async () => {
        await create([]);

        expect(service.getReview).not.toHaveBeenCalled();
        expect(text()).toContain('no gaming data yet');
    });

    it('should show an error when the review fails to load', async () => {
        await create();
        service.getReview.and.returnValue(throwError(() => new Error('boom')));
        await harness.navigateByUrl('/year-in-review/2025');
        harness.detectChanges();

        expect(text()).toContain("couldn't be loaded");
    });

    it('should summarise the highlights', async () => {
        await create();

        expect(component.getBusiestWeekday()).toBe('Saturday');
        expect(component.getPlatformShares().map((share) => [share.platform, share.share])).toEqual([['steam', 0.75], ['psn', 0.25]]);
        expect(component.getMonthTopGames()).toEqual([{month: 'December', game}]);
        expect(component.getPlatformUnlocks()).toBe('PlayStation 10 · Xbox 2');
        expect(text()).toContain('1 platinum · 2 gold · 3 silver · 4 bronze');
        expect(text()).toContain('Speedrunner');
        expect(text()).toContain('0.27%');
    });

    it('should format minutes, shares and rarity', async () => {
        await create();

        expect(component.formatMinutes(45)).toBe('45m');
        expect(component.formatMinutes(450)).toBe('7.5h');
        expect(component.formatMinutes(74040)).toBe('1,234h');
        expect(component.formatShare(0.456)).toBe('46%');
        expect(component.formatShare(0.042)).toBe('4.2%');
        expect(component.formatRarity(0.271)).toBe('0.27%');
        expect(component.formatRarity(12.34)).toBe('12.3%');
    });

    it('should read API dates as local days', async () => {
        await create();

        const date = component.toDate('2026-03-29');
        expect([date.getFullYear(), date.getMonth(), date.getDate()]).toEqual([2026, 2, 29]);
    });

    it('should tell the year through unlocks when playtime was not tracked', async () => {
        await create([2026], '/year-in-review', {...review, playtime: null});

        expect(text()).toContain("Playtime wasn't tracked yet");
        expect(text()).toContain('achievements and trophies unlocked');
    });
});
