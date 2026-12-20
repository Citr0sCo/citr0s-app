import {ArtPaletteService, FALLBACK_ART_COLOUR, proxiedImageUrl} from "./art-palette.service";

function pixels(...colours: [number, number, number, number][]): Uint8ClampedArray {
    return new Uint8ClampedArray(colours.flatMap((colour) => colour));
}

function repeat(count: number, colour: [number, number, number, number]): [number, number, number, number][] {
    return Array.from({length: count}, () => colour);
}

describe('ArtPaletteService', () => {
    it('picks the dominant vivid hue and lifts it to a readable lightness', () => {
        const accent = ArtPaletteService.accentOf(pixels(...repeat(40, [200, 30, 30, 255]), ...repeat(10, [30, 30, 200, 255])));

        expect(accent).toMatch(/^hsl\(0, \d+%, 68%\)$/);
    });

    it('ignores grey, black, white and transparent pixels', () => {
        const accent = ArtPaletteService.accentOf(pixels(
            ...repeat(200, [128, 128, 128, 255]),
            ...repeat(200, [0, 0, 0, 255]),
            ...repeat(200, [255, 255, 255, 255]),
            ...repeat(200, [255, 0, 0, 0]),
            ...repeat(20, [20, 160, 60, 255])
        ));

        expect(accent).toMatch(/^hsl\(13\d, /);
    });

    it('averages hues either side of red as red', () => {
        // Hues of about 355° and 5°.
        const accent = ArtPaletteService.accentOf(pixels(...repeat(20, [200, 30, 45, 255]), ...repeat(20, [200, 45, 30, 255])));
        const hue = Number(/hsl\((\d+)/.exec(accent)![1]);

        expect(hue < 10 || hue > 350).toBeTrue();
    });

    it('falls back to the brand colour for colourless art', () => {
        expect(ArtPaletteService.accentOf(pixels(...repeat(100, [90, 90, 90, 255])))).toBe(FALLBACK_ART_COLOUR);
        expect(ArtPaletteService.accentOf(new Uint8ClampedArray(0))).toBe(FALLBACK_ART_COLOUR);
    });

    it('resolves missing art to the brand colour without loading anything', async () => {
        expect(await new ArtPaletteService().getAccent(null)).toBe(FALLBACK_ART_COLOUR);
    });

    it('routes artwork through the image passthrough', () => {
        expect(proxiedImageUrl('https://image.api.playstation.com/a b.png')).toContain('/api/images?url=https%3A%2F%2Fimage.api.playstation.com%2Fa%20b.png');
    });
});
