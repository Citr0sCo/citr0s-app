const NUMBER_FORMAT = new Intl.NumberFormat('en-GB');

/**
 * Playtime as the year in review shows it: minutes under an hour, hours to one decimal under ten
 * hours, whole hours from there. Shared, so the dashboard's year card says the same as the page.
 */
export function formatPlaytime(minutes: number): string {
    if (minutes < 60)
        return `${Math.round(minutes)}m`;
    const hours = minutes / 60;
    return hours < 10 ? `${Math.round(hours * 10) / 10}h` : `${NUMBER_FORMAT.format(Math.round(hours))}h`;
}
