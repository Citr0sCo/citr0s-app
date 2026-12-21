import {ComponentFixture, TestBed} from '@angular/core/testing';
import {of, throwError} from 'rxjs';
import {YearSoFarCardComponent} from './year-so-far-card.component';
import {YearReviewService} from '../../../services/year-review/year-review.service';
import {IYearReview} from '../../../services/year-review/types/year-review.type';
import {ArtPaletteService, FALLBACK_ART_COLOUR} from '../../../core/game-art/art-palette.service';

describe('YearSoFarCardComponent', () => {
    let fixture: ComponentFixture<YearSoFarCardComponent>;
    let service: jasmine.SpyObj<YearReviewService>;
    let palette: jasmine.SpyObj<ArtPaletteService>;

    const review: IYearReview = {
        year: 2026,
        isPartial: true,
        isSaved: false,
        generatedAt: new Date('2026-12-20T12:00:00Z'),
        timeZone: 'Europe/London',
        playtime: null,
        achievements: null,
        games: {
            gamesPlayed: 5,
            platforms: [{platform: 'psn', count: 3}, {platform: 'steam', count: 2}],
            games: [
                {platform: 'psn', titleId: 'a', title: 'ARC Raiders', imageUrl: 'https://img/a.png', artUrl: 'https://img/a-hero.jpg', genres: ['Action'], minutes: 4681, unlocks: 23, lastPlayed: null, releaseDate: null},
                {platform: 'steam', titleId: 'b', title: 'Hades II', imageUrl: 'https://img/b.png', artUrl: null, genres: [], minutes: 0, unlocks: 12, lastPlayed: null, releaseDate: null},
                {platform: 'psn', titleId: 'c', title: 'Astro Bot', imageUrl: null, artUrl: null, genres: [], minutes: 0, unlocks: 0, lastPlayed: new Date(2026, 5, 3), releaseDate: null},
                {platform: 'steam', titleId: 'd', title: 'Brotato', imageUrl: null, artUrl: null, genres: [], minutes: 0, unlocks: 1, lastPlayed: null, releaseDate: null},
                {platform: 'steam', titleId: 'e', title: 'Fifth', imageUrl: null, artUrl: null, genres: [], minutes: 0, unlocks: 0, lastPlayed: null, releaseDate: null}
            ],
            genres: [
                {genre: 'Action', games: 3, share: 0.5}, {genre: 'RPG', games: 1, share: 0.2}, {genre: 'Indie', games: 1, share: 0.1},
                {genre: 'Puzzle', games: 1, share: 0.1}, {genre: 'Racing', games: 1, share: 0.1}
            ],
            releases: null
        },
        community: null
    };

    async function create(shown: IYearReview | null, accent: string = 'hsl(20, 80%, 68%)'): Promise<HTMLElement> {
        service = jasmine.createSpyObj<YearReviewService>('YearReviewService', ['getYears', 'getReview']);
        service.getYears.and.returnValue(of({years: [2026, 2025], currentYear: 2026}));
        service.getReview.and.returnValue(shown ? of(shown) : throwError(() => new Error('No data')));
        palette = jasmine.createSpyObj<ArtPaletteService>('ArtPaletteService', ['getAccent']);
        palette.getAccent.and.returnValue(Promise.resolve(accent));

        await TestBed.configureTestingModule({
            declarations: [YearSoFarCardComponent],
            providers: [
                {provide: YearReviewService, useValue: service},
                {provide: ArtPaletteService, useValue: palette}
            ]
        }).compileComponents();

        fixture = TestBed.createComponent(YearSoFarCardComponent);
        fixture.detectChanges();
        await fixture.whenStable();
        fixture.detectChanges();
        return fixture.nativeElement as HTMLElement;
    }

    const texts = (element: HTMLElement, selector: string) =>
        Array.from(element.querySelectorAll(selector)).map((item) => item.textContent?.replace(/\s+/g, ' ').trim());

    const stats = (element: HTMLElement) => Array.from(element.querySelectorAll('.year-stats__tile'))
        .map((tile) => `${tile.querySelector('dt')?.textContent?.trim()}: ${tile.querySelector('dd')?.textContent?.trim()}`);

    it('should summarise the current year with its top games and genres', async () => {
        const card = await create(review);

        expect(service.getReview).toHaveBeenCalledWith(2026);
        expect(card.querySelector('.year-card__title')?.textContent?.trim()).toBe('2026 so far');
        expect(stats(card)).toEqual(['Games: 5']);
        expect(texts(card, '.year-games__title')).toEqual(['ARC Raiders', 'Hades II', 'Astro Bot', 'Brotato']);
        expect(texts(card, '.year-games__detail')).toEqual([
            'PlayStation · 78h',
            'Steam · 12 unlocks',
            'PlayStation · Played 3 Jun',
            'Steam · 1 unlock'
        ]);
        expect(texts(card, '.year-genres__item')).toEqual(['Action', 'RPG', 'Indie', 'Puzzle']);
        expect(card.querySelector('.year-card__link')?.getAttribute('routerLink')).toBe('/year-in-review');
    });

    it('should show playtime and unlocks when the year has them', async () => {
        const card = await create({
            ...review,
            playtime: {totalMinutes: 21000} as IYearReview['playtime'],
            achievements: {total: 1234} as IYearReview['achievements']
        });

        expect(stats(card)).toEqual(['Played: 350h', 'Games: 5', 'Unlocks: 1,234']);
    });

    it('should show the played time as the year in review does, not rounded to whole hours', async () => {
        // 4h 1m of Steam and 10m of Nintendo: the page says 4.2h, so the card must too.
        const card = await create({...review, playtime: {totalMinutes: 251} as IYearReview['playtime']});

        expect(stats(card)[0]).toBe('Played: 4.2h');
        expect(fixture.componentInstance.getGameDetail({...review.games!.games[0], minutes: 10})).toBe('10m');
    });

    it('should put the wide art of the top three games in the banner, falling back to covers', async () => {
        const card = await create(review);
        const banner = Array.from(card.querySelectorAll('.year-card__banner-art')).map((image) => image.getAttribute('src'));

        expect(banner).toEqual(['https://img/a-hero.jpg', 'https://img/b.png']);
    });

    it('should colour the card from the art of its games', async () => {
        const card = await create(review);

        expect(palette.getAccent).toHaveBeenCalledWith('https://img/a-hero.jpg');
        expect(palette.getAccent).toHaveBeenCalledWith('https://img/b.png');
        expect(palette.getAccent).toHaveBeenCalledWith(null);
        const item = card.querySelector('.year-games__item') as HTMLElement;
        expect(item.style.getPropertyValue('--game-accent')).toBe('hsl(20, 80%, 68%)');
        expect((card.querySelector('.year-card') as HTMLElement).style.getPropertyValue('--year-accent-1')).toBe('hsl(20, 80%, 68%)');
    });

    it('should use the brand colour until the art is read', async () => {
        const card = await create(review, FALLBACK_ART_COLOUR);

        expect((card.querySelector('.year-card') as HTMLElement).style.getPropertyValue('--year-accent-2')).toBe(FALLBACK_ART_COLOUR);
    });

    it('should fall back from the wide art to the cover, then hide the image', async () => {
        const card = await create(review);
        const image = card.querySelector('.year-games__art-image') as HTMLImageElement;

        image.dispatchEvent(new Event('error'));
        expect(image.getAttribute('src')).toBe('https://img/a.png');
        expect(image.hidden).toBeFalse();

        image.dispatchEvent(new Event('error'));
        expect(image.hidden).toBeTrue();
    });

    it('should hide art without a cover to fall back to', async () => {
        const component = (await create(review), fixture.componentInstance);
        const image = document.createElement('img');

        component.onArtError({target: image} as unknown as Event, {...review.games!.games[0], imageUrl: null});

        expect(image.hidden).toBeTrue();
    });

    it('should say a game was played when nothing more is known', async () => {
        await create(review);

        expect(fixture.componentInstance.getGameDetail(review.games!.games[4])).toBe('Played');
    });

    it('should stay hidden when the year cannot be loaded or has no data', async () => {
        expect((await create(null)).querySelector('.year-card')).toBeNull();
    });

    it('should stay hidden for a year without any data', async () => {
        TestBed.resetTestingModule();
        expect((await create({...review, games: null})).querySelector('.year-card')).toBeNull();
    });
});
