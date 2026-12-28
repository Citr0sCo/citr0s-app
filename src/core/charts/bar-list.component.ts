import {ChangeDetectionStrategy, Component, Input} from '@angular/core';
import {describeDatum, IChartDatum} from "./chart.types";

/** Horizontal bars with the label above and the value at the tip; every row is readable as text, so it doubles as its own table. Bars with parts are stacked and list them in a tooltip. */
@Component({
    selector: 'bar-list',
    templateUrl: './bar-list.component.html',
    styleUrls: ['./bar-list.component.scss'],
    changeDetection: ChangeDetectionStrategy.Eager,
    standalone: false
})
export class BarListComponent {
    private static readonly ValueRoom: number = 56;

    @Input() public data: IChartDatum[] = [];
    @Input() public label: string = '';

    public describe(datum: IChartDatum): string {
        return describeDatum(datum);
    }

    /** The longest bar leaves room for its value label at the tip. */
    public getWidth(datum: IChartDatum): string {
        const max = this.data.reduce((highest, item) => Math.max(highest, item.value), 0);
        const fraction = max > 0 && datum.value > 0 ? Math.max(0.01, datum.value / max) : 0;
        return `calc((100% - ${BarListComponent.ValueRoom}px) * ${Math.round(fraction * 10000) / 10000})`;
    }
}
