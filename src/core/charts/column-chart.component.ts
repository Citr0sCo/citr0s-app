import {ChangeDetectionStrategy, Component, Input} from '@angular/core';
import {describeDatum, IChartDatum, IChartPart} from "./chart.types";

/**
 * A column chart in plain HTML, stacked when its data has parts. Only the tallest column is labelled
 * on its cap; every column has a hover/focus tooltip, and the data is available as a table.
 * Content placed inside it, such as a legend, shows between the columns and the table.
 */
@Component({
    selector: 'column-chart',
    templateUrl: './column-chart.component.html',
    styleUrls: ['./column-chart.component.scss'],
    changeDetection: ChangeDetectionStrategy.Eager,
    standalone: false
})
export class ColumnChartComponent {
    @Input() public data: IChartDatum[] = [];
    @Input() public label: string = '';
    @Input() public valueHeading: string = 'Value';
    /** On mobile, keeps each column readable and lets the row scroll sideways. */
    @Input() public scrollable: boolean = false;

    public getHeight(datum: IChartDatum): number {
        const max = this.getMax();
        return max > 0 && datum.value > 0 ? Math.max(2, (datum.value / max) * 100) : 0;
    }

    public isPeak(datum: IChartDatum): boolean {
        const max = this.getMax();
        return max > 0 && datum.value === max && this.data.find((item) => item.value === max) === datum;
    }

    public describe(datum: IChartDatum): string {
        return describeDatum(datum);
    }

    /** Every part that appears in any column, for the table's headings. */
    public getSeries(): IChartPart[] {
        const series = new Map<string, IChartPart>();
        this.data.forEach((datum) => datum.parts?.forEach((part) => series.set(part.key, series.get(part.key) ?? part)));
        return [...series.values()];
    }

    public getPartLabel(datum: IChartDatum, key: string): string {
        return datum.parts?.find((part) => part.key === key)?.valueLabel ?? '—';
    }

    public hasDetail(): boolean {
        return this.data.some((datum) => !!datum.detail);
    }

    private getMax(): number {
        return this.data.reduce((max, datum) => Math.max(max, datum.value), 0);
    }
}
