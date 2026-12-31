import {ChangeDetectionStrategy, ChangeDetectorRef, Component, inject, OnDestroy, OnInit} from '@angular/core';
import {ActivatedRoute, Router} from "@angular/router";
import {Subject, switchMap, takeUntil, of, catchError, map, distinctUntilChanged} from 'rxjs';
import {YearReviewService} from "../../services/year-review/year-review.service";
import {formatPlaytime} from "../../services/year-review/format-playtime";
import {ICommunityGame, IGameMinutes, IPlatformMinutes, IPlayedGame, IYearReview, Weekday} from "../../services/year-review/types/year-review.type";
import {ActivityPlatform} from "../../services/activity/types/activity-feed.type";
import {describeTimeToBeat, getTimeToBeatTarget, ITimeToBeatTarget, summariseTimeToBeat} from "../../services/activity/time-to-beat";
import {IChartDatum, IChartPart} from "../../core/charts/chart.types";
import {ArtPaletteService, FALLBACK_ART_COLOUR} from "../../core/game-art/art-palette.service";

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
const WEEKDAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
/** One featured game and eight more: a full grid of four columns and three rows. */
const SHOWCASE_GAMES = 9;
const HERO_ART = 3;
const PLATFORMS: Record<ActivityPlatform, { name: string, icon: string }> = {
    steam: {name: 'Steam', icon: 'fab fa-steam-symbol'},
    psn: {name: 'PlayStation', icon: 'fab fa-playstation'},
    xbox: {name: 'Xbox', icon: 'fab fa-xbox'},
    nintendo: {name: 'Nintendo', icon: 'icon-nintendo-switch'}
};

/** The order platforms stack in on every chart, so each keeps its place; it keeps the two closest colours apart. */
const PLATFORM_ORDER: ActivityPlatform[] = ['steam', 'psn', 'xbox', 'nintendo'];

export interface IPlatformShare {
    platform: ActivityPlatform;
    share: number;
    valueLabel: string;
}

export interface IMonthPlatformShare {
    platform: ActivityPlatform;
    share: number;
}

export interface IMonthSection {
    month: string;
    days: IChartDatum[];
    topGame: IGameMinutes | null;
    topPlatform: IMonthPlatformShare | null;
    platforms: ActivityPlatform[];
}

@Component({
    selector: 'year-review-page',
    templateUrl: './year-review-page.component.html',
    styleUrls: ['./year-review-page.component.scss'],
    changeDetection: ChangeDetectionStrategy.Eager,
    standalone: false
})
export class YearReviewPageComponent implements OnInit, OnDestroy {

    public years: number[] = [];
    public selectedYear: number | null = null;
    public review: IYearReview | null = null;
    public isLoading: boolean = true;
    public hasError: boolean = false;
    /** One colour per showcase game, read from its art; the brand colour until then. */
    public accents: string[] = [];

    private readonly _numberFormat: Intl.NumberFormat = new Intl.NumberFormat('en-GB');
    private readonly _destroy: Subject<void> = new Subject();
    private readonly _service: YearReviewService = inject(YearReviewService);
    private readonly _route: ActivatedRoute = inject(ActivatedRoute);
    private readonly _router: Router = inject(Router);
    private readonly _palette: ArtPaletteService = inject(ArtPaletteService);
    private readonly _changes: ChangeDetectorRef = inject(ChangeDetectorRef);

    public ngOnInit(): void {
        this._service.getYears()
            .pipe(
                switchMap((result) => {
                    this.years = result.years;
                    return this._route.paramMap.pipe(map((params) => {
                        const requested = Number(params.get('year'));
                        if (this.years.includes(requested))
                            return requested;
                        return this.years.includes(result.currentYear) ? result.currentYear : this.years[0] ?? null;
                    }));
                }),
                distinctUntilChanged(),
                switchMap((year) => {
                    this.selectedYear = year;
                    this.isLoading = year !== null;
                    this.review = null;
                    this.hasError = false;
                    return year === null ? of(null) : this._service.getReview(year).pipe(catchError(() => {
                        this.hasError = true;
                        return of(null);
                    }));
                }),
                takeUntil(this._destroy)
            )
            .subscribe({
                next: (review) => {
                    this.review = review;
                    this.isLoading = false;
                    this.readAccents();
                },
                error: () => {
                    this.hasError = true;
                    this.isLoading = false;
                }
            });
    }

    public ngOnDestroy(): void {
        this._destroy.next();
        this._destroy.complete();
    }

    public selectYear(value: string): void {
        void this._router.navigate(['/year-in-review', Number(value)]);
    }

    public getPlatformName(platform: ActivityPlatform): string {
        return PLATFORMS[platform]?.name ?? platform;
    }

    public getPlatformIcon(platform: ActivityPlatform): string {
        return PLATFORMS[platform]?.icon ?? 'fas fa-gamepad';
    }

    /** "45m" under an hour, "7.5h" under ten hours, then whole hours: "1,234h". */
    public formatMinutes(minutes: number): string {
        return formatPlaytime(minutes);
    }

    public formatNumber(value: number): string {
        return this._numberFormat.format(value);
    }

    public formatShare(share: number): string {
        return share >= 0.1 || share === 0 ? `${Math.round(share * 100)}%` : `${Math.round(share * 1000) / 10}%`;
    }

    public formatRarity(percent: number): string {
        return percent < 1 ? `${Math.round(percent * 100) / 100}%` : `${Math.round(percent * 10) / 10}%`;
    }

    /** Shares of a set, 0-100: one decimal under 10%, then whole numbers. */
    public formatPercent(percent: number): string {
        return percent < 10 && percent > 0 ? `${Math.round(percent * 10) / 10}%` : `${Math.round(percent)}%`;
    }

    public getCompletionSummary(game: ICommunityGame): string {
        return `Completion: you ${this.formatPercent(game.completion ?? 0)}, the average player ${this.formatPercent(game.averageCompletion ?? 0)}`;
    }

    public getPlaytimeSummary(game: ICommunityGame): string {
        return `Lifetime playtime: you ${this.formatMinutes(game.lifetimeMinutes ?? 0)}, the average owner ${this.formatMinutes(game.averageMinutes ?? 0)}`;
    }

    public hasAnyTimeToBeat(): boolean {
        return (this.review?.community?.games ?? []).some((game) => this.getTimeToBeatTarget(game) !== null);
    }

    public getTimeToBeatTarget(game: ICommunityGame): ITimeToBeatTarget | null {
        return getTimeToBeatTarget(game.timeToBeat, game.lifetimeMinutes);
    }

    /** Nintendo reports no lifetime total: its playtime is what the dashboard has tracked. */
    public getTimeToBeatSummary(game: ICommunityGame, target: ITimeToBeatTarget): string {
        return summariseTimeToBeat(game.lifetimeMinutes ?? 0, target, game.platform === 'nintendo');
    }

    public getTimeToBeatDetail(game: ICommunityGame): string {
        return `${describeTimeToBeat(game.timeToBeat!)}${game.platform === 'nintendo' ? ' · yours since tracking began' : ''}`;
    }

    /** Both playtime bars share one scale: the longer of the two fills the row. */
    public getPlaytimeWidth(game: ICommunityGame, minutes: number, other: number | null = game.averageMinutes): number {
        const longest = Math.max(game.lifetimeMinutes ?? 0, other ?? 0);
        return longest > 0 ? minutes / longest * 100 : 0;
    }

    /** API dates are plain local dates ("2026-07-04"): parse them as local, not UTC. */
    public toDate(value: string): Date {
        const [year, month, day] = value.split('-').map(Number);
        return new Date(year, month - 1, day);
    }

    public getShowcaseGames(): IPlayedGame[] {
        return this.review?.games?.games.slice(0, SHOWCASE_GAMES) ?? [];
    }

    /** Wide art of the top games, behind the hero. */
    public getHeroArt(): string[] {
        return (this.review?.games?.games ?? [])
            .map((game) => game.artUrl)
            .filter((url): url is string => !!url)
            .slice(0, HERO_ART);
    }

    public getAccent(index: number): string {
        return this.accents[index] ?? FALLBACK_ART_COLOUR;
    }

    /** What a game is known for this year: tracked time, then unlocks, then its last play. */
    public getPlayedGameDetail(game: IPlayedGame): string {
        const parts: string[] = [];
        if (game.minutes > 0)
            parts.push(this.formatMinutes(game.minutes));
        if (game.unlocks > 0)
            parts.push(`${this.formatNumber(game.unlocks)} ${game.unlocks === 1 ? 'unlock' : 'unlocks'}`);
        if (parts.length === 0 && game.lastPlayed)
            parts.push(`last played ${game.lastPlayed.toLocaleDateString('en-GB', {day: 'numeric', month: 'short'})}`);
        return parts.join(' · ') || 'played';
    }

    public getPlatformGameCounts(): string {
        return (this.review?.games?.platforms ?? [])
            .map((platform) => `${this.formatNumber(platform.count)} on ${this.getPlatformName(platform.platform)}`)
            .join(', ');
    }

    public getGameGenres(): IChartDatum[] {
        return (this.review?.games?.genres ?? []).map((genre) => ({
            key: genre.genre,
            label: genre.genre,
            value: genre.share,
            valueLabel: `${this.formatNumber(genre.games)} ${genre.games === 1 ? 'game' : 'games'}`,
            detail: this.formatShare(genre.share)
        }));
    }

    /** Falls back from the wide art to the cover, then to the tile's plain background. */
    public onArtError(event: Event, game: { imageUrl: string | null }): void {
        const image = event.target as HTMLImageElement;
        if (game.imageUrl && image.dataset['fallback'] !== 'cover' && image.src !== game.imageUrl) {
            image.dataset['fallback'] = 'cover';
            image.src = game.imageUrl;
        } else {
            image.hidden = true;
        }
    }

    public getPlatformShares(): IPlatformShare[] {
        const platforms = this.review?.playtime?.platforms ?? [];
        const total = platforms.reduce((sum, platform) => sum + platform.minutes, 0);
        return platforms
            .filter((platform) => platform.minutes > 0)
            .map((platform) => ({
                platform: platform.platform,
                share: total > 0 ? platform.minutes / total : 0,
                valueLabel: this.formatMinutes(platform.minutes)
            }));
    }

    /** The platforms played this year, in the order the charts stack them. */
    public getChartPlatforms(): ActivityPlatform[] {
        const played = this.review?.playtime?.platforms ?? [];
        return PLATFORM_ORDER.filter((platform) => played.some((item) => item.platform === platform && item.minutes > 0));
    }

    public getPlatformSummary(): string {
        return 'Playtime by platform: ' + this.getPlatformShares()
            .map((share) => `${this.getPlatformName(share.platform)} ${share.valueLabel} (${this.formatShare(share.share)})`)
            .join(', ');
    }

    public getMonthPlaytime(): IChartDatum[] {
        return (this.review?.playtime?.months ?? []).map((month) => ({
            key: String(month.month),
            label: MONTHS[month.month - 1],
            value: month.minutes,
            valueLabel: this.formatMinutes(month.minutes),
            detail: month.topGame ? `Top game: ${month.topGame.title}` : null,
            parts: this.splitByPlatform(month.platforms)
        }));
    }

    /** Each month with playtime, its daily chart and its top game and platform. */
    public getMonthSections(): IMonthSection[] {
        return (this.review?.playtime?.months ?? [])
            .filter((month) => month.topGame !== null || month.platforms.some((platform) => platform.minutes > 0) || month.days.some((day) => day.minutes > 0))
            .map((month) => ({
                month: MONTHS[month.month - 1],
                days: month.days.map((day) => ({
                    key: String(day.day),
                    label: String(day.day),
                    value: day.minutes,
                    valueLabel: this.formatMinutes(day.minutes),
                    parts: this.splitByPlatform(day.platforms)
                })),
                topGame: month.topGame,
                topPlatform: this.getTopPlatform(month.platforms),
                platforms: PLATFORM_ORDER.filter((platform) => month.platforms.some((item) => item.platform === platform && item.minutes > 0))
            }));
    }

    public getWeekdayPlaytime(): IChartDatum[] {
        return (this.review?.playtime?.weekdays ?? []).map((day) => ({
            ...this.weekdayDatum(day.day, day.minutes, this.formatMinutes(day.minutes)),
            parts: this.splitByPlatform(day.platforms)
        }));
    }

    public getTimeOfDayPlaytime(): IChartDatum[] {
        return (this.review?.playtime?.timesOfDay ?? []).map((slot) => ({
            key: slot.label,
            label: `${slot.label} (${this.pad(slot.fromHour)}–${this.pad(slot.toHour)})`,
            value: slot.minutes,
            valueLabel: this.formatMinutes(slot.minutes),
            parts: this.splitByPlatform(slot.platforms)
        }));
    }

    public getGenres(): IChartDatum[] {
        return (this.review?.playtime?.genres ?? []).map((genre) => ({
            key: genre.genre,
            label: genre.genre,
            value: genre.minutes,
            valueLabel: this.formatShare(genre.share),
            detail: this.formatMinutes(genre.minutes)
        }));
    }

    public getMonthUnlocks(): IChartDatum[] {
        return (this.review?.achievements?.months ?? []).map((month) => ({
            key: String(month.month),
            label: MONTHS[month.month - 1],
            value: month.count,
            valueLabel: this.formatNumber(month.count)
        }));
    }

    public getUnlockGames(): IChartDatum[] {
        return (this.review?.achievements?.topGames ?? []).map((game) => ({
            key: game.platform + game.title,
            label: `${game.title} (${this.getPlatformName(game.platform)})`,
            value: game.count,
            valueLabel: this.formatNumber(game.count)
        }));
    }

    public getWeekdayUnlocks(): IChartDatum[] {
        return (this.review?.achievements?.weekdays ?? []).map((day) => this.weekdayDatum(day.day, day.count, this.formatNumber(day.count)));
    }

    public getBusiestWeekday(): string | null {
        const weekdays = this.review?.playtime?.weekdays ?? [];
        const busiest = weekdays.reduce<{ day: Weekday, minutes: number } | null>((best, day) => !best || day.minutes > best.minutes ? day : best, null);
        return busiest && busiest.minutes > 0 ? WEEKDAYS[busiest.day] : null;
    }

    public getPlatformUnlocks(): string {
        return (this.review?.achievements?.platforms ?? [])
            .map((platform) => `${this.getPlatformName(platform.platform)} ${this.formatNumber(platform.count)}`)
            .join(' · ');
    }

    private readAccents(): void {
        const review = this.review;
        this.accents = [];
        this.getShowcaseGames().forEach((game, index) => {
            this._palette.getAccent(game.artUrl ?? game.imageUrl).then((accent) => {
                if (this.review !== review)
                    return;
                const accents = [...this.accents];
                accents[index] = accent;
                this.accents = accents;
                this._changes.markForCheck();
            });
        });
    }

    private getTopPlatform(platforms: IPlatformMinutes[]): IMonthPlatformShare | null {
        let top: IPlatformMinutes | null = null;
        let total = 0;
        for (const platform of platforms) {
            if (platform.minutes <= 0)
                continue;
            total += platform.minutes;
            if (!top || platform.minutes > top.minutes)
                top = platform;
        }
        return top ? {platform: top.platform, share: top.minutes / total} : null;
    }

    private splitByPlatform(platforms: IPlatformMinutes[]): IChartPart[] {
        return PLATFORM_ORDER
            .map((platform) => platforms.find((item) => item.platform === platform))
            .filter((item): item is IPlatformMinutes => !!item && item.minutes > 0)
            .map((item) => ({
                key: item.platform,
                label: this.getPlatformName(item.platform),
                value: item.minutes,
                valueLabel: this.formatMinutes(item.minutes)
            }));
    }

    private weekdayDatum(day: Weekday, value: number, valueLabel: string): IChartDatum {
        return {key: String(day), label: WEEKDAYS[day], value, valueLabel};
    }

    private pad(hour: number): string {
        return `${hour.toString().padStart(2, '0')}:00`;
    }
}
