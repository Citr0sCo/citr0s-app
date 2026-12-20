import {ChangeDetectionStrategy, Component, Input} from '@angular/core';
import {IChartDatum} from "./chart.types";

/**
 * A single-series column chart in plain HTML. Only the tallest column is labelled on its cap;
 * every column has a hover/focus tooltip, and the data is available as a table.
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

    public getHeight(datum: IChartDatum): number {
        const max = this.getMax();
        return max > 0 && datum.value > 0 ? Math.max(2, (datum.value / max) * 100) : 0;
    }

    public isPeak(datum: IChartDatum): boolean {
        const max = this.getMax();
        return max > 0 && datum.value === max && this.data.find((item) => item.value === max) === datum;
    }

    public hasDetail(): boolean {
        return this.data.some((datum) => !!datum.detail);
    }

    private getMax(): number {
        return this.data.reduce((max, datum) => Math.max(max, datum.value), 0);
    }
}
