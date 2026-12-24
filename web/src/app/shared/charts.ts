import { Component, computed, input } from '@angular/core';

export interface Point { label: string; value: number; color?: string }
type Format = (value: number) => string;
const plain: Format = (v) => String(v);
const describe = (data: Point[], format: Format) => data.map((d) => `${d.label}: ${format(d.value)}`).join(', ');

@Component({
  selector: 'app-line-chart',
  template: `<svg [attr.viewBox]="'0 0 ' + width() + ' 175'" role="img" [attr.aria-label]="label()">
    <line x1="0" y1="150" [attr.x2]="width()" y2="150" />
    @if (area()) { <polygon [attr.points]="areaPoints()" /> }
    <polyline [attr.points]="line()" />
    @for (p of points(); track $index) {
      <g>
        <title>{{ p.label }}: {{ p.text }}</title>
        <circle [attr.cx]="p.x" [attr.cy]="p.y" r="4.5" />
        @if (every() === 1) { <text class="v" [attr.x]="p.x" [attr.y]="p.y - 10">{{ p.text }}</text> }
        @if ($index % every() === 0) { <text [attr.x]="p.x" y="168">{{ p.label }}</text> }
      </g>
    }
  </svg>`,
  styles: `
    :host, svg { display: block; width: 100%; height: auto; }
    line { stroke: var(--line); }
    polyline { fill: none; stroke: var(--chart); stroke-width: 2; stroke-linejoin: round; }
    polygon { fill: #3a52e01f; }
    circle { fill: var(--chart); stroke: #fff; stroke-width: 2; }
    text { font-size: 12px; fill: var(--gr); text-anchor: middle; }
    text.v { fill: var(--tx); font-weight: 600; }
  `,
})
export class LineChart {
  readonly data = input.required<Point[]>();
  readonly format = input<Format>(plain);
  readonly area = input(false);
  readonly every = input(1);
  readonly width = input(600);
  // long labels need room so the first and last are not clipped
  private readonly pad = computed(() => (this.every() === 1 ? 48 : 24));
  protected readonly points = computed(() => {
    const data = this.data();
    const max = Math.max(1, ...data.map((d) => d.value)) * 1.15;
    return data.map((d, i) => ({
      label: d.label,
      text: this.format()(d.value),
      x: data.length === 1 ? this.width() / 2 : this.pad() + (i * (this.width() - 2 * this.pad())) / (data.length - 1),
      y: 150 - (d.value / max) * 135,
    }));
  });
  protected readonly line = computed(() => this.points().map((p) => `${p.x},${p.y}`).join(' '));
  protected readonly areaPoints = computed(() => {
    const p = this.points();
    return p.length ? `${p[0].x},150 ${this.line()} ${p[p.length - 1].x},150` : '';
  });
  protected readonly label = computed(() => describe(this.data(), this.format()));
}

@Component({
  selector: 'app-column-chart',
  template: `@for (d of bars(); track $index) {
    <div [title]="d.label + ': ' + d.text">
      <b>{{ d.text }}</b><i [style.height.px]="d.height"></i><span>{{ d.label }}</span>
    </div>
  }`,
  styles: `
    :host { display: flex; align-items: flex-end; gap: 12px; height: 160px; }
    div { flex: 1; display: flex; flex-direction: column; justify-content: flex-end; align-items: center; font-size: 12px; color: var(--gr); }
    b { color: var(--tx); font-weight: 600; }
    i { display: block; width: min(48px, 100%); background: var(--chart); border-radius: 4px 4px 0 0; margin: 3px 0; }
  `,
})
export class ColumnChart {
  readonly data = input.required<Point[]>();
  readonly format = input<Format>(plain);
  protected readonly bars = computed(() => {
    const max = Math.max(0, ...this.data().map((d) => d.value)) || 1;
    return this.data().map((d) => ({ label: d.label, text: this.format()(d.value), height: (d.value / max) * 110 }));
  });
}

@Component({
  selector: 'app-bar-chart',
  template: `@for (d of bars(); track d.label) {
    <div class="row" [title]="d.label + ': ' + d.value">
      <span>{{ d.label }}</span><div><i [style.width.%]="d.width"></i></div><b>{{ d.value }}</b>
    </div>
  }`,
  styles: `
    :host { display: block; }
    .row { display: grid; grid-template-columns: 140px 1fr 28px; gap: 10px; align-items: center; padding: 6px 0; }
    i { display: block; height: 14px; background: var(--chart); border-radius: 0 4px 4px 0; }
  `,
})
export class BarChart {
  readonly data = input.required<Point[]>();
  protected readonly bars = computed(() => {
    const max = Math.max(1, ...this.data().map((d) => d.value));
    return this.data().map((d) => ({ ...d, width: (d.value / max) * 100 }));
  });
}

@Component({
  selector: 'app-donut-chart',
  template: `<div class="donut" aria-hidden="true" [style.background]="gradient()"></div>
    <ul>
      @for (d of slices(); track d.label) {
        <li><i [style.background]="d.color"></i>{{ d.label }}<b>{{ d.text }}</b><span class="gr">{{ d.pct }}%</span></li>
      }
    </ul>`,
  styles: `
    :host { display: flex; align-items: center; gap: 28px; flex-wrap: wrap; }
    .donut { width: 170px; height: 170px; border-radius: 50%; mask: radial-gradient(circle, #0000 52px, #000 53px); }
    ul { list-style: none; margin: 0; padding: 0; flex: 1; min-width: 210px; }
    li { display: grid; grid-template-columns: 12px 1fr auto 40px; gap: 10px; align-items: center; padding: 7px 0; border-bottom: 1px solid var(--soft); }
    li i { width: 12px; height: 12px; border-radius: 3px; }
    li span { text-align: right; }
  `,
})
export class DonutChart {
  readonly data = input.required<Point[]>();
  readonly format = input<Format>(plain);
  private readonly total = computed(() => this.data().reduce((t, d) => t + d.value, 0) || 1);
  protected readonly slices = computed(() =>
    this.data().map((d) => ({ ...d, text: this.format()(d.value), pct: Math.round((d.value / this.total()) * 100) })),
  );
  protected readonly gradient = computed(() => {
    let sum = 0;
    const stops = this.data().map((d) => `${d.color} ${(sum / this.total()) * 100}% ${((sum += d.value) / this.total()) * 100}%`);
    return sum ? `conic-gradient(${stops.join(',')})` : 'var(--soft)';
  });
}
