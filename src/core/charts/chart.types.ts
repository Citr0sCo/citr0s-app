/** One column or bar: the value sets its size, valueLabel is what the reader sees. */
export interface IChartDatum {
    key: string;
    label: string;
    value: number;
    valueLabel: string;
    /** Extra line for the tooltip and the table, such as the month's top game. */
    detail?: string | null;
}
