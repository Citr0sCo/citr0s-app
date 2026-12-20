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
