import { CommonModule } from '@angular/common';
import {
  Component,
  DestroyRef,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap, tap } from 'rxjs';
import { AlertPopupsComponent } from './components/alert-popups/alert-popups.component';
import { StockChartComponent } from './components/stock-chart/stock-chart.component';
import {
  CATEGORY_LABELS,
  RecommendationCategory,
  RecommendationScanSummary,
  StockDetailResponse,
  StockRecommendation,
  SymbolSuggestion,
  WATCHABLE_CATEGORIES
} from './models/market.models';
import { AlertHubService } from './services/alert-hub.service';
import { ThemeService } from './services/theme.service';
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
  private readonly destroyRef = inject(DestroyRef);
  readonly alertHub = inject(AlertHubService);
  readonly themeService = inject(ThemeService);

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
  readonly newCompanyName = signal<string>('');
  readonly newSector = signal<string>('');

  readonly customSuggestions = signal<SymbolSuggestion[]>([]);
  readonly customSuggestionsLoading = signal<boolean>(false);
  readonly customDropdownOpen = signal<boolean>(false);
  readonly customActiveIndex = signal<number>(-1);

  readonly screenerSuggestions = signal<SymbolSuggestion[]>([]);
  readonly screenerSuggestionsLoading = signal<boolean>(false);
  readonly screenerDropdownOpen = signal<boolean>(false);
  readonly screenerActiveIndex = signal<number>(-1);

  readonly showHistoryDrawer = signal<boolean>(false);
  readonly autoRefreshEnabled = signal<boolean>(false);

  private readonly customSearch$ = new Subject<string>();
  private readonly screenerSearch$ = new Subject<string>();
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

  constructor() {
    this.setupAutocomplete(
      this.customSearch$,
      this.customSuggestions,
      this.customSuggestionsLoading,
      this.customActiveIndex
    );
    this.setupAutocomplete(
      this.screenerSearch$,
      this.screenerSuggestions,
      this.screenerSuggestionsLoading,
      this.screenerActiveIndex
    );
  }

  ngOnInit(): void {
    this.alertHub.start();
    this.loadRecommendations();
  }

  onCustomInputChange(value: string): void {
    this.newSymbol.set(value);
    this.newCompanyName.set('');
    const trimmed = value.trim();
    if (!trimmed) {
      this.customSuggestions.set([]);
      this.customDropdownOpen.set(false);
      return;
    }

    this.customDropdownOpen.set(true);
    this.customSearch$.next(trimmed);
  }

  onCustomKeyDown(event: KeyboardEvent): void {
    const items = this.customSuggestions();
    if (!this.customDropdownOpen() || items.length === 0) return;

    if (event.key === 'ArrowDown') {
      event.preventDefault();
      this.customActiveIndex.update((i) => (i + 1) % items.length);
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      this.customActiveIndex.update((i) => (i <= 0 ? items.length - 1 : i - 1));
    } else if (event.key === 'Enter') {
      const idx = this.customActiveIndex();
      if (idx >= 0 && idx < items.length) {
        event.preventDefault();
        this.pickCustomSuggestion(items[idx]);
      }
    } else if (event.key === 'Escape') {
      this.customDropdownOpen.set(false);
    }
  }

  pickCustomSuggestion(item: SymbolSuggestion): void {
    this.customDropdownOpen.set(false);
    this.customActiveIndex.set(-1);

    if (item.inWatchlist) {
      this.newSymbol.set('');
      this.newCompanyName.set('');
      this.newSector.set('');
      this.selectStock(item.symbol);
      this.customStockFeedback.set(
        `${item.symbol} (${item.companyName}) is already in your watchlist — opened its live chart.`
      );
      return;
    }

    this.newSymbol.set(item.symbol);
    this.newCompanyName.set(item.companyName);
    if (!this.newSector().trim()) {
      this.newSector.set(item.sector);
    }
    this.addCustomStock();
  }

  onScreenerSearchChange(value: string): void {
    this.searchQuery.set(value);
    const trimmed = value.trim();
    if (!trimmed) {
      this.screenerSuggestions.set([]);
      this.screenerDropdownOpen.set(false);
      return;
    }

    this.screenerDropdownOpen.set(true);
    this.screenerSearch$.next(trimmed);
  }

  onScreenerKeyDown(event: KeyboardEvent): void {
    const items = this.screenerSuggestions();
    if (!this.screenerDropdownOpen() || items.length === 0) return;

    if (event.key === 'ArrowDown') {
      event.preventDefault();
      this.screenerActiveIndex.update((i) => (i + 1) % items.length);
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      this.screenerActiveIndex.update((i) => (i <= 0 ? items.length - 1 : i - 1));
    } else if (event.key === 'Enter') {
      const idx = this.screenerActiveIndex();
      if (idx >= 0 && idx < items.length) {
        event.preventDefault();
        this.pickScreenerSuggestion(items[idx]);
      }
    } else if (event.key === 'Escape') {
      this.screenerDropdownOpen.set(false);
    }
  }

  pickScreenerSuggestion(item: SymbolSuggestion): void {
    this.screenerDropdownOpen.set(false);
    this.screenerActiveIndex.set(-1);
    this.searchQuery.set(item.symbol);

    if (item.inWatchlist) {
      this.selectStock(item.symbol);
      return;
    }

    this.addSuggestedStock(item);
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
    this.customDropdownOpen.set(false);
    this.customStockFeedback.set(null);
    this.errorMessage.set(null);

    this.tradeApi
      .addCustomStock({
        symbol,
        companyName: this.newCompanyName().trim() || null,
        sector: this.newSector().trim() || null
      })
      .subscribe({
        next: (added) => {
          this.newSymbol.set('');
          this.newCompanyName.set('');
          this.newSector.set('');
          this.customSuggestions.set([]);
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

  private addSuggestedStock(item: SymbolSuggestion): void {
    this.addingStock.set(true);
    this.customStockFeedback.set(null);
    this.errorMessage.set(null);

    this.tradeApi
      .addCustomStock({
        symbol: item.symbol,
        companyName: item.companyName,
        sector: item.sector
      })
      .subscribe({
        next: (added) => {
          this.tradeApi.getStockDetail(added.symbol, true).subscribe({
            next: (detail) => {
              this.addingStock.set(false);
              this.selectedDetail.set(detail);
              this.customStockFeedback.set(
                `Added ${added.symbol} (${added.companyName}) from search suggestions and evaluated live.`
              );
              this.loadRecommendations();
            },
            error: () => {
              this.addingStock.set(false);
              this.loadRecommendations();
            }
          });
        },
        error: () => {
          this.addingStock.set(false);
          this.errorMessage.set(`Could not add NSE symbol '${item.symbol}'.`);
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

  private setupAutocomplete(
    source$: Subject<string>,
    resultsSig: ReturnType<typeof signal<SymbolSuggestion[]>>,
    loadingSig: ReturnType<typeof signal<boolean>>,
    activeIdxSig: ReturnType<typeof signal<number>>
  ): void {
    source$
      .pipe(
        debounceTime(220),
        distinctUntilChanged(),
        tap(() => {
          loadingSig.set(true);
          activeIdxSig.set(-1);
        }),
        switchMap((q) =>
          this.tradeApi.searchSymbols(q).pipe(catchError(() => of([])))
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((matches) => {
        loadingSig.set(false);
        resultsSig.set(matches);
      });
  }

  ngOnDestroy(): void {
    if (this.autoRefreshTimer) {
      clearInterval(this.autoRefreshTimer);
    }
  }
}
