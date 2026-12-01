import { Injectable, OnDestroy, inject, signal } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import {
  RecommendationCategory,
  StockAlert
} from '../models/market.models';
import { TradeApiService } from './trade-api.service';

export type HubConnectionState = 'Connected' | 'Connecting' | 'Disconnected';

@Injectable({ providedIn: 'root' })
export class AlertHubService implements OnDestroy {
  private readonly tradeApi = inject(TradeApiService);
  private hubConnection: signalR.HubConnection | null = null;
  private readonly popupTimers = new Map<string, ReturnType<typeof setTimeout>>();

  readonly connectionState = signal<HubConnectionState>('Disconnected');
  readonly activePopups = signal<StockAlert[]>([]);
  readonly alertHistory = signal<StockAlert[]>([]);
  readonly soundEnabled = signal<boolean>(true);
  readonly watchedCategories = signal<RecommendationCategory[]>([
    'StrongBuy',
    'StrongSell'
  ]);

  start(): void {
    if (this.hubConnection) return;

    this.connectionState.set('Connecting');
    this.hubConnection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/alerts')
      .withAutomaticReconnect([0, 2000, 5000, 10000])
      .build();

    this.hubConnection.on('ReceiveStockAlert', (alert: StockAlert) => {
      this.handleIncomingAlert(alert);
    });

    this.hubConnection.onreconnecting(() => this.connectionState.set('Connecting'));
    this.hubConnection.onreconnected(() => this.connectionState.set('Connected'));
    this.hubConnection.onclose(() => this.connectionState.set('Disconnected'));

    this.hubConnection
      .start()
      .then(() => {
        this.connectionState.set('Connected');
        this.loadInitialAlerts();
      })
      .catch(() => {
        this.connectionState.set('Disconnected');
      });
  }

  toggleWatchedCategory(category: RecommendationCategory): void {
    const current = this.watchedCategories();
    if (current.includes(category)) {
      this.watchedCategories.set(current.filter((c) => c !== category));
    } else {
      this.watchedCategories.set([...current, category]);
    }
  }

  isCategoryWatched(category: RecommendationCategory): boolean {
    return this.watchedCategories().includes(category);
  }

  dismissPopup(alertId: string): void {
    const timer = this.popupTimers.get(alertId);
    if (timer) {
      clearTimeout(timer);
      this.popupTimers.delete(alertId);
    }
    this.activePopups.update((list) => list.filter((a) => a.alertId !== alertId));
  }

  clearHistory(): void {
    this.alertHistory.set([]);
  }

  toggleSound(): void {
    this.soundEnabled.update((v) => !v);
  }

  private loadInitialAlerts(): void {
    this.tradeApi.getRecentAlerts(25).subscribe({
      next: (alerts) => this.alertHistory.set(alerts),
      error: () => {
        // Ignore startup history error if hub just connected before store ready
      }
    });
  }

  private handleIncomingAlert(alert: StockAlert): void {
    this.alertHistory.update((history) => {
      const deduped = history.filter((h) => h.alertId !== alert.alertId);
      return [alert, ...deduped].slice(0, 50);
    });

    if (!this.watchedCategories().includes(alert.category)) {
      return;
    }

    this.activePopups.update((list) => [alert, ...list].slice(0, 5));

    if (this.soundEnabled()) {
      this.playChime(alert.category);
    }

    const timer = setTimeout(() => {
      this.dismissPopup(alert.alertId);
    }, 9000);
    this.popupTimers.set(alert.alertId, timer);
  }

  private playChime(category: RecommendationCategory): void {
    try {
      const AudioCtx = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
      if (!AudioCtx) return;
      const ctx = new AudioCtx();
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      osc.frequency.value =
        category === 'StrongBuy' || category === 'Buy' ? 660 : 420;
      gain.gain.setValueAtTime(0.06, ctx.currentTime);
      gain.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + 0.25);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start();
      osc.stop(ctx.currentTime + 0.26);
    } catch {
      // Browser audio autoplay blocked before user interaction
    }
  }

  ngOnDestroy(): void {
    for (const timer of this.popupTimers.values()) {
      clearTimeout(timer);
    }
    this.popupTimers.clear();
    void this.hubConnection?.stop();
  }
}
