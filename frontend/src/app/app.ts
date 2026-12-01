import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AlertPopupsComponent } from './components/alert-popups/alert-popups.component';
import { StockChartComponent } from './components/stock-chart/stock-chart.component';
import {
  CATEGORY_LABELS,
  RecommendationCategory,
  RecommendationScanSummary,
  StockDetailResponse,
  StockRecommendation,
  WATCHABLE_CATEGORIES
} from './models/market.models';
import { AlertHubService } from './services/alert-hub.service';
import { TradeApiService } from './services/trade-api.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, FormsModule, StockChartComponent, AlertPopupsComponent],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App implements OnInit, OnDestroy {
  private readonly tradeApi = inject(TradeApiService);
  readonly alertHub = inject(AlertHubService);

  readonly categoryLabels = CATEGORY_LABELS;
  readonly watchableCategories = WATCHABLE_CATEGORIES;

  readonly loading = signal<boolean>(false);
  readonly scanning = signal<boolean>(false);
  readonly detailLoading = signal<boolean>(false);
  readonly addingStock = signal<boolean>(false);
  readonly errorMessage = signal<string | null>(null);
  readonly customStockFeedback = signal<string | null>(null);

  readonly summary = signal<RecommendationScanSummary | null>(null);
  readonly selectedCategory = signal<RecommendationCategory | null>(null);
  readonly selectedSector = signal<string>('');
  readonly customOnly = signal<boolean>(false);
  readonly searchQuery = signal<string>('');
  readonly selectedDetail = signal<StockDetailResponse | null>(null);

  readonly newSymbol = signal<string>('');
  readonly newSector = signal<string>('');

  readonly showHistoryDrawer = signal<boolean>(false);
  readonly autoRefreshEnabled = signal<boolean>(false);

  private autoRefreshTimer: ReturnType<typeof setInterval> | null = null;

  readonly availableSectors = computed(() => {
    const recs = this.summary()?.recommendations ?? [];
    return Array.from(new Set(recs.map((r) => r.sector))).sort();
  });

  readonly customCount = computed(() => {
    const recs = this.summary()?.recommendations ?? [];
    return recs.filter((r) => r.isCustom).length;
  });

  readonly filteredStocks = computed(() => {
    const recs = this.summary()?.recommendations ?? [];
    const cat = this.selectedCategory();
    const sector = this.selectedSector();
    const onlyCustom = this.customOnly();
    const term = this.searchQuery().trim().toLowerCase();

    return recs.filter((r) => {
      if (onlyCustom && !r.isCustom) return false;
      if (cat && r.category !== cat) return false;
      if (sector && r.sector !== sector) return false;
      if (
        term &&
        !r.symbol.toLowerCase().includes(term) &&
        !r.companyName.toLowerCase().includes(term)
      ) {
        return false;
      }
      return true;
    });
  });

  ngOnInit(): void {
    this.alertHub.start();
    this.loadRecommendations();
  }

  loadRecommendations(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.tradeApi.getRecommendations().subscribe({
      next: (data) => {
        this.summary.set(data);
        this.loading.set(false);
        if (!this.selectedDetail() && data.recommendations.length > 0) {
          this.selectStock(data.recommendations[0].symbol);
        }
      },
      error: () => {
        this.loading.set(false);
        this.errorMessage.set(
          'Unable to reach Trade-Ticker API Gateway (http://localhost:5100). Start the backend microservices to stream live NSE data.'
        );
      }
    });
  }

  runLiveScan(): void {
    this.scanning.set(true);
    this.errorMessage.set(null);

    this.tradeApi
      .scanNifty100(true, this.alertHub.watchedCategories())
      .subscribe({
        next: (data) => {
          this.summary.set(data);
          this.scanning.set(false);
          const currentSym = this.selectedDetail()?.recommendation.symbol;
          if (currentSym) {
            this.selectStock(currentSym);
          } else if (data.recommendations.length > 0) {
            this.selectStock(data.recommendations[0].symbol);
          }
        },
        error: () => {
          this.scanning.set(false);
          this.errorMessage.set(
            'Live scan failed — verify ApiGateway (:5100), MarketData.Api (:5101), Recommendation.Api (:5102), and Notification.Api (:5103) are running.'
          );
        }
      });
  }

  addCustomStock(): void {
    const symbol = this.newSymbol().trim().toUpperCase();
    if (!symbol) return;

    this.addingStock.set(true);
    this.customStockFeedback.set(null);
    this.errorMessage.set(null);

    this.tradeApi
      .addCustomStock({
        symbol,
        sector: this.newSector().trim() || null
      })
      .subscribe({
        next: (added) => {
          this.newSymbol.set('');
          this.newSector.set('');
          this.tradeApi.getStockDetail(added.symbol, true).subscribe({
            next: (detail) => {
              this.addingStock.set(false);
              this.selectedDetail.set(detail);
              this.customStockFeedback.set(
                `Added ${added.symbol} (${added.companyName}) and evaluated live today order flow & 5–30D metrics.`
              );
              this.loadRecommendations();
            },
            error: () => {
              this.addingStock.set(false);
              this.loadRecommendations();
            }
          });
        },
        error: (err) => {
          this.addingStock.set(false);
          const msg = err?.error?.message ?? `Could not validate NSE symbol '${symbol}'.`;
          this.errorMessage.set(msg);
        }
      });
  }

  removeCustomStock(symbol: string, event: Event): void {
    event.stopPropagation();
    this.tradeApi.removeCustomStock(symbol).subscribe({
      next: () => {
        if (this.selectedDetail()?.recommendation.symbol === symbol) {
          this.selectedDetail.set(null);
        }
        this.loadRecommendations();
      },
      error: () => {
        this.errorMessage.set(`Failed removing custom stock ${symbol}.`);
      }
    });
  }

  selectStock(symbol: string): void {
    this.detailLoading.set(true);
    this.tradeApi.getStockDetail(symbol).subscribe({
      next: (detail) => {
        this.selectedDetail.set(detail);
        this.detailLoading.set(false);
      },
      error: () => {
        this.detailLoading.set(false);
      }
    });
  }

  toggleCategoryFilter(cat: RecommendationCategory | null): void {
    if (this.selectedCategory() === cat) {
      this.selectedCategory.set(null);
    } else {
      this.selectedCategory.set(cat);
    }
  }

  toggleAutoRefresh(): void {
    const next = !this.autoRefreshEnabled();
    this.autoRefreshEnabled.set(next);

    if (this.autoRefreshTimer) {
      clearInterval(this.autoRefreshTimer);
      this.autoRefreshTimer = null;
    }

    if (next) {
      this.autoRefreshTimer = setInterval(() => {
        this.loadRecommendations();
      }, 60000);
    }
  }

  sendTestPopup(): void {
    this.tradeApi.triggerTestAlert().subscribe({
      error: () => {
        this.errorMessage.set(
          'Notification.Api is unreachable at /api/notifications/test. Start the backend services to test SignalR popup notifications.'
        );
      }
    });
  }

  formatVolume(vol: number): string {
    if (vol >= 10_000_000) return `${(vol / 10_000_000).toFixed(2)} Cr`;
    if (vol >= 100_000) return `${(vol / 100_000).toFixed(2)} L`;
    if (vol >= 1_000) return `${(vol / 1_000).toFixed(1)} K`;
    return String(vol);
  }

  categoryCssClass(cat: RecommendationCategory): string {
    switch (cat) {
      case 'StrongBuy':
        return 'strong-buy';
      case 'Buy':
        return 'buy';
      case 'Sell':
        return 'sell';
      case 'StrongSell':
        return 'strong-sell';
      default:
        return 'neutral';
    }
  }

  trackSymbol(_: number, item: StockRecommendation): string {
    return item.symbol;
  }

  ngOnDestroy(): void {
    if (this.autoRefreshTimer) {
      clearInterval(this.autoRefreshTimer);
    }
  }
}
