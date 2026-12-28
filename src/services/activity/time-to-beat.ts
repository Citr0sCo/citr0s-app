import {formatPlaytime} from "../year-review/format-playtime";
import {ITimeToBeat} from "./types/activity-feed.type";

/** The time to beat a playtime is compared with, and which one it is. */
export interface ITimeToBeatTarget {
    label: string;
    minutes: number;
}

/** The time to compare playtime with: the main story, else the game with extras, else everything. */
export function getTimeToBeatTarget(times: ITimeToBeat | null, playedMinutes: number | null): ITimeToBeatTarget | null {
    if (!times || playedMinutes === null)
        return null;
    if (times.mainMinutes)
        return {label: 'Main story', minutes: times.mainMinutes};
    if (times.extrasMinutes)
        return {label: 'With extras', minutes: times.extrasMinutes};
    return times.completionistMinutes ? {label: 'Completionist', minutes: times.completionistMinutes} : null;
}

/** Every time IGDB has, and how many players they come from. */
export function describeTimeToBeat(times: ITimeToBeat): string {
    const parts = [
        times.mainMinutes ? `Main story ${formatPlaytime(times.mainMinutes)}` : null,
        times.extrasMinutes ? `with extras ${formatPlaytime(times.extrasMinutes)}` : null,
        times.completionistMinutes ? `completionist ${formatPlaytime(times.completionistMinutes)}` : null
    ].filter((part): part is string => part !== null);
    const players = times.submissions > 0 ? ` · ${times.submissions.toLocaleString('en-GB')} IGDB ${times.submissions === 1 ? 'player' : 'players'}` : '';
    return parts.join(' · ').replace(/^./, (first) => first.toUpperCase()) + players;
}

/** Both sides of the comparison, as one sentence for screen readers. */
export function summariseTimeToBeat(playedMinutes: number, target: ITimeToBeatTarget, isTracked: boolean): string {
    const since = isTracked ? ' since tracking began' : '';
    return `Time to beat, ${target.label.toLowerCase()}: you have played ${formatPlaytime(playedMinutes)}${since}, players take ${formatPlaytime(target.minutes)}`;
}
