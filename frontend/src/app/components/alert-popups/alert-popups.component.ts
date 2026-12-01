import { CommonModule } from '@angular/common';
import { Component, inject, output } from '@angular/core';
import { CATEGORY_LABELS, StockAlert } from '../../models/market.models';
import { AlertHubService } from '../../services/alert-hub.service';

@Component({
  selector: 'app-alert-popups',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="popup-stack" aria-live="polite">
      @for (alert of alertHub.activePopups(); track alert.alertId) {
        <div [class]="'popup-toast ' + toastClass(alert)">
          <div class="toast-head">
            <span class="cat-badge">{{ categoryLabel(alert) }}</span>
            <span class="sector">{{ alert.sector }}</span>
            <button
              type="button"
              class="close-btn"
              title="Dismiss"
              (click)="alertHub.dismissPopup(alert.alertId)"
            >
              ×
            </button>
          </div>

          <div class="toast-body">
            <div class="symbol-row">
              <div>
                <div class="sym">{{ alert.symbol }}</div>
                <div class="name">{{ alert.companyName }}</div>
              </div>
              <div class="price-box mono">
                <div class="ltp">₹{{ alert.lastPrice.toFixed(2) }}</div>
                <div
                  class="chg"
                  [class.pos]="alert.dayChangePct >= 0"
                  [class.neg]="alert.dayChangePct < 0"
                >
                  {{ alert.dayChangePct >= 0 ? '+' : '' }}{{ alert.dayChangePct.toFixed(2) }}%
                </div>
              </div>
            </div>

            <div class="reason">{{ alert.reasonSummary }}</div>

            <div class="toast-foot">
              <span class="score mono">Score: {{ alert.compositeScore.toFixed(1) }}</span>
              <button
                type="button"
                class="inspect-btn"
                (click)="inspectStock.emit(alert.symbol); alertHub.dismissPopup(alert.alertId)"
              >
                View Chart →
              </button>
            </div>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    .popup-stack {
      position: fixed;
      right: 20px;
      bottom: 20px;
      z-index: 1000;
      display: flex;
      flex-direction: column;
      gap: 10px;
      width: 350px;
      max-width: calc(100vw - 32px);
      pointer-events: none;
    }
    .popup-toast {
      pointer-events: auto;
      background: rgba(17, 24, 39, 0.96);
      backdrop-filter: blur(12px);
      border: 1px solid var(--border-strong);
      border-left: 4px solid var(--accent-blue);
      border-radius: 12px;
      padding: 12px 14px;
      box-shadow: 0 18px 40px rgba(0, 0, 0, 0.55);
      animation: slideIn 0.25s ease-out;

      &.bull { border-left-color: var(--bull); }
      &.bear { border-left-color: var(--bear); }
    }
    @keyframes slideIn {
      from {
        opacity: 0;
        transform: translateY(12px) scale(0.97);
      }
      to {
        opacity: 1;
        transform: translateY(0) scale(1);
      }
    }
    .toast-head {
      display: flex;
      align-items: center;
      gap: 8px;
      margin-bottom: 8px;
    }
    .cat-badge {
      font-size: 0.68rem;
      font-weight: 700;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      padding: 2px 8px;
      border-radius: 999px;
      background: rgba(56, 189, 248, 0.16);
      color: var(--accent-blue);
    }
    .popup-toast.bull .cat-badge {
      background: var(--bull-soft);
      color: var(--bull);
    }
    .popup-toast.bear .cat-badge {
      background: var(--bear-soft);
      color: var(--bear);
    }
    .sector {
      font-size: 0.7rem;
      color: var(--text-muted);
      margin-right: auto;
    }
    .close-btn {
      background: transparent;
      border: none;
      color: var(--text-secondary);
      font-size: 1.1rem;
      line-height: 1;
      cursor: pointer;
      padding: 0 4px;
    }
    .symbol-row {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: 10px;
    }
    .sym {
      font-weight: 700;
      font-size: 0.95rem;
    }
    .name {
      font-size: 0.72rem;
      color: var(--text-secondary);
    }
    .price-box {
      text-align: right;
      .ltp {
        font-weight: 600;
        font-size: 0.9rem;
      }
      .chg {
        font-size: 0.74rem;
        &.pos { color: var(--bull); }
        &.neg { color: var(--bear); }
      }
    }
    .reason {
      margin-top: 8px;
      font-size: 0.75rem;
      color: var(--text-secondary);
      line-height: 1.35;
    }
    .toast-foot {
      margin-top: 10px;
      display: flex;
      justify-content: space-between;
      align-items: center;
      .score {
        font-size: 0.74rem;
        color: var(--text-muted);
      }
    }
    .inspect-btn {
      background: var(--bg-elevated);
      border: 1px solid var(--border-strong);
      color: var(--accent-blue);
      border-radius: 6px;
      padding: 4px 10px;
      font-size: 0.74rem;
      font-weight: 600;
      cursor: pointer;
    }
  `]
})
export class AlertPopupsComponent {
  readonly alertHub = inject(AlertHubService);
  readonly inspectStock = output<string>();

  categoryLabel(alert: StockAlert): string {
    return CATEGORY_LABELS[alert.category];
  }

  toastClass(alert: StockAlert): string {
    if (alert.category === 'StrongBuy' || alert.category === 'Buy') return 'bull';
    if (alert.category === 'StrongSell' || alert.category === 'Sell') return 'bear';
    return '';
  }
}
