import {
    AfterViewInit,
    ChangeDetectionStrategy,
    Component,
    ElementRef,
    inject,
    LOCALE_ID,
    OnDestroy,
    OnInit,
    QueryList,
    signal,
    ViewChildren
} from '@angular/core';
import {formatDate} from '@angular/common';
import {Subject, takeUntil} from 'rxjs';
import {SteamApiService} from "../../services/steam-api/steam-api.service";
import {ISteamUserProfile} from "../../services/steam-api/types/steam-user-profile.type";
import {ISteamUserProfileDecoration} from "../../services/steam-api/types/steam-user-profile-decoration.type";
import {ISteamOwnedGameStats} from "../../services/steam-api/types/steam-owned-game-stats.type";
import {SteamUserStatus} from "../../services/steam-api/types/steam-user-status.type";
import {UptimeKumaService} from "../../services/uptime-kuma/uptime-kuma.service";
import {ActivityService} from "../../services/activity/activity.service";
import {
    ActivityPlatform,
    IActivityEntry,
    IActivityFeed,
    IActivityPlatformStatus,
    IPlatformLibrary,
    IPlatformProfile,
    ITrophyCounts
} from "../../services/activity/types/activity-feed.type";

export interface IConsoleLibrary {
    platform: ActivityPlatform;
    library: IPlatformLibrary;
}

/** One platform's part of the recent activity card. */
export interface IActivityGroup {
    platform: ActivityPlatform;
    entries: IActivityEntry[];
    /** How many recent games the platform reported; its own page lists them all. */
    total: number;
}

/** A heartbeat bar's size in CSS pixels, snapped to whole screen pixels. */
export interface IHistoryBarSize {
    width: number;
    gap: number;
    height: number;
    /** Right padding that puts the newest bar's right edge on a screen pixel. */
    nudge: number;
}

export interface ILibraryStat {
    value: string;
    label: string;
}
import {
    IUptimeKumaHeartbeat,
    IUptimeKumaMonitor,
    IUptimeKumaStatus
} from "../../services/uptime-kuma/types/uptime-kuma-status.type";

@Component({
    selector: 'welcome-page',
    templateUrl: './dashboard-page.component.html',
    styleUrls: ['./dashboard-page.component.scss'],
    changeDetection: ChangeDetectionStrategy.Eager,
    standalone: false
})
export class DashboardPageComponent implements OnInit, AfterViewInit, OnDestroy {

    public currentYear: number = 0;
    public profile: ISteamUserProfile | null = null;
    public profileDecoration: ISteamUserProfileDecoration | null = null;
    public activityFeed: IActivityFeed | null = null;
    public isActivityLoading: boolean = true;
    public ownedGameStats: ISteamOwnedGameStats | null = null;
    public uptimeStatus: IUptimeKumaStatus | null = null;
    public isUptimeKumaLoading: boolean = true;
    public serverAddressCopied: boolean = false;
    public SteamUserStatus = SteamUserStatus;
    /**
     * How many heartbeat bars fit across a monitor's history, as Uptime Kuma's own status page does it:
     * the newest checks that fit, not a fixed time window. 0 until the history has been measured.
     */
    public readonly historySlots = signal(0);
    /**
     * At 125% or 150% display scaling a 5px bar is 6.25 or 7.5 screen pixels, and the browser rounds
     * each bar and gap differently, so they look uneven. Sizes are snapped to whole screen pixels instead.
     */
    public readonly historyBarSize = signal<IHistoryBarSize>({width: 5, gap: 2, height: 18, nudge: 0});
    /** Trophy colours are data rather than CSS so the component stays inside its style budget. */
    public readonly trophyTiers: { key: keyof ITrophyCounts, colour: string }[] = [
        {key: 'platinum', colour: '#b9d3ee'},
        {key: 'gold', colour: '#e6b74a'},
        {key: 'silver', colour: '#c3c7cc'},
        {key: 'bronze', colour: '#c98a5a'}
    ];

    private readonly _gameServersAddress: string = 'server.citr0s.com';
    /** Entries whose cover candidates all failed to load: shown with the gamepad icon instead. */
    private readonly _failedCovers: Set<string> = new Set();
    private readonly _platformLabels: Record<ActivityPlatform, { name: string, icon: string }> = {
        steam: {name: 'Steam', icon: 'fab fa-steam-symbol'},
        psn: {name: 'PlayStation', icon: 'fab fa-playstation'},
        xbox: {name: 'Xbox', icon: 'fab fa-xbox'},
        nintendo: {name: 'Nintendo', icon: 'icon-nintendo-switch'}
    };
    /** Recent activity shows each platform's newest games, in the library cards' order. */
    private readonly _activityPlatforms: ActivityPlatform[] = ['steam', 'psn', 'xbox', 'nintendo'];
    private readonly _gamesPerPlatform: number = 3;
    /** Steam's profile link and library card come from /api/steam, so only the consoles are listed here. */
    private readonly _consolePlatforms: ActivityPlatform[] = ['psn', 'xbox', 'nintendo'];
    private readonly _numberFormat: Intl.NumberFormat = new Intl.NumberFormat('en-GB');

    /** The bars' intended size in CSS pixels, before snapping; the stylesheet's fallbacks match. */
    private readonly _historyBarWidth: number = 5;
    private readonly _historyBarGap: number = 2;
    private readonly _historyBarHeight: number = 18;
    private _historyTrack: HTMLElement | null = null;
    private _historyResizeObserver: ResizeObserver | null = null;

    @ViewChildren('historyTrack')
    private readonly _historyTracks!: QueryList<ElementRef<HTMLElement>>;

    private readonly _destroy: Subject<void> = new Subject();
    private readonly _steamApiService: SteamApiService = inject(SteamApiService);
    private readonly _uptimeKumaService: UptimeKumaService = inject(UptimeKumaService);
    private readonly _activityService: ActivityService = inject(ActivityService);
    private readonly _locale: string = inject(LOCALE_ID);

    public ngOnInit(): void {
        this.currentYear = new Date().getFullYear();

        this._steamApiService
            .getUserProfile()
            .pipe(takeUntil(this._destroy))
            .subscribe((profile) => {
                this.profile = profile;
            });

        this._steamApiService
            .getUserProfileDecoration()
            .pipe(takeUntil(this._destroy))
            .subscribe((decoration) => {
                this.profileDecoration = decoration;
            });

        this._activityService
            .getActivity()
            .pipe(takeUntil(this._destroy))
            .subscribe({
                next: (feed) => {
                    this.activityFeed = feed;
                    this.isActivityLoading = false;
                },
                error: () => {
                    this.activityFeed = null;
                    this.isActivityLoading = false;
                }
            });

        this._steamApiService
            .getOwnedGameStats()
            .pipe(takeUntil(this._destroy))
            .subscribe({
                next: (stats) => {
                    this.ownedGameStats = stats;
                },
                error: () => {
                    this.ownedGameStats = null;
                }
            });

        this._uptimeKumaService
            .getStatus()
            .pipe(takeUntil(this._destroy))
            .subscribe({
                next: (status) => {
                    this.uptimeStatus = status;
                    this.isUptimeKumaLoading = false;
                },
                error: () => {
                    this.uptimeStatus = null;
                    this.isUptimeKumaLoading = false;
                }
            });
    }


    public getSteamStatusClass(): string {
        return this.getSteamStatusLabel().toLowerCase();
    }

    public isPlayingGame(): boolean {
        return !!this.profile?.gameExtraInfo && this.profile.status !== SteamUserStatus.Offline;
    }

    public getSteamStatusLabel(): string {
        if (!this.profile)
            return 'Offline';

        if (this.isPlayingGame())
            return 'In-Game';

        return SteamUserStatus[this.profile.status];
    }

    public getRecentPlaytime(): string {
        const totalMinutes = this.activityFeed?.entries.reduce(
            (total, entry) => total + (entry.recentMinutes ?? 0),
            0
        ) ?? 0;

        return this.displayTimeFrom(totalMinutes);
    }

    public getRecentPlaytimeCaption(): string {
        return 'across tracked games';
    }

    public getPlatformName(platform: ActivityPlatform): string {
        return this._platformLabels[platform]?.name ?? platform;
    }

    public getPlatformIcon(platform: ActivityPlatform): string {
        return this._platformLabels[platform]?.icon ?? 'fas fa-gamepad';
    }

    public getConsoleProfiles(): { platform: ActivityPlatform, profile: IPlatformProfile }[] {
        return this.getConsoleStatuses()
            .filter((status) => status.profile !== null)
            .map((status) => ({platform: status.platform, profile: status.profile as IPlatformProfile}));
    }

    /**
     * "Playing <game>" or "Online", "Away", or when it was last online; "Status unknown" when
     * the platform says neither. Nintendo has no presence, so its badge says when a game was last played
     * unless the latest poll saw today's playtime go up.
     */
    public getConsoleStatusLabel(profile: IPlatformProfile, platform?: ActivityPlatform): string {
        const lastOnline = profile.lastOnline ? formatDate(profile.lastOnline, 'MMM d, HH:mm', this._locale) : null;
        if (profile.status === 'online' && profile.currentGame)
            return `Playing ${profile.currentGame}`;
        if (platform === 'nintendo')
            return lastOnline ? `Last played ${lastOnline}` : 'Nothing played yet';

        switch (profile.status) {
            case 'online':
                return 'Online';
            case 'away':
                return 'Away';
            case 'offline':
                return lastOnline ? `Offline · last online ${lastOnline}` : 'Offline';
            default:
                return lastOnline ? `Last online ${lastOnline}` : 'Status unknown';
        }
    }

    public getConsoleLibraries(): IConsoleLibrary[] {
        return this.getConsoleStatuses()
            .filter((status) => status.library !== null)
            .map((status) => ({platform: status.platform, library: status.library as IPlatformLibrary}));
    }

    /** The four tiles of a console library card; which ones depends on what the platform reports. */
    public getLibraryStats(library: IPlatformLibrary): ILibraryStat[] {
        const stats: ILibraryStat[] = [
            {value: this.formatNumber(library.playedCount), label: 'Played'},
            {value: this.formatNumber(library.recentlyActiveCount), label: 'Active recently'}
        ];

        // Nintendo's figures are only what the dashboard recorded, so its playtime says so and shows minutes too.
        if (library.totalPlaytimeMinutes !== null && library.trackedSince !== null)
            stats.push({value: this.displayTimeFrom(library.totalPlaytimeMinutes), label: 'Tracked playtime'});
        else if (library.totalPlaytimeMinutes !== null)
            stats.push({value: `${this.formatNumber(Math.round(library.totalPlaytimeMinutes / 60))}h`, label: 'Total playtime'});
        if (library.daysPlayed !== null)
            stats.push({value: this.formatNumber(library.daysPlayed), label: library.daysPlayed === 1 ? 'Day played' : 'Days played'});
        if (library.trophyLevel !== null)
            stats.push({value: this.formatNumber(library.trophyLevel), label: 'Trophy level'});
        if (library.gamerscore !== null)
            stats.push({value: this.formatNumber(library.gamerscore), label: 'Gamerscore'});
        if (library.achievementsUnlocked !== null)
            stats.push({value: this.formatNumber(library.achievementsUnlocked), label: 'Achievements'});

        return stats;
    }

    /** For a library recorded by the dashboard itself: when recording began and why. Null for the platforms' own figures. */
    public getLibraryNote(library: IPlatformLibrary): string | null {
        if (library.trackedSince === null)
            return null;

        const since = formatDate(`${library.trackedSince}T00:00`, 'MMM d, y', this._locale);
        return `Recorded by this dashboard since ${since}. Nintendo shares no library or lifetime figures.`;
    }

    public formatNumber(value: number): string {
        return this._numberFormat.format(value);
    }

    /** Each platform with recent games, with its newest few; the feed is already newest first. */
    public getActivityGroups(): IActivityGroup[] {
        const entries = this.activityFeed?.entries ?? [];
        return this._activityPlatforms
            .map((platform) => {
                const played = entries.filter((entry) => entry.platform === platform);
                return {platform, entries: played.slice(0, this._gamesPerPlatform), total: played.length};
            })
            .filter((group) => group.total > 0);
    }

    public getActivityGameCount(): number {
        return this.getActivityGroups().reduce((count, group) => count + group.entries.length, 0);
    }

    /** Null when the game was not played in the last two weeks, so the view shows when it was last played. */
    public getEntryRecentLabel(entry: IActivityEntry): string | null {
        if (!entry.recentMinutes)
            return null;

        return `${this.displayTimeFrom(entry.recentMinutes)} in the last two weeks`;
    }

    private getConsoleStatuses(): IActivityPlatformStatus[] {
        const statuses = this.activityFeed?.platforms ?? [];
        return this._consolePlatforms
            .map((platform) => statuses.find((status) => status.platform === platform))
            .filter((status): status is IActivityPlatformStatus => status !== undefined);
    }

    public getEntryKey(entry: IActivityEntry): string {
        return `${entry.platform}:${entry.titleId}`;
    }

    public hasCover(entry: IActivityEntry): boolean {
        return entry.imageUrls.length > 0 && !this._failedCovers.has(this.getEntryKey(entry));
    }

    public getCoverUrl(entry: IActivityEntry): string {
        return entry.imageUrls[0];
    }

    /** Walks the entry's remaining cover candidates; once all have failed, the view shows the gamepad icon. */
    public onCoverError(event: Event, entry: IActivityEntry): void {
        const image = event.target as HTMLImageElement;
        const attempt = Number(image.dataset['fallback'] ?? 0) + 1;
        image.dataset['fallback'] = String(attempt);

        if (attempt < entry.imageUrls.length)
            image.src = entry.imageUrls[attempt];
        else
            this._failedCovers.add(this.getEntryKey(entry));
    }

    public getUptimeGroups(): string[] {
        return [...new Set(this.uptimeStatus?.monitors.map((monitor) => monitor.groupName) ?? [])];
    }

    public getMonitors(groupName: string): IUptimeKumaMonitor[] {
        return this.uptimeStatus?.monitors.filter((monitor) => monitor.groupName === groupName) ?? [];
    }

    public getOnlineMonitorCount(): number {
        return this.uptimeStatus?.monitors.filter((monitor) => monitor.isUp === true).length ?? 0;
    }

    public getMonitorStatusClass(monitor: IUptimeKumaMonitor): string {
        if (monitor.isUp === true)
            return 'online';

        if (monitor.isUp === false)
            return 'offline';

        return 'unknown';
    }

    public getMonitorStatusLabel(monitor: IUptimeKumaMonitor): string {
        if (monitor.isUp === true)
            return 'Online';

        if (monitor.isUp === false)
            return 'Offline';

        return 'Unknown';
    }

    public getHeartbeatStatusClass(status: number): string {
        switch (status) {
            case 1:
                return 'up';
            case 0:
                return 'down';
            case 2:
                return 'pending';
            case 3:
                return 'maintenance';
            default:
                return 'unknown';
        }
    }

    /**
     * The newest heartbeats that fit, oldest first, so the latest check is on the right.
     * A monitor with fewer checks than fit is padded on the left with empty slots (null),
     * so every row's bars line up.
     */
    public getHistorySlots(monitor: IUptimeKumaMonitor): (IUptimeKumaHeartbeat | null)[] {
        const slots = this.historySlots();

        if (slots <= 0)
            return monitor.history;

        const shown = monitor.history.slice(-slots);

        return [...new Array<null>(slots - shown.length).fill(null), ...shown];
    }

    public displayUptime(uptime: number): string {
        return `${(uptime * 100).toFixed(2)}%`;
    }

    public displayTimeFrom(totalMinutes: number): string {
        const hours = Math.floor(totalMinutes / 60);
        const minutes = totalMinutes % 60;

        return `${hours}h ${minutes}m`;
    }

    public async copyServerAddress(): Promise<void> {
        try {
            await navigator.clipboard.writeText(this._gameServersAddress);
            this.serverAddressCopied = true;
            window.setTimeout(() => this.serverAddressCopied = false, 1800);
        } catch {
            this.serverAddressCopied = false;
        }
    }

    private observeFirstHistoryTrack(): void {
        this._historyTrack = this._historyTracks.first?.nativeElement ?? null;
        this._historyResizeObserver?.disconnect();

        if (!this._historyTrack)
            return;

        try {
            // Device pixels also change when the page moves to a screen with different scaling.
            this._historyResizeObserver?.observe(this._historyTrack, {box: 'device-pixel-content-box'});
        } catch {
            this._historyResizeObserver?.observe(this._historyTrack);
        }
    }

    private measureHistoryTrack(): void {
        if (!this._historyTrack)
            return;

        const box = this._historyTrack.getBoundingClientRect();
        const size = this.getHistoryBarSize(window.devicePixelRatio || 1, box.right);

        this.historyBarSize.set(size);
        this.historySlots.set(this.countHistorySlots(box.width - size.nudge, size));
    }

    public ngAfterViewInit(): void {
        if (typeof ResizeObserver === 'undefined')
            return;

        // Every history track sits in the same grid column, so measuring the first measures them all.
        this._historyResizeObserver = new ResizeObserver(() => this.measureHistoryTrack());

        this.observeFirstHistoryTrack();
        this._historyTracks.changes
            .pipe(takeUntil(this._destroy))
            .subscribe(() => this.observeFirstHistoryTrack());
    }

    /**
     * Bar, gap and height in whole screen pixels for this display's scaling, and the padding that puts
     * the track's right edge (in CSS pixels, from its bounding box) on a screen pixel. With every size
     * and the right edge whole, every bar and gap lands on whole pixels.
     */
    public getHistoryBarSize(devicePixelRatio: number, rightEdge: number): IHistoryBarSize {
        const snap = (cssPixels: number): number => Math.max(1, Math.round(cssPixels * devicePixelRatio)) / devicePixelRatio;
        const rightInScreenPixels = rightEdge * devicePixelRatio;
        const overhang = rightInScreenPixels - Math.floor(rightInScreenPixels + 1e-6);

        return {
            width: snap(this._historyBarWidth),
            gap: snap(this._historyBarGap),
            height: snap(this._historyBarHeight),
            nudge: Math.max(0, overhang) / devicePixelRatio
        };
    }

    public countHistorySlots(width: number, size: IHistoryBarSize = this.historyBarSize()): number {
        return Math.max(0, Math.floor((width + size.gap + 1e-6) / (size.width + size.gap)));
    }

    public ngOnDestroy(): void {
        this._historyResizeObserver?.disconnect();
        this._destroy.next();
        this._destroy.complete();
    }
}
