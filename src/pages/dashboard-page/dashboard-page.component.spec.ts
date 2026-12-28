import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpClientTestingModule } from '@angular/common/http/testing';
import { provideRouter, RouterModule } from '@angular/router';
import { of, throwError } from 'rxjs';
import { DashboardPageComponent } from './dashboard-page.component';
import { SteamApiService } from '../../services/steam-api/steam-api.service';
import { UptimeKumaService } from '../../services/uptime-kuma/uptime-kuma.service';
import { ISteamUserProfile } from '../../services/steam-api/types/steam-user-profile.type';
import { ActivityService } from '../../services/activity/activity.service';
import { IActivityEntry, IActivityFeed } from '../../services/activity/types/activity-feed.type';
import { ISteamOwnedGameStats } from '../../services/steam-api/types/steam-owned-game-stats.type';
import { IUptimeKumaStatus, IUptimeKumaMonitor } from '../../services/uptime-kuma/types/uptime-kuma-status.type';
import { YearReviewService } from '../../services/year-review/year-review.service';
import { YearSoFarCardComponent } from './year-so-far-card/year-so-far-card.component';
import { ArtPaletteService } from '../../core/game-art/art-palette.service';

describe('DashboardPageComponent', () => {
    let component: DashboardPageComponent;
    let fixture: ComponentFixture<DashboardPageComponent>;
    let mockSteamApiService: jasmine.SpyObj<SteamApiService>;
    let mockUptimeKumaService: jasmine.SpyObj<UptimeKumaService>;
    let mockActivityService: jasmine.SpyObj<ActivityService>;

    const mockProfile: ISteamUserProfile = {
        avatarUrl: 'https://example.com/avatar.png',
        gameExtraInfo: null,
        gameId: null,
        lastOnline: new Date(1234567890),
        profileUrl: 'https://steamcommunity.com/id/test-user',
        status: 1,
        username: 'Test User'
    };

    const steamEntry: IActivityEntry = {
        platform: 'steam',
        titleId: '1',
        title: 'Game 1',
        imageUrls: ['https://example.com/game-1.png', 'https://example.com/game-1-header.jpg'],
        storeUrl: 'https://store.steampowered.com/app/1',
        lastPlayed: new Date('2026-12-19T21:00:00Z'),
        recentMinutes: 60,
        lifetimeMinutes: 100,
        recentIsPartial: false,
        lifetimeIsTracked: false
    };

    const xboxEntry: IActivityEntry = {
        platform: 'xbox',
        titleId: 'x2',
        title: 'Game 2',
        imageUrls: [],
        storeUrl: null,
        lastPlayed: new Date('2026-12-18T12:00:00Z'),
        recentMinutes: null,
        lifetimeMinutes: null,
        recentIsPartial: false,
        lifetimeIsTracked: false
    };

    const psnEntry: IActivityEntry = {
        platform: 'psn',
        titleId: 'p3',
        title: 'Game 3',
        imageUrls: ['https://example.com/game-3.png'],
        storeUrl: null,
        lastPlayed: new Date('2026-12-17T21:00:00Z'),
        recentMinutes: 120,
        lifetimeMinutes: 200,
        recentIsPartial: true,
        lifetimeIsTracked: false
    };

    const mockActivity: IActivityFeed = {
        entries: [steamEntry, xboxEntry, psnEntry],
        platforms: [
            { platform: 'steam', lastUpdatedAt: new Date(), isStale: false, profile: null, library: null },
            {
                platform: 'xbox',
                lastUpdatedAt: new Date(),
                isStale: false,
                profile: {
                    name: 'Citr0s',
                    url: 'https://www.xbox.com/en-US/play/user/Citr0s',
                    avatarUrl: null,
                    status: null,
                    currentGame: null,
                    lastOnline: null
                },
                library: {
                    playedCount: 334,
                    recentlyActiveCount: 2,
                    totalPlaytimeMinutes: null,
                    gamerscore: 33176,
                    achievementsUnlocked: 2012,
                    trophyLevel: null,
                    trophies: null,
                    trackedSince: null,
                    daysPlayed: null
                }
            },
            {
                platform: 'psn',
                lastUpdatedAt: new Date(),
                isStale: false,
                profile: {
                    name: 'Citr0s_PS',
                    url: 'https://profile.playstation.com/Citr0s_PS',
                    avatarUrl: 'https://psn-rsc.prod.dl.playstation.net/avatar.png',
                    status: 'offline',
                    currentGame: null,
                    lastOnline: new Date(2026, 11, 18, 17, 40)
                },
                library: {
                    playedCount: 218,
                    recentlyActiveCount: 3,
                    totalPlaytimeMinutes: 6000,
                    gamerscore: null,
                    achievementsUnlocked: null,
                    trophyLevel: 294,
                    trophies: { platinum: 10, gold: 98, silver: 439, bronze: 2157 },
                    trackedSince: null,
                    daysPlayed: null
                }
            }
        ]
    };

    const mockOwnedGameStats: ISteamOwnedGameStats = {
        totalOwned: 10,
        played: 5,
        neverPlayed: 5,
        recentlyActive: 2,
        playedPercentage: 50,
        neverPlayedPercentage: 50
    };

    const mockUptimeStatus: IUptimeKumaStatus = {
        retrievedAt: new Date().toISOString(),
        monitors: [
            {
                id: 1,
                name: 'Server 1',
                groupName: 'Game Servers',
                isUp: true,
                uptime24Hours: 0.95,
                history: [
                    { status: 1, time: new Date().toISOString(), ping: 120, message: 'OK' }
                ]
            },
            {
                id: 2,
                name: 'Server 2',
                groupName: 'Web Servers',  
                isUp: false,
                uptime24Hours: 0.85,
                history: [
                    { status: 0, time: new Date().toISOString(), ping: null, message: 'Failed' }
                ]
            }
        ]
    };

    beforeEach(async () => {
        const steamApiSpy = jasmine.createSpyObj('SteamApiService', ['getUserProfile', 'getUserProfileDecoration', 'getOwnedGameStats']);
        const activitySpy = jasmine.createSpyObj('ActivityService', ['getActivity']);
        activitySpy.getActivity.and.returnValue(of(null));
        const uptimeKumaSpy = jasmine.createSpyObj('UptimeKumaService', ['getStatus']);
        steamApiSpy.getUserProfile.and.returnValue(of(null));
        steamApiSpy.getUserProfileDecoration.and.returnValue(of(null));
        steamApiSpy.getOwnedGameStats.and.returnValue(of(null));
        uptimeKumaSpy.getStatus.and.returnValue(of(null));
        // The year card fetches on its own; an error keeps it hidden in these tests.
        const yearReviewSpy = jasmine.createSpyObj('YearReviewService', ['getYears', 'getReview']);
        yearReviewSpy.getYears.and.returnValue(throwError(() => new Error('offline')));

        await TestBed.configureTestingModule({
            imports: [HttpClientTestingModule, RouterModule],
            declarations: [DashboardPageComponent, YearSoFarCardComponent],
            providers: [
                provideRouter([]),
                { provide: SteamApiService, useValue: steamApiSpy },
                { provide: UptimeKumaService, useValue: uptimeKumaSpy },
                { provide: ActivityService, useValue: activitySpy },
                { provide: YearReviewService, useValue: yearReviewSpy },
                { provide: ArtPaletteService, useValue: jasmine.createSpyObj('ArtPaletteService', ['getAccent']) }
            ]
        }).compileComponents();

        fixture = TestBed.createComponent(DashboardPageComponent);
        component = fixture.componentInstance;
        mockSteamApiService = TestBed.inject(SteamApiService) as jasmine.SpyObj<SteamApiService>;
        mockUptimeKumaService = TestBed.inject(UptimeKumaService) as jasmine.SpyObj<UptimeKumaService>;
        mockActivityService = TestBed.inject(ActivityService) as jasmine.SpyObj<ActivityService>;
    });

    it('should create', () => {
        expect(component).toBeTruthy();
    });

    describe('ngOnInit', () => {
        it('should load steam user profile data', () => {
            mockSteamApiService.getUserProfile.and.returnValue(of(mockProfile));
            
            component.ngOnInit();
            fixture.detectChanges();

            expect(mockSteamApiService.getUserProfile).toHaveBeenCalledWith();
            expect(component.profile).toBe(mockProfile);
        });

        it('should load the cross-platform activity feed', () => {
            mockActivityService.getActivity.and.returnValue(of(mockActivity));

            component.ngOnInit();
            fixture.detectChanges();

            expect(mockActivityService.getActivity).toHaveBeenCalled();
            expect(component.activityFeed).toBe(mockActivity);
            expect(component.isActivityLoading).toBe(false);
        });

        it('should handle activity feed errors gracefully', () => {
            mockActivityService.getActivity.and.returnValue(throwError(() => new Error('API Error')));

            component.ngOnInit();
            fixture.detectChanges();

            expect(component.activityFeed).toBeNull();
            expect(component.isActivityLoading).toBe(false);
        });

        it('should load steam owned game stats data', () => {
            mockSteamApiService.getOwnedGameStats.and.returnValue(of(mockOwnedGameStats));
            
            component.ngOnInit();
            fixture.detectChanges();

            expect(mockSteamApiService.getOwnedGameStats).toHaveBeenCalledWith();
            expect(component.ownedGameStats).toBe(mockOwnedGameStats);
        });

        it('should handle steam API errors gracefully', () => {
            mockSteamApiService.getOwnedGameStats.and.returnValue(throwError(() => new Error('API Error')));
            
            component.ngOnInit();
            fixture.detectChanges();

            expect(component.ownedGameStats).toBeNull();
        });

        it('should load uptime kuma status data', () => {
            mockUptimeKumaService.getStatus.and.returnValue(of(mockUptimeStatus));
            
            component.ngOnInit();
            fixture.detectChanges();

            expect(mockUptimeKumaService.getStatus).toHaveBeenCalled();
            expect(component.uptimeStatus).toBe(mockUptimeStatus);
            expect(component.isUptimeKumaLoading).toBe(false);
        });

        it('should handle uptime kuma API errors gracefully', () => {
            mockUptimeKumaService.getStatus.and.returnValue(throwError(() => new Error('API Error')));
            
            component.ngOnInit();
            fixture.detectChanges();

            expect(component.uptimeStatus).toBeNull();
            expect(component.isUptimeKumaLoading).toBe(false);
        });
    });

    describe('Quick links', () => {
        it('should render a Fluxer link in the same section as Discord and TeamSpeak', () => {
            mockSteamApiService.getUserProfile.and.returnValue(of(mockProfile));
            mockSteamApiService.getUserProfileDecoration.and.returnValue(
                of({ avatarBorder: 'https://example.com/border.png', profileBackground: 'https://example.com/bg.png' })
            );
            mockActivityService.getActivity.and.returnValue(of(mockActivity));
            mockSteamApiService.getOwnedGameStats.and.returnValue(of(mockOwnedGameStats));
            mockUptimeKumaService.getStatus.and.returnValue(of(mockUptimeStatus));

            component.ngOnInit();
            fixture.detectChanges();

            const quickLinkCards = fixture.nativeElement.querySelectorAll('.dashboard-card--links');
            const links: HTMLAnchorElement[] = Array.from(quickLinkCards[0].querySelectorAll('.action-list__row'));

            expect(links.map(link => link.textContent?.trim())).toEqual([
                jasmine.stringContaining('Discord'),
                jasmine.stringContaining('TeamSpeak 3'),
                jasmine.stringContaining('TeamSpeak 6'),
                jasmine.stringContaining('Fluxer')
            ]);

            const teamSpeak6Link = links[2];
            expect(teamSpeak6Link.getAttribute('href')).toBe('ts3server://ts6.citr0s.com?port=9988');
            expect(teamSpeak6Link.querySelector('.action-list__detail')?.textContent).toBe('ts6.citr0s.com');

            const teamSpeak3Icon = links[1].querySelector('img') as HTMLImageElement;
            const teamSpeak6Icon = teamSpeak6Link.querySelector('img') as HTMLImageElement;
            expect(teamSpeak3Icon.getAttribute('src')).toBe('assets/apps/teamspeak3.png');
            expect(teamSpeak6Icon.getAttribute('src')).toBe('assets/apps/teamspeak6.png');

            const fluxerLink = links[3];
            expect(fluxerLink.getAttribute('href')).toBe('https://chat.citr0s.com/');
            expect(fluxerLink.getAttribute('target')).toBe('_blank');
            expect(fluxerLink.getAttribute('rel')).toBe('noopener noreferrer');

            const fluxerIcon = fluxerLink.querySelector('img') as HTMLImageElement;
            expect(fluxerIcon.getAttribute('src')).toBe('assets/apps/fluxer.png');
        });
    });

    describe('Recent activity', () => {
        const renderDashboard = (feed: IActivityFeed = mockActivity): HTMLElement => {
            mockSteamApiService.getUserProfile.and.returnValue(of(mockProfile));
            mockSteamApiService.getUserProfileDecoration.and.returnValue(
                of({ avatarBorder: 'https://example.com/border.png', profileBackground: 'https://example.com/bg.png' })
            );
            mockActivityService.getActivity.and.returnValue(of(feed));

            component.ngOnInit();
            fixture.detectChanges();
            return fixture.nativeElement as HTMLElement;
        };

        it('should group recent games by platform, each with a link to its own page', () => {
            const groups = Array.from(renderDashboard().querySelectorAll('.activity-group'));

            expect(groups.map(group => group.querySelector('.activity-group__name')?.textContent?.trim())).toEqual(['Steam', 'PlayStation', 'Xbox']);
            const iconClasses = (group: Element) => Array.from(group.querySelector('.activity-group__icon')?.classList ?? []).sort().join(' ');
            expect(groups.map(iconClasses)).toEqual(['activity-group__icon fa-steam-symbol fab', 'activity-group__icon fa-playstation fab', 'activity-group__icon fa-xbox fab']);
            expect(groups.map(group => group.querySelector('.activity-group__link')?.getAttribute('href'))).toEqual(['/activity/steam', '/activity/psn', '/activity/xbox']);
            expect(groups.map(group => group.querySelectorAll('.activity-list__row').length)).toEqual([1, 1, 1]);
            expect(groups[0].querySelector('.activity-group__link')?.textContent).toContain('Details');

            const rows = Array.from(fixture.nativeElement.querySelectorAll('.activity-list__row')) as Element[];
            expect(rows[0].getAttribute('href')).toBe('https://store.steampowered.com/app/1');
            expect(rows[0].textContent).toContain('1h 0m in the last two weeks');
            expect(rows[0].textContent).toContain('1h 40m');
        });

        it('should leave the year in review to the sidebar card', () => {
            const page = renderDashboard();

            expect(page.querySelector('.profile-links [routerLink]')).toBeNull();
            expect(page.querySelector('.dashboard__sidebar')?.firstElementChild?.tagName).toBe('YEAR-SO-FAR-CARD');
        });

        it('should show each console profile as a badge in its platform colour', () => {
            const badges = Array.from(renderDashboard().querySelectorAll('.dashboard-hero__side .console-badge'));
            const text = (badge: Element, selector: string) => badge.querySelector(selector)?.textContent?.trim();

            expect(badges.map(badge => badge.classList.contains('console-badge--psn') || badge.classList.contains('console-badge--xbox'))).toEqual([true, true]);
            expect(badges.map(badge => text(badge, '.console-badge__name'))).toEqual(['Citr0s_PS', 'Citr0s']);
            expect(badges[0].getAttribute('href')).toBe('https://profile.playstation.com/Citr0s_PS');
            expect(badges[0].querySelector('img')?.getAttribute('src')).toBe('https://psn-rsc.prod.dl.playstation.net/avatar.png');
            expect(badges[0].querySelector('.presence-dot--offline')).not.toBeNull();
            expect(text(badges[0], '.console-badge__state')).toBe('Offline · last online Dec 18, 17:40');
            expect(badges[1].querySelector('img')).toBeNull();
            expect(badges[1].querySelector('.console-badge__avatar .fa-xbox')).not.toBeNull();
            expect(badges[1].querySelector('.presence-dot--unknown')).not.toBeNull();
            expect(text(badges[1], '.console-badge__state')).toBe('Status unknown');
        });

        it('should show the current game on an online console badge', () => {
            const feed: IActivityFeed = {
                entries: [],
                platforms: [{
                    platform: 'psn',
                    lastUpdatedAt: new Date(),
                    isStale: false,
                    profile: {
                        name: 'Citr0s_PS',
                        url: 'https://profile.playstation.com/Citr0s_PS',
                        avatarUrl: null,
                        status: 'online',
                        currentGame: 'Horizon Forbidden West',
                        lastOnline: new Date(2026, 11, 20, 11, 55)
                    },
                    library: null
                }]
            };

            const badge = renderDashboard(feed).querySelector('.dashboard-hero__side .console-badge--psn') as HTMLElement;

            expect(badge.querySelector('.presence-dot--online')).not.toBeNull();
            expect(badge.querySelector('.console-badge__state')?.textContent?.trim()).toBe('Playing Horizon Forbidden West');
            expect(badge.getAttribute('aria-label')).toBe('PlayStation profile: Citr0s_PS, Playing Horizon Forbidden West');
        });

        it('should show Nintendo as playing while its latest poll recorded new minutes', () => {
            const feed: IActivityFeed = {
                entries: [],
                platforms: [{
                    platform: 'nintendo',
                    lastUpdatedAt: new Date(),
                    isStale: false,
                    profile: {
                        name: 'Citr0s',
                        url: '',
                        avatarUrl: null,
                        status: 'online',
                        currentGame: 'Zelda',
                        lastOnline: new Date(2026, 11, 21, 7, 41)
                    },
                    library: null
                }]
            };

            const badge = renderDashboard(feed).querySelector('.dashboard-hero__side .console-badge--nintendo') as HTMLElement;

            expect(badge.querySelector('.presence-dot--online')).not.toBeNull();
            expect(badge.querySelector('.console-badge__state')?.textContent?.trim()).toBe('Playing Zelda');
            expect(badge.getAttribute('aria-label')).toBe('Nintendo: Citr0s, Playing Zelda');
        });

        it('should link the Steam, PlayStation and Xbox profiles in the header', () => {
            const links = Array.from(renderDashboard().querySelectorAll('.profile-links .profile-links__link[target="_blank"]'));

            // The arrow asks for text presentation (U+FE0E), so it draws like the quick links' arrow, not as an emoji.
            expect(links.map(link => link.textContent?.trim())).toEqual([
                'View Steam profile ↗\uFE0E',
                'View PlayStation profile ↗\uFE0E',
                'View Xbox profile ↗\uFE0E'
            ]);
            expect(links.every(link => link.querySelector('.profile-links__arrow[aria-hidden="true"]'))).toBeTrue();
            expect(links[1].getAttribute('href')).toBe('https://profile.playstation.com/Citr0s_PS');
            expect(links[2].getAttribute('href')).toBe('https://www.xbox.com/en-US/play/user/Citr0s');
            expect(links[2].querySelector('i')?.classList).toContain('fa-xbox');
            expect(links[2].querySelector('i')?.classList).toContain('fab');
        });

        it('should show Nintendo as a group and a badge saying when a game was last played', () => {
            const nintendoEntry: IActivityEntry = {
                platform: 'nintendo',
                titleId: '0400486024DEC000',
                title: 'Ocarina of Time',
                imageUrls: ['https://atum-img-lp1.cdn.nintendo.net/i/c/zelda_512'],
                storeUrl: 'https://ec.nintendo.com/apps/0400486024dec000/GB',
                lastPlayed: new Date(2026, 11, 21, 7, 41),
                recentMinutes: 5,
                lifetimeMinutes: 65,
                recentIsPartial: false,
                lifetimeIsTracked: true
            };
            const feed: IActivityFeed = {
                entries: [...mockActivity.entries, nintendoEntry],
                platforms: [...mockActivity.platforms, {
                    platform: 'nintendo',
                    lastUpdatedAt: new Date(),
                    isStale: false,
                    profile: {name: 'Citr0s', url: '', avatarUrl: 'https://storage.example/citr0s.jpg', status: null, currentGame: null, lastOnline: new Date(2026, 11, 21, 7, 41)},
                    library: {
                        playedCount: 2,
                        recentlyActiveCount: 1,
                        totalPlaytimeMinutes: 95,
                        gamerscore: null,
                        achievementsUnlocked: null,
                        trophyLevel: null,
                        trophies: null,
                        trackedSince: '2026-12-21',
                        daysPlayed: 1
                    }
                }]
            };
            const page = renderDashboard(feed);

            const groups = Array.from(page.querySelectorAll('.activity-group'));
            expect(groups.map(group => group.querySelector('.activity-group__name')?.textContent?.trim())).toEqual(['Steam', 'PlayStation', 'Xbox', 'Nintendo']);
            expect(groups[3].querySelector('.activity-group__link')?.getAttribute('href')).toBe('/activity/nintendo');
            expect(groups[3].textContent).toContain('5m in the last two weeks');
            // Font Awesome has no Nintendo icon, so the Switch logo stands in for it in the group and the badge.
            expect(groups[3].querySelector('.icon-nintendo-switch')).not.toBeNull();
            expect(page.querySelector('.console-badge--nintendo .console-badge__platform')?.classList).toContain('icon-nintendo-switch');
            // Nintendo has no lifetime figure: the total is what the dashboard recorded, and says so.
            const total = groups[3].querySelector('.activity-list__total') as HTMLElement;
            expect(total.textContent?.replace(/\s+/g, ' ').trim()).toBe('1h 5mtracked');
            expect(page.querySelector('.dashboard-card--activity .card-heading__count')?.textContent?.trim()).toBe('4 games');

            const badge = page.querySelector('.dashboard-hero__side .console-badge--nintendo') as HTMLElement;
            expect(badge.getAttribute('href')).toBe('/activity/nintendo');
            expect(badge.getAttribute('target')).toBeNull();
            expect(badge.querySelector('img')?.getAttribute('src')).toBe('https://storage.example/citr0s.jpg');
            expect(badge.querySelector('.presence-dot--unknown')).not.toBeNull();
            expect(badge.querySelector('.console-badge__state')?.textContent?.trim()).toBe('Last played Dec 21, 07:41');

            const profileLinks = Array.from(page.querySelectorAll('.profile-links .profile-links__link')).map(link => link.textContent ?? '');
            expect(profileLinks.some(link => link.includes('Nintendo'))).toBeFalse();

            // Nintendo shares no library figures, so its card sums up what the dashboard recorded.
            const card = page.querySelector('.dashboard-card--library.dashboard-card--nintendo') as HTMLElement;
            const tiles = Array.from(card.querySelectorAll('.library-stats__tile')).map(tile => `${tile.querySelector('.library-stats__value')?.textContent?.trim()} ${tile.querySelector('.library-stats__label')?.textContent?.trim()}`);
            expect(tiles).toEqual(['2 Played', '1 Active recently', '1h 35m Tracked playtime', '1 Day played']);
            expect(card.querySelector('.card-heading__eyebrow')?.textContent?.trim()).toBe('Nintendo library');
            expect(card.querySelector('.library-logo')?.classList).toContain('icon-nintendo-switch');
            expect(page.querySelector('.dashboard-card--library.dashboard-card--psn i.library-logo')).not.toBeNull();
            expect(card.querySelector('.library-note')?.textContent?.trim()).toBe('Recorded by this dashboard since Dec 21, 2026. Nintendo shares no library or lifetime figures.');
            expect(page.querySelector('.dashboard-card--library.dashboard-card--psn .library-note')).toBeNull();
        });

        it('should show a collection snapshot for each console library', () => {
            const cards = Array.from(renderDashboard().querySelectorAll('.dashboard-card--library')).slice(1);
            const tiles = (card: Element) => Array.from(card.querySelectorAll('.library-stats__tile'))
                .map(tile => `${tile.querySelector('strong')?.textContent?.trim()} ${tile.querySelector('small')?.textContent?.trim()}`);

            expect(cards.map(card => card.querySelector('.eyebrow')?.textContent?.trim())).toEqual(['PlayStation library', 'Xbox library']);
            expect(tiles(cards[0])).toEqual(['218 Played', '3 Active recently', '100h Total playtime', '294 Trophy level']);
            expect(cards[0].querySelector('.trophy-counts')?.textContent).toContain('2,157 bronze');
            expect(tiles(cards[1])).toEqual(['334 Played', '2 Active recently', '33,176 Gamerscore', '2,012 Achievements']);
            expect(cards[1].querySelector('.trophy-counts')).toBeNull();
            expect(cards[1].querySelector('.card-heading__count')?.textContent?.trim()).toBe('334 played');
            expect(cards.map(card => card.querySelector('.dashboard-card__note'))).toEqual([null, null]);
        });

        it('should mark each library card with its platform and logo', () => {
            const cards = Array.from(renderDashboard().querySelectorAll('.dashboard-card--library'));

            expect(cards.map(card => ['steam', 'psn', 'xbox'].find(platform => card.classList.contains(`dashboard-card--${platform}`))))
                .toEqual(['steam', 'psn', 'xbox']);
            expect(cards.map(card => Array.from(card.querySelector('.library-logo')!.classList).sort()))
                .toEqual([['fa-steam', 'fab', 'library-logo'], ['fa-playstation', 'fab', 'library-logo'], ['fa-xbox', 'fab', 'library-logo']]);
            expect(cards.every(card => card.querySelector('.library-logo')?.getAttribute('aria-hidden') === 'true')).toBeTrue();
        });

        it('should order the Steam library like the console libraries', () => {
            mockSteamApiService.getOwnedGameStats.and.returnValue(of(mockOwnedGameStats));
            const steamCard = renderDashboard().querySelector('.dashboard-card--library') as HTMLElement;
            const labels = Array.from(steamCard.querySelectorAll('.library-stats__label')).map(label => label.textContent?.trim());

            expect(labels).toEqual(['Played', 'Active recently', 'Total owned', 'Never played']);
        });

        it('should show last played instead of playtime when minutes are unknown', () => {
            const xboxRow = renderDashboard().querySelectorAll('.activity-list__row')[2];

            expect(xboxRow.textContent).toContain('Last played Dec 18, 2026');
            expect(xboxRow.querySelector('.activity-list__total')).toBeNull();
            expect(xboxRow.hasAttribute('href')).toBe(false);
            expect(xboxRow.querySelector('img')).toBeNull();
            expect(xboxRow.querySelector('.activity-list__cover-placeholder .fas.fa-gamepad')).not.toBeNull();
        });

        it('should show each platform\'s newest three games and link to the rest', () => {
            const steamGames: IActivityEntry[] = [1, 2, 3, 4, 5].map(index => ({ ...steamEntry, titleId: `s${index}`, title: `Steam ${index}` }));
            const steamGroup = renderDashboard({ ...mockActivity, entries: [...steamGames, xboxEntry] }).querySelector('.activity-group--steam') as HTMLElement;

            expect(Array.from(steamGroup.querySelectorAll('.activity-list__title')).map(title => title.textContent)).toEqual(['Steam 1', 'Steam 2', 'Steam 3']);
            expect(steamGroup.querySelector('.activity-group__link')?.textContent).toContain('See all 5');
            expect((fixture.nativeElement as HTMLElement).querySelector('.activity-group--psn')).toBeNull();
            expect(component.getActivityGameCount()).toBe(4);
            expect((fixture.nativeElement as HTMLElement).querySelector('.dashboard-card--activity .card-heading__count')?.textContent).toContain('4 games');
        });

        it('should show when a game was last played once it has no playtime in the last two weeks', () => {
            const row = renderDashboard({ ...mockActivity, entries: [{ ...steamEntry, recentMinutes: 0 }] }).querySelector('.activity-list__row') as HTMLElement;

            expect(row.textContent).toContain('Last played Dec 19, 2026');
            expect(row.textContent).not.toContain('in the last two weeks');
        });

        it('should label recent playtime as the last two weeks even when tracking is newer', () => {
            const psnRow = renderDashboard().querySelectorAll('.activity-list__row')[1];

            expect(psnRow.textContent).toContain('2h 0m in the last two weeks');
            expect(renderDashboard().textContent).not.toContain('since tracking began');
        });

        it('should render the page while the activity feed is unavailable', () => {
            mockSteamApiService.getUserProfile.and.returnValue(of(mockProfile));
            mockSteamApiService.getUserProfileDecoration.and.returnValue(
                of({ avatarBorder: 'https://example.com/border.png', profileBackground: 'https://example.com/bg.png' })
            );
            mockActivityService.getActivity.and.returnValue(throwError(() => new Error('API Error')));

            component.ngOnInit();
            fixture.detectChanges();

            const element = fixture.nativeElement as HTMLElement;
            expect(element.querySelector('.dashboard')).not.toBeNull();
            expect(element.querySelector('.dashboard-card--activity .dashboard-card__message')?.textContent).toContain('No recent activity is available.');
        });

        it('should fall back through the cover candidates and then to the gamepad icon', () => {
            const firstRow = (): Element => (fixture.nativeElement as HTMLElement).querySelectorAll('.activity-list__row')[0];
            renderDashboard();
            const image = firstRow().querySelector('img') as HTMLImageElement;
            expect(image.getAttribute('src')).toBe('https://example.com/game-1.png');

            image.dispatchEvent(new Event('error'));
            fixture.detectChanges();
            expect(image.getAttribute('src')).toBe('https://example.com/game-1-header.jpg');
            expect(firstRow().querySelector('.activity-list__cover-placeholder')).toBeNull();

            image.dispatchEvent(new Event('error'));
            fixture.detectChanges();
            expect(firstRow().querySelector('img')).toBeNull();
            expect(firstRow().querySelector('.activity-list__cover-placeholder .fas.fa-gamepad')).not.toBeNull();
        });
    });

    describe('Steam Status Helper Methods', () => {
        it('should return the correct status class when profile exists', () => {
            component.profile = mockProfile;
            
            const result = component.getSteamStatusClass();
            expect(result).toBe('online');
        });

        it('should return offline when profile is null', () => {
            component.profile = null;
            
            const result = component.getSteamStatusClass();
            expect(result).toBe('offline');
        });

        it('should return the correct status label when profile exists', () => {
            component.profile = mockProfile;
            
            const result = component.getSteamStatusLabel();
            expect(result).toBe('Online');
        });

        it('should return offline when profile is null', () => {
            component.profile = null;
            
            const result = component.getSteamStatusLabel();
            expect(result).toBe('Offline');
        });

        it('should return in-game status when profile is playing a game', () => {
            component.profile = { ...mockProfile, gameId: 730, gameExtraInfo: 'Counter-Strike 2' };

            expect(component.isPlayingGame()).toBeTrue();
            expect(component.getSteamStatusLabel()).toBe('In-Game');
            expect(component.getSteamStatusClass()).toBe('in-game');
        });

        it('should not treat an offline profile as playing a game', () => {
            component.profile = { ...mockProfile, status: 0, gameId: 730, gameExtraInfo: 'Counter-Strike 2' };

            expect(component.isPlayingGame()).toBeFalse();
            expect(component.getSteamStatusLabel()).toBe('Offline');
        });

        it('should render the current game name next to the in-game status', () => {
            mockSteamApiService.getUserProfile.and.returnValue(of({ ...mockProfile, gameId: 730, gameExtraInfo: 'Counter-Strike 2' }));
            mockSteamApiService.getUserProfileDecoration.and.returnValue(
                of({ avatarBorder: 'https://example.com/border.png', profileBackground: 'https://example.com/bg.png' })
            );
            mockActivityService.getActivity.and.returnValue(of(mockActivity));
            mockSteamApiService.getOwnedGameStats.and.returnValue(of(mockOwnedGameStats));
            mockUptimeKumaService.getStatus.and.returnValue(of(mockUptimeStatus));

            component.ngOnInit();
            fixture.detectChanges();

            const stateText = fixture.nativeElement.querySelector('.profile__state').textContent;
            expect(stateText).toContain('In-Game');
            expect(stateText).toContain('Playing Counter-Strike 2');
        });
    });

    describe('Uptime Status Helper Methods', () => {
        it('should correctly group monitors by name', () => {
            component.uptimeStatus = mockUptimeStatus;
            
            const groups = component.getUptimeGroups();
            expect(groups).toEqual(['Game Servers', 'Web Servers']);
        });

        it('should return empty array when there are no monitors', () => {
            component.uptimeStatus = { retrievedAt: new Date().toISOString(), monitors: [] };
            
            const groups = component.getUptimeGroups();
            expect(groups).toEqual([]);
        });

        it('should filter monitors by group name', () => {
            component.uptimeStatus = mockUptimeStatus;
            
            const gameMonitors = component.getMonitors('Game Servers');
            expect(gameMonitors.length).toBe(1);
            expect(gameMonitors[0].name).toBe('Server 1');
        });

        it('should return empty array when no monitors match group', () => {
            component.uptimeStatus = mockUptimeStatus;
            
            const result = component.getMonitors('Non Existent Group');
            expect(result).toEqual([]);
        });

        it('should calculate online monitor count correctly', () => {
            component.uptimeStatus = mockUptimeStatus;
            
            const count = component.getOnlineMonitorCount();
            expect(count).toBe(1);
        });

        it('should return zero when there are no monitors', () => {
            component.uptimeStatus = { retrievedAt: new Date().toISOString(), monitors: [] };
            
            const count = component.getOnlineMonitorCount();
            expect(count).toBe(0);
        });

        it('should return correct status class for different monitor statuses', () => {
            const onlineMonitor: IUptimeKumaMonitor = { id: 1, name: 'Test', groupName: 'Test', isUp: true, uptime24Hours: 0.95, history: [] };
            const offlineMonitor: IUptimeKumaMonitor = { id: 1, name: 'Test', groupName: 'Test', isUp: false, uptime24Hours: 0.95, history: [] };
            const unknownMonitor: IUptimeKumaMonitor = { id: 1, name: 'Test', groupName: 'Test', isUp: null, uptime24Hours: 0.95, history: [] };

            expect(component.getMonitorStatusClass(onlineMonitor)).toBe('online');
            expect(component.getMonitorStatusClass(offlineMonitor)).toBe('offline');
            expect(component.getMonitorStatusClass(unknownMonitor)).toBe('unknown');
        });

        it('should return correct status label for different monitor statuses', () => {
            const onlineMonitor: IUptimeKumaMonitor = { id: 1, name: 'Test', groupName: 'Test', isUp: true, uptime24Hours: 0.95, history: [] };
            const offlineMonitor: IUptimeKumaMonitor = { id: 1, name: 'Test', groupName: 'Test', isUp: false, uptime24Hours: 0.95, history: [] };
            const unknownMonitor: IUptimeKumaMonitor = { id: 1, name: 'Test', groupName: 'Test', isUp: null, uptime24Hours: 0.95, history: [] };

            expect(component.getMonitorStatusLabel(onlineMonitor)).toBe('Online');
            expect(component.getMonitorStatusLabel(offlineMonitor)).toBe('Offline');
            expect(component.getMonitorStatusLabel(unknownMonitor)).toBe('Unknown');
        });
    });

    describe('Server status history', () => {
        const heartbeat = (minute: number) => ({ status: 1, time: new Date(Date.UTC(2026, 11, 21, 12, minute)).toISOString(), ping: 20, message: '' });
        const monitorWith = (count: number): IUptimeKumaMonitor => ({
            id: 1, name: 'Test', groupName: 'Test', isUp: true, uptime24Hours: 1,
            history: Array.from({ length: count }, (_, index) => heartbeat(index))
        });

        it('should fit as many 5px bars with 2px gaps as the width allows', () => {
            expect(component.countHistorySlots(473)).toBe(67);
            expect(component.countHistorySlots(5)).toBe(1);
            expect(component.countHistorySlots(4)).toBe(0);
            expect(component.countHistorySlots(0)).toBe(0);
        });

        it('should snap bars and gaps to whole screen pixels at 125% scaling', () => {
            const size = component.getHistoryBarSize(1.25, 870.2);

            // 5px is 6.25 screen pixels, rounded to 6; 2px is 2.5, rounded to 3; 18px is 22.5, rounded to 23.
            expect(size.width * 1.25).toBeCloseTo(6, 6);
            expect(size.gap * 1.25).toBeCloseTo(3, 6);
            expect(size.height * 1.25).toBeCloseTo(23, 6);
            // The right edge is at 1087.75 screen pixels, so it moves in by 0.75 of one.
            expect(size.nudge * 1.25).toBeCloseTo(0.75, 6);
        });

        it('should keep the designed sizes on a 1x or 2x screen', () => {
            expect(component.getHistoryBarSize(1, 870)).toEqual({ width: 5, gap: 2, height: 18, nudge: 0 });
            expect(component.getHistoryBarSize(2, 870.5)).toEqual({ width: 5, gap: 2, height: 18, nudge: 0 });
            expect(component.getHistoryBarSize(1, 870.25).nudge).toBeCloseTo(0.25, 6);
        });

        it('should count slots with the snapped sizes', () => {
            const size = component.getHistoryBarSize(1.25, 870);

            // Each slot is 9 screen pixels (6 + 3), so 591.25 screen pixels hold 66, the last without its gap.
            expect(component.countHistorySlots(473, size)).toBe(66);
        });

        it('should show the newest checks that fit, with the latest last', () => {
            component.historySlots.set(4);

            const slots = component.getHistorySlots(monitorWith(10));

            expect(slots.map(slot => slot?.time)).toEqual([
                '2026-12-21T12:06:00.000Z', '2026-12-21T12:07:00.000Z', '2026-12-21T12:08:00.000Z', '2026-12-21T12:09:00.000Z'
            ]);
        });

        it('should pad a short history on the left so the bars line up', () => {
            component.historySlots.set(5);

            const slots = component.getHistorySlots(monitorWith(2));

            expect(slots.length).toBe(5);
            expect(slots.slice(0, 3)).toEqual([null, null, null]);
            expect(slots[4]?.time).toBe('2026-12-21T12:01:00.000Z');
        });

        it('should show the whole history until the track has been measured', () => {
            component.historySlots.set(0);

            expect(component.getHistorySlots(monitorWith(3)).length).toBe(3);
        });

        it('should draw only the bars that fit inside the row', async () => {
            mockSteamApiService.getUserProfile.and.returnValue(of(mockProfile));
            mockSteamApiService.getUserProfileDecoration.and.returnValue(
                of({ avatarBorder: 'https://example.com/border.png', profileBackground: 'https://example.com/bg.png' })
            );
            mockActivityService.getActivity.and.returnValue(of(mockActivity));
            mockSteamApiService.getOwnedGameStats.and.returnValue(of(mockOwnedGameStats));
            mockUptimeKumaService.getStatus.and.returnValue(of({
                retrievedAt: new Date().toISOString(),
                monitors: [monitorWith(120), monitorWith(3)]
            }));

            component.ngOnInit();
            fixture.detectChanges();
            await new Promise(resolve => setTimeout(resolve, 50));
            fixture.detectChanges();

            const tracks: HTMLElement[] = Array.from(fixture.nativeElement.querySelectorAll('.server-row__history'));
            expect(tracks.length).toBe(2);

            for (const track of tracks) {
                const bars = track.querySelectorAll('.history-bar');
                expect(bars.length).toBe(component.historySlots());
                expect(track.scrollWidth).toBeLessThanOrEqual(track.clientWidth);
            }

            expect(component.historySlots()).toBeGreaterThan(0);
            expect(tracks[1].querySelectorAll('.history-bar--empty').length).toBe(component.historySlots() - 3);

            // Every bar starts and ends on a whole screen pixel, so they all draw the same width.
            const ratio = window.devicePixelRatio || 1;
            const bars: HTMLElement[] = Array.from(tracks[0].querySelectorAll('.history-bar'));
            const widths = new Set(bars.map(bar => Math.round(bar.getBoundingClientRect().width * ratio)));
            expect(widths.size).toBe(1);

            for (const bar of bars) {
                const box = bar.getBoundingClientRect();
                expect(Math.abs(box.left * ratio - Math.round(box.left * ratio))).toBeLessThan(0.02);
                expect(Math.abs(box.right * ratio - Math.round(box.right * ratio))).toBeLessThan(0.02);
            }
        });
    });

    describe('Console status', () => {
        const profile = { name: 'n', url: 'u', avatarUrl: null, currentGame: null };

        it('should say online, away, or when it was last online', () => {
            const lastOnline = new Date(2026, 10, 17, 19, 19);

            expect(component.getConsoleStatusLabel({ ...profile, status: 'online', lastOnline })).toBe('Online');
            expect(component.getConsoleStatusLabel({ ...profile, status: 'online', currentGame: 'Halo Infinite', lastOnline })).toBe('Playing Halo Infinite');
            expect(component.getConsoleStatusLabel({ ...profile, status: 'online', currentGame: 'Zelda', lastOnline }, 'nintendo')).toBe('Playing Zelda');
            expect(component.getConsoleStatusLabel({ ...profile, status: null, lastOnline }, 'nintendo')).toBe('Last played Nov 17, 19:19');
            expect(component.getConsoleStatusLabel({ ...profile, status: 'away', currentGame: 'Halo Infinite', lastOnline })).toBe('Away');
            expect(component.getConsoleStatusLabel({ ...profile, status: 'offline', currentGame: 'Halo Infinite', lastOnline })).toBe('Offline · last online Nov 17, 19:19');
            expect(component.getConsoleStatusLabel({ ...profile, status: 'offline', lastOnline: null })).toBe('Offline');
            expect(component.getConsoleStatusLabel({ ...profile, status: null, lastOnline })).toBe('Last online Nov 17, 19:19');
            expect(component.getConsoleStatusLabel({ ...profile, status: null, lastOnline: null })).toBe('Status unknown');
        });
    });

    describe('Display Formatting Methods', () => {
        it('should total recent playtime across platforms, skipping unknown minutes', () => {
            component.activityFeed = mockActivity;
            
            const result = component.getRecentPlaytime();
            expect(result).toBe('3h 0m');
            expect(component.getRecentPlaytimeCaption()).toBe('across tracked games');
        });

        it('should return zero time when no activity data', () => {
            component.activityFeed = null;
            
            const result = component.getRecentPlaytime();
            expect(result).toBe('0h 0m');
        });

        it('should correctly format uptime percentage', () => {
            const result = component.displayUptime(0.95);
            expect(result).toBe('95.00%');
        });

        it('should display time from minutes correctly', () => {
            const result = component.displayTimeFrom(75);
            expect(result).toBe('1h 15m');
        });

        it('should handle zero minutes correctly', () => {
            const result = component.displayTimeFrom(0);
            expect(result).toBe('0h 0m');
        });
    });

    describe('copyServerAddress', () => {
        let originalWriteText: typeof navigator.clipboard.writeText;

        beforeEach(() => {
            originalWriteText = navigator.clipboard.writeText as typeof navigator.clipboard.writeText;
        });

        afterEach(() => {
            Object.defineProperty(navigator, 'clipboard', { value: { writeText: originalWriteText }, configurable: true });
        });

        it('should copy server address to clipboard successfully', async () => {
            const mockWriteText = jasmine.createSpy().and.returnValue(Promise.resolve());
            Object.defineProperty(navigator, 'clipboard', { value: { writeText: mockWriteText }, configurable: true });

            await component.copyServerAddress();
            
            expect(mockWriteText).toHaveBeenCalledWith('server.citr0s.com');
            expect(component.serverAddressCopied).toBe(true);
        });
    });
});
