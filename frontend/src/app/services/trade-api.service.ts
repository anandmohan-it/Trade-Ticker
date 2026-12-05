import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap } from 'rxjs';
import {
  AddCustomStockRequest,
  NiftyStockDefinition,
  RecommendationCategory,
  RecommendationScanSummary,
  StockAlert,
  StockDetailResponse,
  SymbolSuggestion
} from '../models/market.models';

@Injectable({ providedIn: 'root' })
export class TradeApiService {
  private readonly http = inject(HttpClient);

  searchSymbols(query: string): Observable<SymbolSuggestion[]> {
    return this.http.get<SymbolSuggestion[]>('/api/market/search', {
      params: new HttpParams().set('q', query.trim())
    });
  }

  getRecommendations(filters?: {
    category?: RecommendationCategory | null;
    sector?: string | null;
    search?: string | null;
  }): Observable<RecommendationScanSummary> {
    let params = new HttpParams();
    if (filters?.category) params = params.set('category', filters.category);
    if (filters?.sector) params = params.set('sector', filters.sector);
    if (filters?.search) params = params.set('search', filters.search);

    return this.http.get<RecommendationScanSummary>('/api/recommendations', { params });
  }

  scanNifty100(
    forceAlerts: boolean,
    watchCategories: RecommendationCategory[]
  ): Observable<RecommendationScanSummary> {
    let params = new HttpParams().set('forceAlerts', String(forceAlerts));
    if (watchCategories.length > 0) {
      params = params.set('watchCategories', watchCategories.join(','));
    }

    return this.http.post<RecommendationScanSummary>('/api/recommendations/scan', {}, { params });
  }

  getStockDetail(symbol: string, triggerAlert = false): Observable<StockDetailResponse> {
    const params = new HttpParams().set('triggerAlert', String(triggerAlert));
    return this.http.get<StockDetailResponse>(
      `/api/recommendations/${encodeURIComponent(symbol)}`,
      { params }
    );
  }

  addCustomStock(request: AddCustomStockRequest): Observable<NiftyStockDefinition> {
    return this.http.post<NiftyStockDefinition>('/api/market/universe/custom', request);
  }

  removeCustomStock(symbol: string): Observable<unknown> {
    const encoded = encodeURIComponent(symbol);
    return this.http
      .delete(`/api/market/universe/custom/${encoded}`)
      .pipe(switchMap(() => this.http.delete(`/api/recommendations/${encoded}`)));
  }

  getRecentAlerts(take = 30): Observable<StockAlert[]> {
    return this.http.get<StockAlert[]>('/api/notifications/recent', {
      params: new HttpParams().set('take', String(take))
    });
  }

  triggerTestAlert(): Observable<StockAlert> {
    return this.http.post<StockAlert>('/api/notifications/test', {});
  }
}
