import {ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit} from '@angular/core';
import {ActivatedRoute} from "@angular/router";
import {catchError, map, of, Subject, switchMap, takeUntil} from 'rxjs';
import {ActivityService} from "../../services/activity/activity.service";
import {
    ActivityPlatform,
    IRecentGame,
    IRecentGames,
    IRecentUnlock,
    ITimeToBeat
} from "../../services/activity/types/activity-feed.type";

/** unlockNoun is null for Nintendo, which has no achievements. */
const PLATFORMS: Record<ActivityPlatform, { name: string, icon: string, unlockNoun: string | null }> = {
    steam: {name: 'Steam', icon: 'fab fa-steam-symbol', unlockNoun: 'achievements'},
    psn: {name: 'PlayStation', icon: 'fab fa-playstation', unlockNoun: 'trophies'},
    xbox: {name: 'Xbox', icon: 'fab fa-xbox', unlockNoun: 'achievements'},
    nintendo: {name: 'Nintendo', icon: 'icon-nintendo-switch', unlockNoun: null}
};
const PLATFORM_ORDER: ActivityPlatform[] = ['steam', 'psn', 'xbox', 'nintendo'];
const HERO_ART = 3;

/** The time to beat the tracked playtime is compared with, and which one it is. */
export interface ITimeToBeatTarget {
    label: string;
    minutes: number;
}

export interface ICommunitySummary {
    completionCompared: number;
    completionAboveAverage: number;
    playtimeCompared: number;
    playtimeAboveAverage: number;
}

@Component({
    selector: 'recent-games-page',
    templateUrl: './recent-games-page.component.html',
    styleUrls: ['./recent-games-page.component.scss'],
    changeDetection: ChangeDetectionStrategy.Eager,
    standalone: false
})
export class RecentGamesPageComponent implements OnInit, OnDestroy {

    public readonly platforms: ActivityPlatform[] = PLATFORM_ORDER;
    public platform: ActivityPlatform | null = null;
    public recentGames: IRecentGames | null = null;
    public isLoading: boolean = true;
    public hasError: boolean = false;

    private readonly _failedCovers: Set<string> = new Set();
    /** Games whose background failed to load: shown on the plain card instead. */
    private readonly _failedBackdrops: Set<string> = new Set();
    private readonly _numberFormat: Intl.NumberFormat = new Intl.NumberFormat('en-GB');
    private readonly _destroy: Subject<void> = new Subject();
    private readonly _service: ActivityService = inject(ActivityService);
    private readonly _route: ActivatedRoute = inject(ActivatedRoute);

    public ngOnInit(): void {
        this._route.paramMap
            .pipe(
                map((params) => params.get('platform')),
                switchMap((requested) => {
                    const platform = PLATFORM_ORDER.find((known) => known === requested) ?? null;
                    this.platform = platform;
                    this.recentGames = null;
                    this.hasError = platform === null;
                    this.isLoading = platform !== null;
                    if (platform === null)
                        return of(null);

                    return this._service.getRecentGames(platform).pipe(catchError(() => {
                        this.hasError = true;
                        return of(null);
                    }));
                }),
                takeUntil(this._destroy)
            )
            .subscribe((recentGames) => {
                this.recentGames = recentGames;
                this.isLoading = false;
            });
    }

    public ngOnDestroy(): void {
        this._destroy.next();
        this._destroy.complete();
    }

    public getPlatformName(platform: ActivityPlatform): string {
        return PLATFORMS[platform]?.name ?? platform;
    }

    public getPlatformIcon(platform: ActivityPlatform): string {
        return PLATFORMS[platform]?.icon ?? 'fas fa-gamepad';
    }

    /** "trophies" on PlayStation, "achievements" elsewhere. */
    public getUnlockNoun(): string {
        return (this.platform ? PLATFORMS[this.platform].unlockNoun : null) ?? 'achievements';
    }

    /** "Your last 10 Steam games", or "Your last Nintendo game" when there is only one. */
    public getGamesPhrase(platform: ActivityPlatform): string {
        const count = this.recentGames?.games.length ?? 0;
        return count === 1
            ? `Your last ${this.getPlatformName(platform)} game`
            : `Your last ${count} ${this.getPlatformName(platform)} games`;
    }

    /** False for Nintendo, which has no achievements to read or compare. */
    public hasUnlocks(): boolean {
        return this.platform !== null && PLATFORMS[this.platform].unlockNoun !== null;
    }

    public getHeroArt(): string[] {
        return (this.recentGames?.games ?? [])
            .map((game) => game.artUrl)
            .filter((artUrl): artUrl is string => !!artUrl)
            .slice(0, HERO_ART);
    }

    /** Minutes across the games in the last two weeks, or null when the platform reports none. */
    public getRecentMinutes(): number | null {
        const reported = (this.recentGames?.games ?? []).filter((game) => game.recentMinutes !== null);
        return reported.length > 0 ? reported.reduce((total, game) => total + (game.recentMinutes ?? 0), 0) : null;
    }

    public getCommunitySummary(): ICommunitySummary {
        const games = this.recentGames?.games ?? [];
        const completion = games.filter((game) => this.hasCompletionComparison(game));
        const playtime = games.filter((game) => this.hasPlaytimeComparison(game));
        return {
            completionCompared: completion.length,
            completionAboveAverage: completion.filter((game) => game.achievements!.completion > game.achievements!.averageCompletion!).length,
            playtimeCompared: playtime.length,
            playtimeAboveAverage: playtime.filter((game) => game.lifetimeMinutes! > game.community!.averageMinutes).length
        };
    }

    public hasCompletionComparison(game: IRecentGame): boolean {
        return game.achievements !== null && game.achievements.averageCompletion !== null;
    }

    public hasPlaytimeComparison(game: IRecentGame): boolean {
        return game.community !== null && game.lifetimeMinutes !== null && game.lifetimeMinutes > 0;
    }

    /** How the game's completion compares, in words, for the comparison's label. */
    public getCompletionVerdict(game: IRecentGame): string {
        const achievements = game.achievements!;
        const difference = achievements.completion - (achievements.averageCompletion ?? 0);
        if (Math.abs(difference) < 1)
            return 'About average';
        return `${this.formatPercent(Math.abs(difference))} ${difference > 0 ? 'above' : 'below'} average`;
    }

    /** How the game's lifetime playtime compares with the average owner's, in words. */
    public getPlaytimeVerdict(game: IRecentGame): string {
        const ratio = (game.lifetimeMinutes ?? 0) / game.community!.averageMinutes;
        if (ratio >= 0.9 && ratio <= 1.1)
            return 'About average';
        return ratio > 1 ? `${this.formatRatio(ratio)} the average` : `${this.formatPercent(ratio * 100)} of the average`;
    }

    public getCompletionSummary(game: IRecentGame): string {
        return `Completion: you ${this.formatPercent(game.achievements?.completion ?? 0)}, the average player ${this.formatPercent(game.achievements?.averageCompletion ?? 0)}`;
    }

    public getPlaytimeSummary(game: IRecentGame): string {
        return `Lifetime playtime: you ${this.formatMinutes(game.lifetimeMinutes ?? 0)}, the average owner ${this.formatMinutes(game.community?.averageMinutes ?? 0)}`;
    }

    public hasAnyTimeToBeat(): boolean {
        return (this.recentGames?.games ?? []).some((game) => this.getTimeToBeatTarget(game) !== null);
    }

    /** The time to compare the tracked playtime with: the main story, else the game with extras, else everything. */
    public getTimeToBeatTarget(game: IRecentGame): ITimeToBeatTarget | null {
        const times = game.timeToBeat;
        if (!times || game.lifetimeMinutes === null)
            return null;
        if (times.mainMinutes)
            return {label: 'Main story', minutes: times.mainMinutes};
        if (times.extrasMinutes)
            return {label: 'With extras', minutes: times.extrasMinutes};
        return times.completionistMinutes ? {label: 'Completionist', minutes: times.completionistMinutes} : null;
    }

    public getTimeToBeatVerdict(game: IRecentGame, target: ITimeToBeatTarget): string {
        const ratio = (game.lifetimeMinutes ?? 0) / target.minutes;
        return ratio >= 1 ? 'Past its time to beat' : `${this.formatPercent(ratio * 100)} of the way`;
    }

    public getTimeToBeatSummary(game: IRecentGame, target: ITimeToBeatTarget): string {
        const since = game.lifetimeIsTracked ? ' since tracking began' : '';
        return `Time to beat, ${target.label.toLowerCase()}: you have played ${this.formatMinutes(game.lifetimeMinutes ?? 0)}${since}, players take ${this.formatMinutes(target.minutes)}`;
    }

    /** Whether any game has something from IGDB beyond what its platform gives, for the footnote's credit. */
    public hasAnyIgdbDetail(): boolean {
        return (this.recentGames?.games ?? []).some((game) => game.timeToBeat !== null || game.releaseDate !== null || game.rating !== null);
    }

    public getRatingTitle(game: IRecentGame): string | null {
        return game.rating !== null && game.ratingCount ? `IGDB rating from ${this.formatNumber(game.ratingCount)} ${game.ratingCount === 1 ? 'rating' : 'ratings'}` : null;
    }

    /** Every time IGDB has, and how many players they come from. */
    public getTimeToBeatDetail(times: ITimeToBeat): string {
        const parts = [
            times.mainMinutes ? `Main story ${this.formatMinutes(times.mainMinutes)}` : null,
            times.extrasMinutes ? `with extras ${this.formatMinutes(times.extrasMinutes)}` : null,
            times.completionistMinutes ? `completionist ${this.formatMinutes(times.completionistMinutes)}` : null
        ].filter((part): part is string => part !== null);
        const players = times.submissions > 0 ? ` · ${this.formatNumber(times.submissions)} IGDB ${times.submissions === 1 ? 'player' : 'players'}` : '';
        return parts.join(' · ').replace(/^./, (first) => first.toUpperCase()) + players;
    }

    public getTimeToBeatWidth(game: IRecentGame, minutes: number, target: ITimeToBeatTarget): number {
        const longest = Math.max(game.lifetimeMinutes ?? 0, target.minutes);
        return longest > 0 ? minutes / longest * 100 : 0;
    }

    /** Bar width as a share of the longer of the two playtimes, so both bars use the same scale. */
    public getPlaytimeWidth(game: IRecentGame, minutes: number): number {
        const longest = Math.max(game.lifetimeMinutes ?? 0, game.community?.averageMinutes ?? 0);
        return longest > 0 ? minutes / longest * 100 : 0;
    }

    /** Up to three genres, then the release year and IGDB's rating when known. */
    public getGameDetail(game: IRecentGame): string {
        return [
            ...game.genres.slice(0, 3),
            game.releaseDate ? game.releaseDate.slice(0, 4) : null,
            game.rating !== null ? `Rated ${game.rating}` : null
        ].filter((part): part is string => !!part).join(' · ');
    }

    public getUnlockDetail(unlock: IRecentUnlock): string {
        const parts: string[] = [];
        if (unlock.trophyType)
            parts.push(unlock.trophyType.charAt(0).toUpperCase() + unlock.trophyType.slice(1));
        if (unlock.gamerscore)
            parts.push(`${unlock.gamerscore}G`);
        if (unlock.rarityPercent !== null)
            parts.push(`${this.formatRarity(unlock.rarityPercent)} of players`);
        return parts.join(' · ');
    }

    /** The rarest unlock is shown on its own unless it is already among the latest. */
    public getRarestUnlock(game: IRecentGame): IRecentUnlock | null {
        const rarest = game.achievements?.rarestUnlock ?? null;
        if (!rarest)
            return null;
        const isLatest = game.achievements!.latestUnlocks.some((unlock) =>
            unlock.name === rarest.name && unlock.unlockedAt.getTime() === rarest.unlockedAt.getTime());
        return isLatest ? null : rarest;
    }

    public isRare(unlock: IRecentUnlock): boolean {
        return unlock.rarityPercent !== null && unlock.rarityPercent < 10;
    }

    /** The image a card's colour comes from: its wide artwork, otherwise its cover. Blurred, so either gives the same wash. */
    public getBackdrop(game: IRecentGame): string | null {
        if (this._failedBackdrops.has(this.getGameKey(game)))
            return null;
        if (game.artUrl)
            return game.artUrl;
        return this.hasCover(game) ? game.imageUrls[0] : null;
    }

    public onBackdropError(game: IRecentGame): void {
        this._failedBackdrops.add(this.getGameKey(game));
    }

    public getGameKey(game: IRecentGame): string {
        return `${game.platform}:${game.titleId}`;
    }

    public hasCover(game: IRecentGame): boolean {
        return game.imageUrls.length > 0 && !this._failedCovers.has(this.getGameKey(game));
    }

    /** Walks the game's remaining cover candidates; once all have failed, the view shows the gamepad icon. */
    public onCoverError(event: Event, game: IRecentGame): void {
        const image = event.target as HTMLImageElement;
        const attempt = Number(image.dataset['fallback'] ?? 0) + 1;
        image.dataset['fallback'] = String(attempt);

        if (attempt < game.imageUrls.length)
            image.src = game.imageUrls[attempt];
        else
            this._failedCovers.add(this.getGameKey(game));
    }

    public formatMinutes(minutes: number): string {
        if (minutes < 60)
            return `${Math.round(minutes)}m`;
        const hours = minutes / 60;
        return hours < 10 ? `${Math.round(hours * 10) / 10}h` : `${this.formatNumber(Math.round(hours))}h`;
    }

    public formatNumber(value: number): string {
        return this._numberFormat.format(value);
    }

    public formatPercent(percent: number): string {
        return percent < 10 && percent > 0 ? `${Math.round(percent * 10) / 10}%` : `${Math.round(percent)}%`;
    }

    public formatRarity(percent: number): string {
        return percent < 1 ? `${Math.round(percent * 100) / 100}%` : `${Math.round(percent * 10) / 10}%`;
    }

    private formatRatio(ratio: number): string {
        return ratio < 10 ? `${Math.round(ratio * 10) / 10}×` : `${Math.round(ratio)}×`;
    }
}
