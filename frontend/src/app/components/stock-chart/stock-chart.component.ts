import {
  AfterViewInit,
  Component,
  ElementRef,
  OnDestroy,
  effect,
  inject,
  input,
  signal,
  viewChild
} from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  CandlestickSeries,
  ColorType,
  CrosshairMode,
  HistogramSeries,
  IChartApi,
  ISeriesApi,
  LineSeries,
  Time,
  createChart
} from 'lightweight-charts';
import { Candle, SessionWindowMetric } from '../../models/market.models';
import { ThemeService } from '../../services/theme.service';

interface SmaConfig {
  sessions: number;
  label: string;
  color: string;
}

const SMA_CONFIGS: SmaConfig[] = [
  { sessions: 5, label: '5D SMA', color: '#38bdf8' },
  { sessions: 10, label: '10D SMA', color: '#a78bfa' },
  { sessions: 15, label: '15D SMA', color: '#fbbf24' },
  { sessions: 20, label: '20D SMA', color: '#34d399' },
  { sessions: 25, label: '25D SMA', color: '#fb7185' },
  { sessions: 30, label: '30D SMA', color: '#f97316' }
];

@Component({
  selector: 'app-stock-chart',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="chart-card">
      <div class="chart-toolbar">
        <div class="toolbar-title">
          <span>Candlestick &amp; Multi-Session SMA Overlay</span>
          <span class="sub">Last {{ candles().length }} NSE Trading Sessions</span>
        </div>
        <div class="sma-toggles">
          @for (cfg of smaConfigs; track cfg.sessions) {
            <button
              type="button"
              class="sma-chip"
              [class.active]="visibleSmas().includes(cfg.sessions)"
              [style.--chip-color]="cfg.color"
              (click)="toggleSma(cfg.sessions)"
            >
              <span class="dot"></span>
              {{ cfg.label }}
            </button>
          }
        </div>
      </div>

      <div #chartContainer class="chart-canvas"></div>

      @if (sessionWindows().length > 0) {
        <div class="horizon-bars">
          <div class="horizon-header">
            <span>Return % Across 5 / 10 / 15 / 20 / 25 / 30 Trading Sessions</span>
          </div>
          <div class="bars-grid">
            @for (win of sessionWindows(); track win.sessionCount) {
              <div class="bar-item">
                <div class="bar-label-row">
                  <span class="win-tag">{{ win.sessionCount }}D</span>
                  <span
                    class="win-val mono"
                    [class.pos]="win.returnPct >= 0"
                    [class.neg]="win.returnPct < 0"
                  >
                    {{ win.returnPct >= 0 ? '+' : '' }}{{ win.returnPct.toFixed(2) }}%
                  </span>
                </div>
                <div class="bar-track">
                  <div
                    class="bar-fill"
                    [class.pos]="win.returnPct >= 0"
                    [class.neg]="win.returnPct < 0"
                    [style.width.%]="barWidth(win.returnPct)"
                  ></div>
                </div>
                <div class="bar-sub mono">
                  SMA ₹{{ win.sma.toFixed(1) }} ({{ win.priceVsSmaPct >= 0 ? '+' : '' }}{{ win.priceVsSmaPct.toFixed(1) }}%)
                </div>
              </div>
            }
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .chart-card {
      background: var(--bg-surface);
      border: 1px solid var(--border-subtle);
      border-radius: 12px;
      padding: 14px;
      display: flex;
      flex-direction: column;
      gap: 12px;
    }
    .chart-toolbar {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: center;
      gap: 10px;
    }
    .toolbar-title {
      display: flex;
      flex-direction: column;
      gap: 2px;
      font-size: 0.85rem;
      font-weight: 600;
      .sub {
        font-size: 0.72rem;
        font-weight: 400;
        color: var(--text-secondary);
      }
    }
    .sma-toggles {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
    }
    .sma-chip {
      display: inline-flex;
      align-items: center;
      gap: 5px;
      padding: 4px 8px;
      font-size: 0.72rem;
      font-weight: 500;
      border-radius: 999px;
      border: 1px solid var(--border-subtle);
      background: var(--bg-elevated);
      color: var(--text-secondary);
      cursor: pointer;
      transition: all 0.15s ease;

      .dot {
        width: 7px;
        height: 7px;
        border-radius: 50%;
        background: var(--chip-color);
        opacity: 0.45;
      }

      &.active {
        color: var(--text-primary);
        border-color: var(--chip-color);
        .dot {
          opacity: 1;
        }
      }
    }
    .chart-canvas {
      width: 100%;
      height: 310px;
      border-radius: 8px;
      overflow: hidden;
      background: var(--bg-chart);
    }
    .horizon-bars {
      border-top: 1px solid var(--border-subtle);
      padding-top: 10px;
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
    .horizon-header {
      font-size: 0.76rem;
      font-weight: 600;
      color: var(--text-secondary);
    }
    .bars-grid {
      display: grid;
      grid-template-columns: repeat(3, minmax(0, 1fr));
      gap: 8px;
    }
    @media (max-width: 900px) {
      .bars-grid {
        grid-template-columns: repeat(2, minmax(0, 1fr));
      }
    }
    .bar-item {
      background: var(--bg-elevated);
      border: 1px solid var(--border-subtle);
      border-radius: 8px;
      padding: 8px 10px;
      display: flex;
      flex-direction: column;
      gap: 5px;
    }
    .bar-label-row {
      display: flex;
      justify-content: space-between;
      align-items: center;
      font-size: 0.75rem;
    }
    .win-tag {
      font-weight: 600;
      color: var(--text-secondary);
    }
    .win-val.pos { color: var(--bull); }
    .win-val.neg { color: var(--bear); }
    .bar-track {
      height: 5px;
      border-radius: 999px;
      background: rgba(148, 163, 184, 0.14);
      overflow: hidden;
    }
    .bar-fill {
      height: 100%;
      border-radius: 999px;
      &.pos { background: var(--bull); }
      &.neg { background: var(--bear); }
    }
    .bar-sub {
      font-size: 0.68rem;
      color: var(--text-muted);
    }
  `]
})
export class StockChartComponent implements AfterViewInit, OnDestroy {
  private readonly themeService = inject(ThemeService);

  readonly candles = input<Candle[]>([]);
  readonly sessionWindows = input<SessionWindowMetric[]>([]);
  readonly chartContainer = viewChild<ElementRef<HTMLDivElement>>('chartContainer');

  readonly smaConfigs = SMA_CONFIGS;
  readonly visibleSmas = signal<number[]>([5, 10, 20, 30]);

  private chart: IChartApi | null = null;
  private candleSeries: ISeriesApi<'Candlestick'> | null = null;
  private volumeSeries: ISeriesApi<'Histogram'> | null = null;
  private readonly smaSeriesMap = new Map<number, ISeriesApi<'Line'>>();
  private resizeObserver: ResizeObserver | null = null;

  constructor() {
    effect(() => {
      const data = this.candles();
      const activeSmas = this.visibleSmas();
      if (this.chart) {
        this.renderChartData(data, activeSmas);
      }
    });

    effect(() => {
      const palette = this.themeService.activeTheme().chart;
      if (this.chart) {
        this.chart.applyOptions({
          layout: {
            background: { type: ColorType.Solid, color: palette.background },
            textColor: palette.textColor
          },
          grid: {
            vertLines: { color: palette.gridColor },
            horzLines: { color: palette.gridColor }
          },
          rightPriceScale: {
            borderColor: palette.borderColor
          },
          timeScale: {
            borderColor: palette.borderColor
          }
        });
      }
    });
  }

  ngAfterViewInit(): void {
    const container = this.chartContainer()?.nativeElement;
    if (!container) return;

    const palette = this.themeService.activeTheme().chart;
    this.chart = createChart(container, {
      layout: {
        background: { type: ColorType.Solid, color: palette.background },
        textColor: palette.textColor
      },
      grid: {
        vertLines: { color: palette.gridColor },
        horzLines: { color: palette.gridColor }
      },
      crosshair: {
        mode: CrosshairMode.Normal
      },
      rightPriceScale: {
        borderColor: palette.borderColor
      },
      timeScale: {
        borderColor: palette.borderColor,
        timeVisible: false
      },
      width: container.clientWidth,
      height: 310
    });

    this.candleSeries = this.chart.addSeries(CandlestickSeries, {
      upColor: '#10b981',
      downColor: '#f43f5e',
      borderVisible: false,
      wickUpColor: '#10b981',
      wickDownColor: '#f43f5e'
    });

    this.volumeSeries = this.chart.addSeries(HistogramSeries, {
      priceFormat: { type: 'volume' },
      priceScaleId: ''
    });
    this.volumeSeries.priceScale().applyOptions({
      scaleMargins: { top: 0.82, bottom: 0 }
    });

    for (const cfg of this.smaConfigs) {
      const line = this.chart.addSeries(LineSeries, {
        color: cfg.color,
        lineWidth: 2,
        priceLineVisible: false,
        lastValueVisible: false
      });
      this.smaSeriesMap.set(cfg.sessions, line);
    }

    this.resizeObserver = new ResizeObserver((entries) => {
      for (const entry of entries) {
        this.chart?.applyOptions({ width: Math.floor(entry.contentRect.width) });
      }
    });
    this.resizeObserver.observe(container);

    this.renderChartData(this.candles(), this.visibleSmas());
  }

  toggleSma(sessions: number): void {
    const current = this.visibleSmas();
    if (current.includes(sessions)) {
      this.visibleSmas.set(current.filter((s) => s !== sessions));
    } else {
      this.visibleSmas.set([...current, sessions]);
    }
  }

  barWidth(returnPct: number): number {
    return Math.min(100, Math.max(8, Math.abs(returnPct) * 6.5));
  }

  private renderChartData(candles: Candle[], activeSmas: number[]): void {
    if (!this.chart || !this.candleSeries || !this.volumeSeries) return;

    if (candles.length === 0) {
      this.candleSeries.setData([]);
      this.volumeSeries.setData([]);
      for (const line of this.smaSeriesMap.values()) {
        line.setData([]);
      }
      return;
    }

    const sorted = [...candles].sort((a, b) => a.date.localeCompare(b.date));

    this.candleSeries.setData(
      sorted.map((c) => ({
        time: c.date as Time,
        open: c.open,
        high: c.high,
        low: c.low,
        close: c.close
      }))
    );

    this.volumeSeries.setData(
      sorted.map((c) => ({
        time: c.date as Time,
        value: c.volume,
        color: c.close >= c.open ? 'rgba(16, 185, 129, 0.25)' : 'rgba(244, 63, 94, 0.25)'
      }))
    );

    for (const cfg of this.smaConfigs) {
      const line = this.smaSeriesMap.get(cfg.sessions);
      if (!line) continue;

      if (!activeSmas.includes(cfg.sessions)) {
        line.setData([]);
        continue;
      }

      const smaPoints: { time: Time; value: number }[] = [];
      for (let i = cfg.sessions - 1; i < sorted.length; i++) {
        let sum = 0;
        for (let j = i - cfg.sessions + 1; j <= i; j++) {
          sum += sorted[j].close;
        }
        smaPoints.push({
          time: sorted[i].date as Time,
          value: Number((sum / cfg.sessions).toFixed(2))
        });
      }
      line.setData(smaPoints);
    }

    this.chart.timeScale().fitContent();
  }

  ngOnDestroy(): void {
    this.resizeObserver?.disconnect();
    this.chart?.remove();
    this.chart = null;
  }
}
