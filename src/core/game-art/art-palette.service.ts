import {Injectable} from "@angular/core";
import {environment} from "../../environments/environment";

/** Brand purple, for art that is missing, fails to load or has no colour (greyscale, black). */
export const FALLBACK_ART_COLOUR: string = '#b697ff';

/**
 * The image through the API's passthrough (/api/images). PlayStation and Xbox images are served
 * without CORS headers, so the browser only lets a canvas read their pixels from the same origin.
 */
export function proxiedImageUrl(url: string): string {
    return `${environment.apiBaseUrl}/api/images?url=${encodeURIComponent(url)}`;
}

/** Sample size: big enough to find the dominant colour, small enough to read in a blink. */
const SAMPLE_SIZE = 32;
const HUE_BUCKETS = 18;

/**
 * Picks the most vivid colour of a game's artwork, to tint the parts of the page around it.
 * Each result is lifted to a lightness that reads on the dark surfaces. Results are cached per URL.
 */
@Injectable({providedIn: 'root'})
export class ArtPaletteService {

    private readonly _cache: Map<string, Promise<string>> = new Map();

    /** The art's accent colour as an hsl() string; the brand colour when it cannot be read. */
    public getAccent(url: string | null): Promise<string> {
        if (!url)
            return Promise.resolve(FALLBACK_ART_COLOUR);

        let accent = this._cache.get(url);
        if (!accent) {
            accent = this.readAccent(url).catch(() => FALLBACK_ART_COLOUR);
            this._cache.set(url, accent);
        }

        return accent;
    }

    private readAccent(url: string): Promise<string> {
        return new Promise((resolve, reject) => {
            const image = this.createImage();
            image.crossOrigin = 'anonymous';
            image.decoding = 'async';
            image.onload = () => {
                try {
                    resolve(ArtPaletteService.accentOf(ArtPaletteService.sample(image)));
                } catch (error) {
                    reject(error);
                }
            };
            image.onerror = () => reject(new Error('The artwork could not be loaded.'));
            image.src = proxiedImageUrl(url);
        });
    }

    /** Separate so that tests can answer the passthrough request locally. */
    protected createImage(): HTMLImageElement {
        return new Image();
    }

    private static sample(image: HTMLImageElement): Uint8ClampedArray {
        const canvas = document.createElement('canvas');
        canvas.width = SAMPLE_SIZE;
        canvas.height = SAMPLE_SIZE;
        const context = canvas.getContext('2d', {willReadFrequently: true});
        if (!context)
            throw new Error('Canvas is not available.');

        context.drawImage(image, 0, 0, SAMPLE_SIZE, SAMPLE_SIZE);
        return context.getImageData(0, 0, SAMPLE_SIZE, SAMPLE_SIZE).data;
    }

    /**
     * Groups the pixels by hue, weighting each by how saturated it is, and returns the heaviest
     * group's average hue and saturation. Near-grey, near-black and near-white pixels are ignored.
     */
    public static accentOf(pixels: Uint8ClampedArray): string {
        const buckets = Array.from({length: HUE_BUCKETS}, () => ({weight: 0, x: 0, y: 0, saturation: 0}));

        for (let i = 0; i + 3 < pixels.length; i += 4) {
            if (pixels[i + 3] < 128)
                continue;

            const [hue, saturation, lightness] = ArtPaletteService.toHsl(pixels[i], pixels[i + 1], pixels[i + 2]);
            if (saturation < 0.2 || lightness < 0.12 || lightness > 0.92)
                continue;

            // Mid lightness carries the colour best; very dark or pale pixels count for less.
            const weight = saturation * (1 - Math.abs(lightness - 0.5) * 1.4);
            // Buckets are centred on 0°, 20°, 40°…, so reds either side of 0° share one.
            const width = 360 / HUE_BUCKETS;
            const bucket = buckets[Math.floor(((hue + width / 2) % 360) / width) % HUE_BUCKETS];
            bucket.weight += weight;
            // Hues are averaged as angles, so 350° and 10° average to red, not cyan.
            bucket.x += Math.cos(hue * Math.PI / 180) * weight;
            bucket.y += Math.sin(hue * Math.PI / 180) * weight;
            bucket.saturation += saturation * weight;
        }

        const best = buckets.reduce((heaviest, bucket) => bucket.weight > heaviest.weight ? bucket : heaviest);
        if (best.weight < 0.5)
            return FALLBACK_ART_COLOUR;

        const hue = (Math.atan2(best.y, best.x) * 180 / Math.PI + 360) % 360;
        const saturation = Math.min(0.85, Math.max(0.45, best.saturation / best.weight));
        return `hsl(${Math.round(hue)}, ${Math.round(saturation * 100)}%, 68%)`;
    }

    private static toHsl(red: number, green: number, blue: number): [number, number, number] {
        const r = red / 255, g = green / 255, b = blue / 255;
        const max = Math.max(r, g, b), min = Math.min(r, g, b);
        const lightness = (max + min) / 2;
        const delta = max - min;
        if (delta === 0)
            return [0, 0, lightness];

        const saturation = delta / (1 - Math.abs(2 * lightness - 1));
        let hue: number;
        if (max === r)
            hue = ((g - b) / delta) % 6;
        else if (max === g)
            hue = (b - r) / delta + 2;
        else
            hue = (r - g) / delta + 4;

        return [(hue * 60 + 360) % 360, saturation, lightness];
    }
}
