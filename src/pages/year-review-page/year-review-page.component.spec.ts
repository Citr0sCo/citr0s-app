import {TestBed} from '@angular/core/testing';
import {provideRouter, Router} from '@angular/router';
import {RouterTestingHarness} from '@angular/router/testing';
import {of, throwError} from 'rxjs';
import {YearReviewPageComponent} from './year-review-page.component';
import {YearReviewService} from '../../services/year-review/year-review.service';
import {IYearReview} from '../../services/year-review/types/year-review.type';
import {ColumnChartComponent} from '../../core/charts/column-chart.component';
import {BarListComponent} from '../../core/charts/bar-list.component';
import {ArtPaletteService, FALLBACK_ART_COLOUR} from '../../core/game-art/art-palette.service';

describe('YearReviewPageComponent', () => {
    let harness: RouterTestingHarness;
    let component: YearReviewPageComponent;
    let service: jasmine.SpyObj<YearReviewService>;
    let palette: jasmine.SpyObj<ArtPaletteService>;

    const game = {platform: 'steam' as const, titleId: '1', title: 'Hades II', imageUrl: 'https://img/hades.png', artUrl: 'https://img/hades-hero.jpg', minutes: 600, share: 0.75, genres: ['Action', 'RPG']};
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
            months: [
                {month: 11, minutes: 0, gamesPlayed: 0, topGame: null, platforms: [], days: []},
                {
                    month: 12, minutes: 800, gamesPlayed: 2, topGame: game,
                    platforms: [{platform: 'psn', minutes: 200, gamesPlayed: 1}, {platform: 'steam', minutes: 600, gamesPlayed: 1}],
                    days: [
                        {day: 20, minutes: 200, platforms: [{platform: 'psn', minutes: 200, gamesPlayed: 1}]},
                        {day: 21, minutes: 600, platforms: [{platform: 'steam', minutes: 600, gamesPlayed: 1}]}
                    ]
                }
            ],
            weekdays: [{day: 1, minutes: 100, platforms: [{platform: 'steam', minutes: 100, gamesPlayed: 1}]}, {day: 6, minutes: 700, platforms: [{platform: 'steam', minutes: 500, gamesPlayed: 1}, {platform: 'psn', minutes: 200, gamesPlayed: 1}]}],
            timesOfDay: [{label: 'Evening', fromHour: 18, toHour: 24, minutes: 800, platforms: [{platform: 'steam', minutes: 600, gamesPlayed: 1}, {platform: 'psn', minutes: 200, gamesPlayed: 1}]}],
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
        },
        games: {
            gamesPlayed: 3,
            platforms: [{platform: 'psn', count: 2}, {platform: 'steam', count: 1}],
            games: [
                {platform: 'steam', titleId: '1', title: 'Hades II', imageUrl: 'https://img/hades.png', artUrl: 'https://img/hades-hero.jpg', genres: ['Action', 'RPG'], minutes: 600, unlocks: 3, lastPlayed: null, releaseDate: null},
                {platform: 'psn', titleId: 'p1', title: 'Astro Bot', imageUrl: 'https://img/astro.png', artUrl: null, genres: [], minutes: 0, unlocks: 10, lastPlayed: null, releaseDate: null},
                {platform: 'psn', titleId: 'p2', title: 'Gran Turismo 7', imageUrl: null, artUrl: null, genres: ['Racing'], minutes: 0, unlocks: 0, lastPlayed: new Date(2026, 1, 9), releaseDate: null}
            ],
            genres: [{genre: 'Action', games: 1, share: 0.25}, {genre: 'RPG', games: 1, share: 0.25}, {genre: 'Racing', games: 1, share: 0.5}],
            releases: {gamesDated: 3, releasedThisYear: 1, medianYear: 2024, oldest: {platform: 'nintendo', titleId: 'z', title: 'Ocarina of Time', releaseDate: '1998-11-21'}}
        },
        community: {
            games: [
                {
                    platform: 'steam', titleId: '1', title: 'Hades II', imageUrl: 'https://img/hades.png', artUrl: null,
                    unlocked: 32, achievementCount: 50, completion: 64, averageCompletion: 18.4,
                    lifetimeMinutes: 1500, averageMinutes: 6000, medianMinutes: 2400, timeToBeat: null
                },
                {
                    platform: 'psn', titleId: 'NPWR1', title: 'Astro Bot', imageUrl: null, artUrl: null,
                    unlocked: 1, achievementCount: 40, completion: 2.5, averageCompletion: 30,
                    lifetimeMinutes: 43, averageMinutes: null, medianMinutes: null, timeToBeat: null
                }
            ],
            completionCompared: 2,
            completionAboveAverage: 1,
            playtimeCompared: 1,
            playtimeAboveAverage: 0,
            unlocksWithRarity: 13,
            rareUnlocks: 4,
            rareBelowPercent: 10,
            averageUnlockRarity: 21.37
        }
    };

    async function create(years: number[] = [2026, 2025], url: string = '/year-in-review', shown: IYearReview = review): Promise<void> {
        service = jasmine.createSpyObj<YearReviewService>('YearReviewService', ['getYears', 'getReview']);
        service.getYears.and.returnValue(of({years, currentYear: 2026}));
        service.getReview.and.callFake((year: number) => of({...shown, year}));
        palette = jasmine.createSpyObj<ArtPaletteService>('ArtPaletteService', ['getAccent']);
        palette.getAccent.and.callFake((url: string | null) => Promise.resolve(url ? `accent of ${url}` : FALLBACK_ART_COLOUR));

        await TestBed.configureTestingModule({
            declarations: [YearReviewPageComponent, ColumnChartComponent, BarListComponent],
            providers: [
                provideRouter([{path: 'year-in-review', component: YearReviewPageComponent}, {path: 'year-in-review/:year', component: YearReviewPageComponent}]),
                {provide: YearReviewService, useValue: service},
                {provide: ArtPaletteService, useValue: palette}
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
        expect(text()).not.toContain('tracked from');
        expect(text()).not.toContain('lean late');
    });

    it('should show the games of the year with their art, most played first', async () => {
        await create();
        const page = harness.routeNativeElement as HTMLElement;
        const tiles = Array.from(page.querySelectorAll('.game-wall__tile'));
        const tileText = (tile: Element, selector: string) => tile.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();

        expect(text()).toContain('3 games played: 2 on PlayStation, 1 on Steam');
        expect(tiles.map((tile) => tileText(tile, '.game-wall__title'))).toEqual(['Hades II', 'Astro Bot', 'Gran Turismo 7']);
        expect(tiles[0].classList).toContain('game-wall__tile--featured');
        expect(tiles.map((tile) => tileText(tile, '.game-wall__detail'))).toEqual(['10h · 3 unlocks', '10 unlocks', 'last played 9 Feb']);
        expect(tileText(tiles[0], '.game-wall__genres')).toBe('Action · RPG');
        expect(tiles.map((tile) => tile.querySelector('img')?.getAttribute('src') ?? null)).toEqual(['https://img/hades-hero.jpg', 'https://img/astro.png', null]);
        expect(Array.from(page.querySelectorAll('.year-review__hero-art-image')).map((image) => image.getAttribute('src'))).toEqual(['https://img/hades-hero.jpg']);
        expect(component.getGameGenres().map((genre) => [genre.label, genre.valueLabel])).toEqual([['Action', '1 game'], ['RPG', '1 game'], ['Racing', '1 game']]);
    });

    it('should say when the year\'s games came out, from IGDB', async () => {
        await create();

        const tiles = Array.from((harness.routeNativeElement as HTMLElement).querySelectorAll('[aria-label="When the year\'s games came out"] .stat-tile'))
            .map((tile) => Array.from(tile.children).map((part) => part.textContent!.replace(/\s+/g, ' ').trim()));
        expect(tiles).toEqual([
            ['New this year', '1', 'of 3 games came out in 2026'],
            ['Oldest game', '1998', 'Ocarina of Time'],
            ['Typical release year', '2024', 'half the games are older, half newer']
        ]);
    });

    it('should split months, weekdays and times of day by platform, in the same order everywhere', async () => {
        await create();
        const page = harness.routeNativeElement as HTMLElement;
        const parts = (datum: { parts?: { key: string, valueLabel: string }[] }) => datum.parts?.map((part) => `${part.key} ${part.valueLabel}`);

        expect(component.getMonthPlaytime().map(parts)).toEqual([[], ['steam 10h', 'psn 3.3h']]);
        expect(component.getWeekdayPlaytime().map(parts)).toEqual([['steam 1.7h'], ['steam 8.3h', 'psn 3.3h']]);
        expect(component.getTimeOfDayPlaytime().map(parts)).toEqual([['steam 10h', 'psn 3.3h']]);
        const legends = Array.from(page.querySelectorAll('[aria-label="Platform colours"]'));
        expect(legends.map((legend) => Array.from(legend.children).map((item) => item.textContent?.trim()))).toEqual(Array(4).fill(['Steam', 'PlayStation']));
    });

    it('should group each month with its daily chart, top game and top platform', async () => {
        await create();
        const page = harness.routeNativeElement as HTMLElement;
        const sections = page.querySelectorAll('.month-section');

        const [section] = component.getMonthSections();
        expect(section.month).toBe('December');
        expect(section.topGame).toEqual(game);
        expect(section.topPlatform).toEqual({platform: 'steam', share: 0.75});
        expect(section.platforms).toEqual(['steam', 'psn']);
        expect(section.days.map((day) => [day.label, day.valueLabel, (day.parts ?? []).map((part) => part.key)])).toEqual([
            ['20', '3.3h', ['psn']],
            ['21', '10h', ['steam']]
        ]);

        expect(sections.length).toBe(1);
        expect(sections[0].querySelector('.month-section__title')?.textContent?.trim()).toBe('December');
        expect(sections[0].querySelectorAll('.month-section__chart .column-chart__column').length).toBe(2);
        expect(sections[0].querySelector('.month-section__chart .column-chart__scroll--scrollable')).not.toBeNull();
        expect(Array.from(sections[0].querySelectorAll('.month-section__chart .platform-legend__item')).map((item) => item.textContent?.trim())).toEqual(['Steam', 'PlayStation']);

        const gameTile = sections[0].querySelector('.month-games__item') as HTMLElement;
        expect(gameTile.querySelector('.month-games__month')).toBeNull();
        expect(gameTile.querySelector('img')?.getAttribute('src')).toBe('https://img/hades-hero.jpg');
        expect(gameTile.querySelector('.month-games__detail')?.textContent?.trim()).toBe('Steam · 10h');
        expect(gameTile.querySelector('.month-games__icon')?.classList).toContain('fa-steam-symbol');

        const platformTile = sections[0].querySelector('.month-platforms__item') as HTMLElement;
        expect(platformTile.classList).toContain('month-platforms__item--steam');
        expect(platformTile.querySelector('.month-platforms__month')).toBeNull();
        expect(platformTile.querySelector('.month-platforms__name')?.textContent?.trim()).toBe('Steam');
        expect(platformTile.querySelector('.month-platforms__share')?.textContent?.trim()).toBe('75% of playtime');
        expect(platformTile.querySelector('.month-platforms__logo i')?.classList).toContain('fa-steam-symbol');
    });

    it('should pick the platform with the most time and ignore months without playtime', async () => {
        const months = [
            {month: 1, minutes: 0, gamesPlayed: 0, topGame: null, platforms: [], days: []},
            {month: 2, minutes: 1000, gamesPlayed: 3, topGame: null, platforms: [
                {platform: 'psn' as const, minutes: 200, gamesPlayed: 1},
                {platform: 'xbox' as const, minutes: 0, gamesPlayed: 0},
                {platform: 'steam' as const, minutes: 600, gamesPlayed: 1},
                {platform: 'nintendo' as const, minutes: 200, gamesPlayed: 1}
            ], days: []},
            {month: 3, minutes: 0, gamesPlayed: 0, topGame: null, platforms: [{platform: 'xbox' as const, minutes: 0, gamesPlayed: 0}], days: []}
        ];
        await create([2026], '/year-in-review', {...review, playtime: {...review.playtime!, months}});

        expect(component.getMonthSections().map((section) => [section.month, section.topPlatform])).toEqual([
            ['February', {platform: 'steam', share: 0.6}]
        ]);
    });

    it('should colour each game from its art', async () => {
        await create();
        await harness.fixture.whenStable();
        harness.detectChanges();
        const tiles = Array.from((harness.routeNativeElement as HTMLElement).querySelectorAll('.game-wall__tile')) as HTMLElement[];

        expect(tiles.map((tile) => tile.style.getPropertyValue('--game-accent'))).toEqual([
            'accent of https://img/hades-hero.jpg',
            'accent of https://img/astro.png',
            FALLBACK_ART_COLOUR
        ]);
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
        expect(component.getMonthSections().map((month) => [month.month, month.topGame])).toEqual([['December', game]]);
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

    it('should fall back from the wide art to the cover, then hide the image', async () => {
        await create();
        const image = (harness.routeNativeElement as HTMLElement).querySelector('.game-wall__art') as HTMLImageElement;

        image.dispatchEvent(new Event('error'));
        expect(image.getAttribute('src')).toBe('https://img/hades.png');
        expect(image.hidden).toBeFalse();

        image.dispatchEvent(new Event('error'));
        expect(image.hidden).toBeTrue();
    });

    it('should hide art without a cover to fall back to', async () => {
        await create();
        const image = document.createElement('img');

        component.onArtError({target: image} as unknown as Event, {...review.games!.games[2]});

        expect(image.hidden).toBeTrue();
    });

    it('should ignore colours read for a year no longer shown', async () => {
        await create();
        let finish: (accent: string) => void = () => undefined;
        palette.getAccent.and.returnValue(new Promise((resolve) => finish = resolve));

        // Another route, so a new page component.
        component = await harness.navigateByUrl('/year-in-review/2025', YearReviewPageComponent);
        expect(palette.getAccent).toHaveBeenCalled();
        component.review = {...review, year: 2024};
        finish('hsl(1, 50%, 68%)');
        await harness.fixture.whenStable();

        expect(component.accents).toEqual([]);
    });

    it('should lead with the games played when playtime was not tracked', async () => {
        await create([2026], '/year-in-review', {...review, playtime: null});

        expect(text()).not.toContain("wasn't tracked");
        expect(text()).toContain('3 games played');
    });

    describe('against other players', () => {
        function rows(): HTMLElement[] {
            return Array.from((harness.routeNativeElement as HTMLElement).querySelectorAll('.compare-list__item'));
        }

        it('should sum up how the year compares', async () => {
            await create();

            const tiles = Array.from((harness.routeNativeElement as HTMLElement).querySelectorAll('[aria-label="Compared with other players"] .stat-tile'))
                .map((tile) => Array.from(tile.children).map((part) => part.textContent!.trim()));
            expect(tiles).toEqual([
                ['Beat the average completion', '1 of 2', "games where you've unlocked more than the average player"],
                ['Played longer than average', '0 of 1', "Steam games, against the average owner's lifetime playtime"],
                ['Rare unlocks', '4', 'earned by under 10% of players'],
                ['Your typical unlock', '21.4%', "of players have each of this year's unlocks, on average"]
            ]);
        });

        it('should set each game against the average player', async () => {
            await create();
            const [hades, astro] = rows();
            const charts = (row: HTMLElement) => Array.from(row.querySelectorAll('[role="img"]')).map((chart) => chart.getAttribute('aria-label'));

            expect(charts(hades)).toEqual(['Completion: you 64%, the average player 18%', 'Lifetime playtime: you 25h, the average owner 100h']);
            expect(hades.textContent).toContain('32 of 50 unlocked');
            expect(hades.textContent).toContain('Half of owners play under 40h');
            expect(charts(astro)).toEqual(['Completion: you 2.5%, the average player 30%']);
            // Only Steam has an average playtime; the time played shows on every platform.
            expect(astro.querySelector('.comparison--alone')?.textContent).toContain('43m');
            expect(astro.querySelector('.comparison--alone')?.textContent).toContain('PlayStation shares no average to compare with');
            expect(astro.querySelector('.compare-list__cover--placeholder')).not.toBeNull();
        });

        it('should set games without an average against their time to beat', async () => {
            const [hades, astro] = review.community!.games;
            const zelda = {
                ...astro, platform: 'nintendo' as const, titleId: 'z', title: 'Ocarina of Time', completion: null, averageCompletion: null,
                lifetimeMinutes: 450, timeToBeat: {mainMinutes: 1800, extrasMinutes: null, completionistMinutes: 2120, submissions: 5}
            };
            await create([2026], '/year-in-review', {...review, community: {...review.community!, games: [hades, zelda]}});
            const chart = rows()[1].querySelector('.comparison') as HTMLElement;

            expect(rows()[1].querySelectorAll('.comparison').length).toBe(1);
            expect(chart.getAttribute('aria-label')).toBe('Time to beat, main story: you have played 7.5h since tracking began, players take 30h');
            expect(chart.querySelector('.comparison__detail')?.textContent).toBe('Main story 30h · completionist 35h · 5 IGDB players · yours since tracking began');
            expect(Array.from(chart.querySelectorAll<HTMLElement>('.comparison__bar')).map((bar) => bar.style.width)).toEqual(['25%', '100%']);
            expect((harness.routeNativeElement as HTMLElement).querySelector('.compare-legend')?.textContent).toContain('or time to beat');
        });

        it('should scale both playtime bars to the longer of the two', async () => {
            await create();
            const bars = Array.from(rows()[0].querySelectorAll<HTMLElement>('.comparison:last-child .comparison__bar')).map((bar) => bar.style.width);

            expect(bars).toEqual(['25%', '100%']);
        });

        it('should leave out comparisons that are not known', async () => {
            await create([2026], '/year-in-review', {...review, community: {...review.community!, completionCompared: 0, playtimeCompared: 0, unlocksWithRarity: 0, averageUnlockRarity: null, games: []}});

            expect((harness.routeNativeElement as HTMLElement).querySelectorAll('[aria-label="Compared with other players"] .stat-tile').length).toBe(0);
            expect((harness.routeNativeElement as HTMLElement).querySelector('#community-heading')).toBeNull();
        });

        it('should show nothing without a comparison', async () => {
            await create([2026], '/year-in-review', {...review, community: null});

            expect((harness.routeNativeElement as HTMLElement).querySelector('[aria-label="Compared with other players"]')).toBeNull();
        });

        it('should format shares and scale empty playtime safely', async () => {
            await create();

            expect(component.formatPercent(0)).toBe('0%');
            expect(component.formatPercent(100)).toBe('100%');
            expect(component.getPlaytimeWidth({...review.community!.games[0], lifetimeMinutes: 0, averageMinutes: 0}, 0)).toBe(0);
        });
    });

    it('should lead with the unlocks when only achievements are known', async () => {
        await create([2026], '/year-in-review', {...review, playtime: null, games: null});

        expect(text()).toContain('achievements and trophies unlocked');
    });
});
