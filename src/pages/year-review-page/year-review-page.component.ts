import {ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit} from '@angular/core';
import {ActivatedRoute, Router} from "@angular/router";
import {Subject, switchMap, takeUntil, of, catchError, map, distinctUntilChanged} from 'rxjs';
import {YearReviewService} from "../../services/year-review/year-review.service";
import {IGameMinutes, IYearReview, Weekday} from "../../services/year-review/types/year-review.type";
import {ActivityPlatform} from "../../services/activity/types/activity-feed.type";
import {IChartDatum} from "../../core/charts/chart.types";

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];
const WEEKDAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const PLATFORMS: Record<ActivityPlatform, { name: string, icon: string }> = {
    steam: {name: 'Steam', icon: 'fab fa-steam-symbol'},
    psn: {name: 'PlayStation', icon: 'fab fa-playstation'},
    xbox: {name: 'Xbox', icon: 'fab fa-xbox'}
};

export interface IPlatformShare {
    platform: ActivityPlatform;
    share: number;
    valueLabel: string;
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

    private readonly _numberFormat: Intl.NumberFormat = new Intl.NumberFormat('en-GB');
    private readonly _destroy: Subject<void> = new Subject();
    private readonly _service: YearReviewService = inject(YearReviewService);
    private readonly _route: ActivatedRoute = inject(ActivatedRoute);
    private readonly _router: Router = inject(Router);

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
        if (minutes < 60)
            return `${Math.round(minutes)}m`;
        const hours = minutes / 60;
        return hours < 10 ? `${Math.round(hours * 10) / 10}h` : `${this.formatNumber(Math.round(hours))}h`;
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

    /** API dates are plain local dates ("2026-07-04"): parse them as local, not UTC. */
    public toDate(value: string): Date {
        const [year, month, day] = value.split('-').map(Number);
        return new Date(year, month - 1, day);
    }

    public isTrackedFromLate(): boolean {
        const from = this.review?.playtime?.trackedFrom;
        return !!from && !from.endsWith('-01-01');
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
            detail: month.topGame ? `Top game: ${month.topGame.title}` : null
        }));
    }

    public getMonthTopGames(): { month: string, game: IGameMinutes }[] {
        return (this.review?.playtime?.months ?? [])
            .filter((month) => month.topGame !== null)
            .map((month) => ({month: MONTHS[month.month - 1], game: month.topGame as IGameMinutes}));
    }

    public getWeekdayPlaytime(): IChartDatum[] {
        return (this.review?.playtime?.weekdays ?? []).map((day) => this.weekdayDatum(day.day, day.minutes, this.formatMinutes(day.minutes)));
    }

    public getTimeOfDayPlaytime(): IChartDatum[] {
        return (this.review?.playtime?.timesOfDay ?? []).map((slot) => ({
            key: slot.label,
            label: `${slot.label} (${this.pad(slot.fromHour)}–${this.pad(slot.toHour)})`,
            value: slot.minutes,
            valueLabel: this.formatMinutes(slot.minutes)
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

    private weekdayDatum(day: Weekday, value: number, valueLabel: string): IChartDatum {
        return {key: String(day), label: WEEKDAYS[day], value, valueLabel};
    }

    private pad(hour: number): string {
        return `${hour.toString().padStart(2, '0')}:00`;
    }
}
