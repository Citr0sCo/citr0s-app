import {formatPlaytime} from './format-playtime';

describe('formatPlaytime', () => {
    it('should show minutes under an hour, one decimal under ten hours, then whole hours', () => {
        expect(formatPlaytime(10)).toBe('10m');
        expect(formatPlaytime(251)).toBe('4.2h');
        expect(formatPlaytime(450)).toBe('7.5h');
        expect(formatPlaytime(74040)).toBe('1,234h');
    });
});
