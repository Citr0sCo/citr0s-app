import {ChangeDetectionStrategy, Component, inject, OnDestroy, OnInit} from '@angular/core';
import {Subject, takeUntil} from 'rxjs';
import {SteamApiService} from "../../services/steam-api/steam-api.service";
import {ISteamUserProfile} from "../../services/steam-api/types/steam-user-profile.type";
import {ISteamUserProfileDecoration} from "../../services/steam-api/types/steam-user-profile-decoration.type";
import {ISteamOwnedGameStats} from "../../services/steam-api/types/steam-owned-game-stats.type";
import {SteamUserStatus} from "../../services/steam-api/types/steam-user-status.type";
import {UptimeKumaService} from "../../services/uptime-kuma/uptime-kuma.service";
import {ActivityService} from "../../services/activity/activity.service";
import {ActivityPlatform, IActivityEntry, IActivityFeed} from "../../services/activity/types/activity-feed.type";
import {IUptimeKumaMonitor, IUptimeKumaStatus} from "../../services/uptime-kuma/types/uptime-kuma-status.type";

@Component({
    selector: 'welcome-page',
    templateUrl: './dashboard-page.component.html',
    styleUrls: ['./dashboard-page.component.scss'],
    changeDetection: ChangeDetectionStrategy.Eager,
    standalone: false
})
export class DashboardPageComponent implements OnInit, OnDestroy {

    public currentYear: number = 0;
    public steamUserId: string = '76561198044950293';
    public profile: ISteamUserProfile | null = null;
    public profileDecoration: ISteamUserProfileDecoration | null = null;
    public activityFeed: IActivityFeed | null = null;
    public isActivityLoading: boolean = true;
    public ownedGameStats: ISteamOwnedGameStats | null = null;
    public uptimeStatus: IUptimeKumaStatus | null = null;
    public isUptimeKumaLoading: boolean = true;
    public serverAddressCopied: boolean = false;
    public SteamUserStatus = SteamUserStatus;

    public readonly gameCoverPlaceholder: string = 'assets/game-placeholder.svg';

    private readonly _gameServersAddress: string = 'server.citr0s.com';
    private readonly _platformLabels: Record<ActivityPlatform, { name: string, badge: string }> = {
        steam: {name: 'Steam', badge: 'Steam'},
        psn: {name: 'PlayStation', badge: 'PS'},
        xbox: {name: 'Xbox', badge: 'Xbox'}
    };

    private readonly _destroy: Subject<void> = new Subject();
    private readonly _steamApiService: SteamApiService = inject(SteamApiService);
    private readonly _uptimeKumaService: UptimeKumaService = inject(UptimeKumaService);
    private readonly _activityService: ActivityService = inject(ActivityService);

    public ngOnInit(): void {
        this.currentYear = new Date().getFullYear();

        this._steamApiService
            .getUserProfile(this.steamUserId)
            .pipe(takeUntil(this._destroy))
            .subscribe((profile) => {
                this.profile = profile;
            });

        this._steamApiService
            .getUserProfileDecoration(this.steamUserId)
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
            .getOwnedGameStats(this.steamUserId)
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

    public getSteamStatusLabel(): string {
        if (!this.profile)
            return 'Offline';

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
        return this.activityFeed?.entries.some((entry) => entry.recentIsPartial)
            ? 'across tracked games, partly since tracking began'
            : 'across tracked games';
    }

    public getPlatformName(platform: ActivityPlatform): string {
        return this._platformLabels[platform]?.name ?? platform;
    }

    public getPlatformBadge(platform: ActivityPlatform): string {
        return this._platformLabels[platform]?.badge ?? platform;
    }

    public getEntryRecentLabel(entry: IActivityEntry): string | null {
        if (entry.recentMinutes === null)
            return null;

        const period = entry.recentIsPartial ? 'since tracking began' : 'in the last two weeks';
        return `${this.displayTimeFrom(entry.recentMinutes)} ${period}`;
    }

    public getCoverUrl(entry: IActivityEntry): string {
        return entry.imageUrls[0] ?? this.gameCoverPlaceholder;
    }

    /** Walks the entry's remaining cover candidates, then the local placeholder, then stops. */
    public onCoverError(event: Event, entry: IActivityEntry): void {
        const image = event.target as HTMLImageElement;
        const attempt = Number(image.dataset['fallback'] ?? 0) + 1;
        image.dataset['fallback'] = String(attempt);

        if (attempt < entry.imageUrls.length)
            image.src = entry.imageUrls[attempt];
        else if (attempt === entry.imageUrls.length)
            image.src = this.gameCoverPlaceholder;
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

    public ngOnDestroy(): void {
        this._destroy.next();
        this._destroy.complete();
    }
}
