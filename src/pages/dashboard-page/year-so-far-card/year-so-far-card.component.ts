import {ChangeDetectionStrategy, ChangeDetectorRef, Component, inject, OnDestroy, OnInit} from '@angular/core';
import {Subject, switchMap, takeUntil} from 'rxjs';
import {YearReviewService} from "../../../services/year-review/year-review.service";
import {formatPlaytime} from "../../../services/year-review/format-playtime";
import {IPlayedGame, IYearReview} from "../../../services/year-review/types/year-review.type";
import {ActivityPlatform} from "../../../services/activity/types/activity-feed.type";
import {ArtPaletteService, FALLBACK_ART_COLOUR} from "../../../core/game-art/art-palette.service";

export interface IYearStat {
    value: string;
    label: string;
}

/** Games shown with their art; the first few also set the card's colours. */
const SHOWN_GAMES = 4;
const SHOWN_GENRES = 4;

/** The current year at a glance, in the dashboard sidebar, coloured from the art of its most played games. */
@Component({
    selector: 'year-so-far-card',
    templateUrl: './year-so-far-card.component.html',
    styleUrls: ['./year-so-far-card.component.scss'],
    changeDetection: ChangeDetectionStrategy.OnPush,
    standalone: false
})
export class YearSoFarCardComponent implements OnInit, OnDestroy {

    public review: IYearReview | null = null;
    public isLoading: boolean = true;
    /** One accent per shown game, in the same order; the brand colour until each art is read. */
    public accents: string[] = Array.from({length: SHOWN_GAMES}, () => FALLBACK_ART_COLOUR);

    private readonly _numberFormat: Intl.NumberFormat = new Intl.NumberFormat('en-GB');
    private readonly _platformLabels: Record<ActivityPlatform, { name: string, icon: string }> = {
        steam: {name: 'Steam', icon: 'fab fa-steam-symbol'},
        psn: {name: 'PlayStation', icon: 'fab fa-playstation'},
        xbox: {name: 'Xbox', icon: 'fab fa-xbox'},
        nintendo: {name: 'Nintendo', icon: 'icon-nintendo-switch'}
    };
    private readonly _destroy: Subject<void> = new Subject();
    private readonly _service: YearReviewService = inject(YearReviewService);
    private readonly _palette: ArtPaletteService = inject(ArtPaletteService);
    private readonly _changes: ChangeDetectorRef = inject(ChangeDetectorRef);

    public ngOnInit(): void {
        this._service.getYears()
            .pipe(
                switchMap((years) => this._service.getReview(years.currentYear)),
                takeUntil(this._destroy)
            )
            .subscribe({
                next: (review) => {
                    this.review = review;
                    this.isLoading = false;
                    this._changes.markForCheck();
                    this.readAccents();
                },
                error: () => {
                    this.review = null;
                    this.isLoading = false;
                    this._changes.markForCheck();
                }
            });
    }

    public ngOnDestroy(): void {
        this._destroy.next();
        this._destroy.complete();
    }

    public hasData(): boolean {
        return !!this.review && (!!this.review.games || !!this.review.playtime || !!this.review.achievements);
    }

    public getGames(): IPlayedGame[] {
        return this.review?.games?.games.slice(0, SHOWN_GAMES) ?? [];
    }

    public getGenres(): string[] {
        return this.review?.games?.genres.slice(0, SHOWN_GENRES).map((genre) => genre.genre) ?? [];
    }

    public getStats(): IYearStat[] {
        const stats: IYearStat[] = [];
        if (this.review?.playtime)
            stats.push({value: formatPlaytime(this.review.playtime.totalMinutes), label: 'Played'});
        if (this.review?.games)
            stats.push({value: this.formatNumber(this.review.games.gamesPlayed), label: this.review.games.gamesPlayed === 1 ? 'Game' : 'Games'});
        if (this.review?.achievements)
            stats.push({value: this.formatNumber(this.review.achievements.total), label: 'Unlocks'});
        return stats;
    }

    public getArtUrl(game: IPlayedGame): string | null {
        return game.artUrl ?? game.imageUrl;
    }

    public getAccent(index: number): string {
        return this.accents[index % this.accents.length];
    }

    /** What the game is known for this year: tracked time (as the year in review shows it), then unlocks, then when it was last played. */
    public getGameDetail(game: IPlayedGame): string {
        if (game.minutes > 0)
            return formatPlaytime(game.minutes);
        if (game.unlocks > 0)
            return `${this.formatNumber(game.unlocks)} ${game.unlocks === 1 ? 'unlock' : 'unlocks'}`;
        if (game.lastPlayed)
            return `Played ${game.lastPlayed.toLocaleDateString('en-GB', {day: 'numeric', month: 'short'})}`;
        return 'Played';
    }

    public getPlatformName(platform: ActivityPlatform): string {
        return this._platformLabels[platform]?.name ?? platform;
    }

    public getPlatformIcon(platform: ActivityPlatform): string {
        return this._platformLabels[platform]?.icon ?? 'fas fa-gamepad';
    }

    public getGameKey(game: IPlayedGame): string {
        return `${game.platform}:${game.titleId}`;
    }

    public onArtError(event: Event, game: IPlayedGame): void {
        const image = event.target as HTMLImageElement;
        if (game.imageUrl && image.dataset['fallback'] !== 'cover') {
            image.dataset['fallback'] = 'cover';
            image.src = game.imageUrl;
        } else {
            image.hidden = true;
        }
    }

    private formatNumber(value: number): string {
        return this._numberFormat.format(value);
    }

    private readAccents(): void {
        this.getGames().forEach((game, index) => {
            this._palette.getAccent(this.getArtUrl(game)).then((accent) => {
                this.accents = this.accents.map((current, position) => position === index ? accent : current);
                this._changes.markForCheck();
            });
        });
    }
}
