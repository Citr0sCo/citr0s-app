import {ComponentFixture, TestBed} from '@angular/core/testing';
import {ColumnChartComponent} from './column-chart.component';
import {BarListComponent} from './bar-list.component';
import {IChartDatum} from './chart.types';

describe('Charts', () => {
    const data: IChartDatum[] = [
        {key: '1', label: 'January', value: 0, valueLabel: '0m'},
        {key: '2', label: 'February', value: 50, valueLabel: '50m', detail: 'Top game: Hades II'},
        {key: '3', label: 'March', value: 100, valueLabel: '1.7h'},
        {key: '4', label: 'April', value: 100, valueLabel: '1.7h'}
    ];

    beforeEach(async () => {
        await TestBed.configureTestingModule({declarations: [ColumnChartComponent, BarListComponent]}).compileComponents();
    });

    describe('ColumnChartComponent', () => {
        let fixture: ComponentFixture<ColumnChartComponent>;

        beforeEach(() => {
            fixture = TestBed.createComponent(ColumnChartComponent);
            fixture.componentInstance.data = data;
            fixture.componentInstance.label = 'Month';
            fixture.detectChanges();
        });

        it('should size columns against the tallest', () => {
            const heights = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('.column-chart__bar')).map((bar) => bar.style.height);
            expect(heights).toEqual(['0%', '50%', '100%', '100%']);
        });

        it('should label only the first peak', () => {
            const caps = (fixture.nativeElement as HTMLElement).querySelectorAll('.column-chart__cap');
            expect(caps.length).toBe(1);
            expect(caps[0].textContent?.trim()).toBe('1.7h');
        });

        it('should name every column for screen readers and list it in the table', () => {
            const element = fixture.nativeElement as HTMLElement;
            expect(element.querySelectorAll('.column-chart__column')[1].getAttribute('aria-label')).toBe('February: 50m, Top game: Hades II');
            expect(element.querySelectorAll('tbody tr').length).toBe(4);
            expect(element.querySelector('thead')?.textContent).toContain('Top game');
        });

        it('should mark the chart as scrollable only when asked', () => {
            const element = fixture.nativeElement as HTMLElement;
            expect(element.querySelector('.column-chart__scroll')?.classList).not.toContain('column-chart__scroll--scrollable');

            const scrollable = TestBed.createComponent(ColumnChartComponent);
            scrollable.componentInstance.data = data;
            scrollable.componentInstance.scrollable = true;
            scrollable.detectChanges();
            expect((scrollable.nativeElement as HTMLElement).querySelector('.column-chart__scroll')?.classList).toContain('column-chart__scroll--scrollable');
        });
    });

    it('should stack a value\'s parts, in their colours and to scale', () => {
        const stacked: IChartDatum[] = [
            {key: '1', label: 'Monday', value: 40, valueLabel: '40m', parts: [{key: 'steam', label: 'Steam', value: 30, valueLabel: '30m'}, {key: 'psn', label: 'PlayStation', value: 10, valueLabel: '10m'}]},
            {key: '2', label: 'Tuesday', value: 20, valueLabel: '20m', parts: [{key: 'psn', label: 'PlayStation', value: 20, valueLabel: '20m'}]}
        ];
        const columns = TestBed.createComponent(ColumnChartComponent);
        columns.componentInstance.data = stacked;
        columns.detectChanges();
        const bars = TestBed.createComponent(BarListComponent);
        bars.componentInstance.data = stacked;
        bars.detectChanges();

        for (const [element, name] of [[columns.nativeElement, 'column-chart'], [bars.nativeElement, 'bar-list']] as [HTMLElement, string][]) {
            const parts = Array.from(element.querySelectorAll<HTMLElement>(`.${name}__part`));
            expect(parts.map((part) => [part.style.flexGrow, part.style.background])).toEqual([['30', 'var(--series-steam)'], ['10', 'var(--series-psn)'], ['20', 'var(--series-psn)']]);
            expect(element.querySelector('[tabindex="0"]')?.getAttribute('aria-label')).toBe('Monday: 40m, Steam 30m, PlayStation 10m');
        }
        const rows = Array.from((columns.nativeElement as HTMLElement).querySelectorAll('tr')).map((row) => Array.from(row.children).map((cell) => cell.textContent?.trim()));
        expect(rows).toEqual([['', 'Value', 'Steam', 'PlayStation'], ['Monday', '40m', '30m', '10m'], ['Tuesday', '20m', '—', '20m']]);
    });

    describe('BarListComponent', () => {
        it('should size bars against the longest and show every value', () => {
            const fixture = TestBed.createComponent(BarListComponent);
            fixture.componentInstance.data = data;
            fixture.detectChanges();

            const element = fixture.nativeElement as HTMLElement;
            expect(['January', 'February', 'March'].map((_, index) => fixture.componentInstance.getWidth(data[index]))).toEqual([
                'calc((100% - 56px) * 0)',
                'calc((100% - 56px) * 0.5)',
                'calc((100% - 56px) * 1)'
            ]);
            const widths = Array.from(element.querySelectorAll<HTMLElement>('.bar-list__fill')).map((bar) => bar.getBoundingClientRect().width);
            expect(widths[0]).toBe(0);
            expect(widths[2]).toBeCloseTo(widths[1] * 2, 0);
            expect(Array.from(element.querySelectorAll('.bar-list__value')).map((value) => value.textContent?.trim())).toEqual(['0m', '50m', '1.7h', '1.7h']);
        });
    });
});
