import {TestBed} from '@angular/core/testing';
import {provideRouter, RouterModule} from '@angular/router';
import {RouterTestingHarness} from '@angular/router/testing';
import {of, throwError} from 'rxjs';
import {RecentGamesPageComponent} from './recent-games-page.component';
import {ActivityService} from '../../services/activity/activity.service';
import {IRecentGame, IRecentGames} from '../../services/activity/types/activity-feed.type';

describe('RecentGamesPageComponent', () => {
    let harness: RouterTestingHarness;
    let component: RecentGamesPageComponent;
    let service: jasmine.SpyObj<ActivityService>;

    const hades: IRecentGame = {
        platform: 'steam',
        titleId: '20',
        title: 'Hades II',
        imageUrls: ['https://img/hades.png', 'https://img/hades-header.jpg'],
        storeUrl: 'https://store.steampowered.com/app/20',
        lastPlayed: new Date(2026, 11, 19, 12),
        recentMinutes: 90,
        recentIsPartial: false,
        lifetimeIsTracked: false,
        lifetimeMinutes: 3000,
        artUrl: 'https://img/hades-art.jpg',
        genres: ['Action', 'RPG', 'Roguelike', 'Indie'],
        achievements: {
            unlocked: 20,
            total: 50,
            completion: 40,
            averageCompletion: 15.5,
            syncedAt: new Date(2026, 11, 20, 9),
            latestUnlocks: [
                {name: 'Fourth', iconUrl: 'https://img/fourth.png', unlockedAt: new Date(2026, 11, 19, 12), rarityPercent: 40, trophyType: null, gamerscore: null},
                {name: 'Third', iconUrl: null, unlockedAt: new Date(2026, 11, 18, 12), rarityPercent: 4.2, trophyType: null, gamerscore: null}
            ],
            rarestUnlock: {name: 'Second', iconUrl: null, unlockedAt: new Date(2026, 11, 1, 12), rarityPercent: 0.83, trophyType: null, gamerscore: null}
        },
        community: {averageMinutes: 1500, medianMinutes: 900},
        timeToBeat: null,
        releaseDate: null,
        rating: null,
        ratingCount: null
    };
    const brotato: IRecentGame = {
        platform: 'steam',
        titleId: '30',
        title: 'Brotato',
        imageUrls: [],
        storeUrl: null,
        lastPlayed: new Date(2026, 11, 2, 12),
        recentMinutes: null,
        recentIsPartial: false,
        lifetimeIsTracked: false,
        lifetimeMinutes: 120,
        artUrl: null,
        genres: [],
        achievements: {
            unlocked: 1,
            total: 50,
            completion: 2,
            averageCompletion: 12,
            syncedAt: new Date(2026, 11, 20, 9),
            latestUnlocks: [],
            rarestUnlock: null
        },
        community: {averageMinutes: 600, medianMinutes: null},
        timeToBeat: null,
        releaseDate: null,
        rating: null,
        ratingCount: null
    };
    const steam: IRecentGames = {
        platform: 'steam',
        status: {platform: 'steam', lastUpdatedAt: new Date(2026, 11, 20, 10, 5), isStale: false, profile: null, library: null},
        games: [hades, brotato]
    };

    async function create(url: string = '/activity/steam', shown: IRecentGames | Error = steam): Promise<void> {
        service = jasmine.createSpyObj<ActivityService>('ActivityService', ['getRecentGames']);
        service.getRecentGames.and.callFake(() => shown instanceof Error ? throwError(() => shown) : of(shown));

        await TestBed.configureTestingModule({
            imports: [RouterModule],
            declarations: [RecentGamesPageComponent],
            providers: [
                provideRouter([{path: 'activity/:platform', component: RecentGamesPageComponent}]),
                {provide: ActivityService, useValue: service}
            ]
        }).compileComponents();

        harness = await RouterTestingHarness.create();
        component = await harness.navigateByUrl(url, RecentGamesPageComponent);
        harness.detectChanges();
    }

    function page(): HTMLElement {
        return harness.routeNativeElement as HTMLElement;
    }

    function text(element: Element = page()): string {
        return element.textContent?.replace(/\s+/g, ' ').trim() ?? '';
    }

    it('should load the platform in the address and list its games newest first', async () => {
        await create();

        expect(service.getRecentGames).toHaveBeenCalledWith('steam');
        expect(page().querySelector('main')?.classList).toContain('recent-games--steam');
        expect(text()).toContain('Your last 2 Steam games, with your achievements against the average player\'s.');
        expect(text()).toContain('Updated Dec 20, 10:05.');
        expect(text(page().querySelector('.hero-figure__value')!)).toBe('1.5h');
        expect(text(page().querySelector('.hero-figure__caption')!)).toBe('played in the last two weeks');
        expect(Array.from(page().querySelectorAll('.game-card__title')).map((title) => text(title))).toEqual(['Hades II', 'Brotato']);
        expect(page().querySelector('.game-card__store-link')?.getAttribute('href')).toBe('https://store.steampowered.com/app/20');
        expect(Array.from(page().querySelectorAll('.recent-games__hero-art-image')).map((image) => image.getAttribute('src'))).toEqual(['https://img/hades-art.jpg']);
    });

    it('should show each game\'s facts, genres and comparisons with the average player', async () => {
        await create();
        const card = page().querySelectorAll('.game-card')[0];
        const facts = Array.from(card.querySelectorAll('.game-card__fact')).map((fact) => [text(fact.querySelector('dt')!), text(fact.querySelector('dd')!)]);
        const comparisons = Array.from(card.querySelectorAll('.comparison'));

        expect(text(card.querySelector('.game-card__genres')!)).toBe('Action · RPG · Roguelike');
        expect(facts).toEqual([['Last played', 'Dec 19, 2026'], ['Two weeks', '1.5h'], ['Lifetime', '50h']]);
        expect(comparisons.map((comparison) => comparison.getAttribute('aria-label'))).toEqual([
            'Completion: you 40%, the average player 16%',
            'Lifetime playtime: you 50h, the average owner 25h'
        ]);
        expect(text(comparisons[0])).toContain('25% above average');
        expect(text(comparisons[0])).toContain('20 of 50 achievements unlocked');
        expect(text(comparisons[1])).toContain('2× the average');
        expect(text(comparisons[1])).toContain('Half of owners play under 15h');
        const playtimeBars = Array.from(comparisons[1].querySelectorAll('.comparison__bar')).map((bar) => (bar as HTMLElement).style.width);
        expect(playtimeBars).toEqual(['100%', '50%']);
    });

    it('should list the latest unlocks and the rarest one when it is not among them', async () => {
        await create();
        const unlocks = page().querySelectorAll('.game-card')[0].querySelector('.unlock-list')!;
        const items = Array.from(unlocks.querySelectorAll('.unlock-list__item'));

        expect(text(unlocks.querySelector('.unlock-list__title')!)).toBe('Latest achievements');
        expect(items.map((item) => text(item.querySelector('.unlock-list__name')!))).toEqual(['Fourth', 'Third']);
        expect(text(items[1].querySelector('.unlock-list__detail')!)).toBe('Dec 18, 2026 · 4.2% of players');
        expect(items.map((item) => item.classList.contains('unlock-list__item--rare'))).toEqual([false, true]);
        expect(items[0].querySelector('img')?.getAttribute('src')).toBe('https://img/fourth.png');
        expect(items[1].querySelector('.unlock-list__icon--placeholder')).not.toBeNull();
        expect(text(unlocks.querySelector('.unlock-list__rarest')!)).toBe('Rarest: Second, 0.83% of players');
        expect(page().querySelectorAll('.game-card')[1].querySelector('.unlock-list')).toBeNull();
    });

    it('should sum up how the games compare with other players', async () => {
        await create();
        const tiles = Array.from(page().querySelectorAll('.stat-tile')).map((tile) => text(tile.querySelector('.stat-tile__value')!));

        expect(tiles).toEqual(['1 of 2', '1 of 2']);
        expect(text(page().querySelectorAll('.game-card')[1])).toContain('10% below average');
        expect(text(page().querySelectorAll('.game-card')[1])).not.toContain('Two weeks');
        expect(text(page().querySelectorAll('.game-card')[1])).toContain('20% of the average');
        expect(text()).toContain('Average playtime is SteamSpy\'s estimate for all owners.');
    });

    it('should speak of trophies on PlayStation and leave out what it does not report', async () => {
        const gt7: IRecentGame = {
            ...brotato,
            platform: 'psn',
            title: 'Gran Turismo 7',
            lifetimeMinutes: null,
            community: null,
            timeToBeat: null,
            releaseDate: null,
            rating: null,
            ratingCount: null,
            achievements: {
                ...brotato.achievements!,
                averageCompletion: null,
                latestUnlocks: [{name: 'Clean Race', iconUrl: null, unlockedAt: new Date(2026, 11, 2, 12), rarityPercent: 60, trophyType: 'bronze', gamerscore: null}]
            }
        };
        const astro: IRecentGame = {...gt7, titleId: 'p2', title: 'Astro Bot', achievements: null};
        await create('/activity/psn', {platform: 'psn', status: {platform: 'psn', lastUpdatedAt: null, isStale: true, profile: null, library: null}, games: [gt7, astro]});

        expect(service.getRecentGames).toHaveBeenCalledWith('psn');
        expect(text()).toContain('PlayStation couldn\'t be reached on the last check');
        expect(page().querySelector('.hero-figure')).toBeNull();
        expect(page().querySelector('.stat-grid')).toBeNull();
        expect(text(page().querySelector('.unlock-list__detail')!)).toBe('Dec 2, 2026 · Bronze · 60% of players');
        expect(text(page().querySelectorAll('.game-card')[0].querySelector('.comparison')!)).toContain('1 of 50 trophies unlocked');
        expect(page().querySelectorAll('.game-card')[0].querySelectorAll('.comparison__bar').length).toBe(1);
        expect(text(page().querySelectorAll('.game-card')[1])).toContain('No trophies read for this game yet.');
        expect(text()).not.toContain('SteamSpy');
        expect(page().querySelector('.platform-tabs__tab--active')?.getAttribute('href')).toBe('/activity/psn');
    });

    it('should show Nintendo games without achievements, and say where their playtime comes from', async () => {
        const zelda: IRecentGame = {
            platform: 'nintendo',
            titleId: '0400486024DEC000',
            title: 'The Legend of Zelda: Ocarina of Time',
            imageUrls: ['https://atum-img-lp1.cdn.nintendo.net/i/c/zelda_512'],
            storeUrl: 'https://ec.nintendo.com/apps/0400486024dec000/GB',
            lastPlayed: new Date(2026, 11, 21, 7, 41),
            recentMinutes: 5,
            recentIsPartial: false,
            lifetimeIsTracked: true,
            lifetimeMinutes: 65,
            artUrl: null,
            genres: [],
            achievements: null,
            community: null,
            timeToBeat: null,
            releaseDate: null,
            rating: null,
            ratingCount: null
        };
        await create('/activity/nintendo', {platform: 'nintendo', status: {platform: 'nintendo', lastUpdatedAt: new Date(2026, 11, 21, 7, 45), isStale: false, profile: null, library: null}, games: [zelda]});

        expect(service.getRecentGames).toHaveBeenCalledWith('nintendo');
        expect(text(page().querySelector('.recent-games__note')!)).toContain('Your last Nintendo game. Nintendo has no achievements, and playtime counts from when the console was linked to Parental Controls.');
        expect(text(page().querySelector('.recent-games__footnote')!)).toBe('Artwork, genres, time to beat, release years and ratings come from IGDB, matched by name, where it lists the game for the Switch.');
        expect(page().querySelector('.recent-games__footnote a')?.getAttribute('href')).toBe('https://www.igdb.com/');
        expect(page().querySelector('.compare-legend')).toBeNull();
        const facts = Array.from(page().querySelectorAll('.game-card__fact')).map((fact) => text(fact as HTMLElement));
        expect(facts).toContain('Tracked1.1h');
        expect(facts.join()).not.toContain('Lifetime');
        expect(text(page().querySelector('.game-card')!)).not.toContain('read for this game yet');
        expect(page().querySelector('.game-card .comparison')).toBeNull();
        expect(text(page().querySelector('.game-card')!)).not.toContain('Lifetime');
        expect(page().querySelector('.platform-tabs__tab--active')?.getAttribute('href')).toBe('/activity/nintendo');
        expect(text(page().querySelector('.platform-tabs__tab--active')!)).toBe('Nintendo');
    });

    it('should compare a Nintendo game\'s tracked time with IGDB\'s time to beat', async () => {
        const zelda = {
            platform: 'nintendo', titleId: '0400486024DEC000', title: 'The Legend of Zelda: Ocarina of Time', imageUrls: [], storeUrl: null,
            lastPlayed: new Date(2026, 11, 21, 7, 41), recentMinutes: 5, recentIsPartial: false, lifetimeIsTracked: true, lifetimeMinutes: 450,
            artUrl: 'https://images.igdb.com/igdb/image/upload/t_1080p/ar6knj.jpg', genres: ['Puzzle', 'Adventure'], achievements: null, community: null,
            timeToBeat: {mainMinutes: 1800, extrasMinutes: 1660, completionistMinutes: 2120, submissions: 5},
            releaseDate: null,
            rating: null,
            ratingCount: null
        } as IRecentGame;
        const unknown = {...zelda, titleId: 'other', title: 'Other', timeToBeat: null} as IRecentGame;
        await create('/activity/nintendo', {platform: 'nintendo', status: {platform: 'nintendo', lastUpdatedAt: new Date(2026, 11, 21, 7, 45), isStale: false, profile: null, library: null}, games: [zelda, unknown]});

        expect(text(page().querySelector('.compare-legend')!)).toBe('You (tracked)Time to beat');
        const comparison = page().querySelectorAll('.game-card')[0].querySelector('.comparison--time-to-beat') as HTMLElement;
        expect(text(comparison.querySelector('.comparison__heading')!)).toBe('Time to beat · Main story25% of the way');
        expect(Array.from(comparison.querySelectorAll('.comparison__value')).map((value) => text(value))).toEqual(['7.5h', '30h']);
        expect((comparison.querySelector('.comparison__bar--you') as HTMLElement).style.width).toBe('25%');
        expect(text(comparison.querySelector('.comparison__detail')!)).toBe('Main story 30h · with extras 28h · completionist 35h · 5 IGDB players');
        expect(comparison.getAttribute('aria-label')).toBe('Time to beat, main story: you have played 7.5h since tracking began, players take 30h');
        expect(page().querySelectorAll('.game-card')[1].querySelector('.comparison')).toBeNull();
    });

    it('should add IGDB\'s release year, rating and time to beat to any platform\'s games', async () => {
        const rated: IRecentGame = {
            ...hades, releaseDate: '2025-09-25', rating: 91, ratingCount: 312,
            timeToBeat: {mainMinutes: 1500, extrasMinutes: null, completionistMinutes: 4200, submissions: 1}
        };
        await create('/activity/steam', {...steam, games: [rated]});

        const card = page().querySelector('.game-card') as HTMLElement;
        expect(text(card.querySelector('.game-card__genres')!)).toBe('Action · RPG · Roguelike · 2025 · Rated 91');
        expect(card.querySelector('.game-card__genres')?.getAttribute('title')).toBe('IGDB rating from 312 ratings');
        const timeToBeat = card.querySelector('.comparison--time-to-beat') as HTMLElement;
        expect(text(timeToBeat.querySelector('.comparison__detail')!)).toBe('Main story 25h · completionist 70h · 1 IGDB player');
        expect(timeToBeat.getAttribute('aria-label')).toBe('Time to beat, main story: you have played 50h, players take 25h');
        expect(text(timeToBeat.querySelector('.comparison__verdict')!)).toBe('Past its time to beat');
        expect(text(page().querySelector('.recent-games__footnote')!)).toContain('Time to beat, release years and ratings come from IGDB.');
    });

    it('should fall back through the cover candidates and then to the gamepad icon', async () => {
        await create();
        const card = (): Element => page().querySelectorAll('.game-card')[0];
        const image = card().querySelector('.game-card__cover-image') as HTMLImageElement;

        image.dispatchEvent(new Event('error'));
        harness.detectChanges();
        expect(image.getAttribute('src')).toBe('https://img/hades-header.jpg');

        image.dispatchEvent(new Event('error'));
        harness.detectChanges();
        expect(card().querySelector('.game-card__cover-image')).toBeNull();
        expect(card().querySelector('.game-card__cover-placeholder .fa-gamepad')).not.toBeNull();
        expect(page().querySelectorAll('.game-card')[1].querySelector('.game-card__cover-placeholder')).not.toBeNull();
    });

    it('should put each game\'s artwork behind its card, or its cover when it has none', async () => {
        const noImages: IRecentGame = {...brotato, titleId: '40', title: 'No Images'};
        const coverOnly: IRecentGame = {...brotato, titleId: '50', title: 'Cover Only', imageUrls: ['https://img/cover-only.png']};
        await create('/activity/steam', {...steam, games: [hades, coverOnly, noImages]});
        const cards = Array.from(page().querySelectorAll('.game-card'));
        const backdrop = (card: Element) => card.querySelector('.game-card__backdrop');

        expect(backdrop(cards[0])?.querySelector('img')?.getAttribute('src')).toBe('https://img/hades-art.jpg');
        expect(backdrop(cards[0])?.getAttribute('aria-hidden')).toBe('true');
        expect(backdrop(cards[1])?.querySelector('img')?.getAttribute('src')).toBe('https://img/cover-only.png');
        expect(backdrop(cards[2])).toBeNull();

        backdrop(cards[0])!.querySelector('img')!.dispatchEvent(new Event('error'));
        harness.detectChanges();
        expect(backdrop(page().querySelectorAll('.game-card')[0])).toBeNull();
    });

    it('should explain an unknown platform without asking the API', async () => {
        await create('/activity/gamecube');

        expect(service.getRecentGames).not.toHaveBeenCalled();
        expect(text()).toContain('There is no such platform.');
    });

    it('should explain when the games cannot be loaded', async () => {
        await create('/activity/xbox', new Error('offline'));

        expect(text()).toContain('Recent Xbox games couldn\'t be loaded.');
    });

    it('should say when a platform has no recent games', async () => {
        await create('/activity/psn', {platform: 'psn', status: null, games: []});

        expect(text()).toContain('No recent PlayStation games yet.');
        expect(text()).not.toContain('Your last');
    });

    it('should describe playtime close to the average as about average', async () => {
        await create();

        expect(component.getPlaytimeVerdict({...hades, lifetimeMinutes: 1550})).toBe('About average');
        expect(component.getCompletionVerdict({...hades, achievements: {...hades.achievements!, completion: 16}})).toBe('About average');
        expect(component.getPlaytimeVerdict({...hades, lifetimeMinutes: 30000})).toBe('20× the average');
        expect(component.formatMinutes(45)).toBe('45m');
    });
});
