/** One coloured part of a stacked column or bar. The key picks its colour: --series-{key}, set by the page. */
export interface IChartPart {
    key: string;
    label: string;
    value: number;
    valueLabel: string;
}

/** One column or bar: the value sets its size, valueLabel is what the reader sees. */
export interface IChartDatum {
    key: string;
    label: string;
    value: number;
    valueLabel: string;
    /** Extra line for the tooltip and the table, such as the month's top game. */
    detail?: string | null;
    /** What the value is made of, in a fixed order; without parts the bar has one colour. */
    parts?: IChartPart[];
}

/** Everything the tooltip shows, as one sentence for screen readers. */
export function describeDatum(datum: IChartDatum): string {
    const parts = (datum.parts ?? []).map((part) => `${part.label} ${part.valueLabel}`);
    return [`${datum.label}: ${datum.valueLabel}`, ...parts, ...(datum.detail ? [datum.detail] : [])].join(', ');
}
