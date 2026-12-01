# Trade-Ticker — Indian Stock Market (Nifty 100+) Multi-Session Trade Recommender

A microservices-based Indian stock market (NSE) trade recommendation platform built with **.NET 9 Core Web APIs** (`net9.0`), **YARP Reverse Proxy**, **SignalR**, and **Angular 22**.

It evaluates **Nifty 100** constituents—plus any **custom NSE stocks** added by the user—across **5, 10, 15, 20, 25, and 30 trading sessions** combined with **today's intraday buy/sell order flow percentage and trade volume**, renders interactive candlestick + multi-SMA charts, and streams real-time **popup notifications** whenever a stock matches a watched recommendation category.

---

## System Architecture

```mermaid
flowchart LR
    UI["Angular 22 SPA (:4200)<br/>Signals · Lightweight Charts · SignalR Client"]
    GW["ApiGateway (:5100)<br/>YARP Reverse Proxy + CORS + WebSockets"]

    MD["MarketData.Api (:5101)<br/>IMemoryCache · SemaphoreSlim · StockUniverseStore"]
    REC["Recommendation.Api (:5102)<br/>SessionRecommendationEngine · Background Scanner"]
    NOTIF["Notification.Api (:5103)<br/>AlertsHub (/hubs/alerts) · AlertStore"]

    YF["Yahoo Finance (.NS)<br/>3mo/6mo Daily OHLCV + 1d 5m Intraday"]
    GF["Google Finance (:NSE)<br/>Live Quote Enrichment"]

    UI -->|"HTTP /api/* & WS /hubs/alerts"| GW
    GW -->|"/api/market/*"| MD
    GW -->|"/api/recommendations/*"| REC
    GW -->|"/api/notifications/* & /hubs/alerts/*"| NOTIF

    REC -->|"MarketDataClient"| MD
    REC -->|"NotificationClient (POST /publish)"| NOTIF
    NOTIF -.->|"SignalR ReceiveStockAlert"| GW

    MD --> YF
    MD --> GF
```

### Real-Time Scan & Popup Notification Flow

```mermaid
sequenceDiagram
    participant Scanner as Nifty100ScannerHostedService / UI
    participant Rec as Recommendation.Api
    participant Mkt as MarketData.Api
    participant Ext as Yahoo Finance (.NS) / Google (:NSE)
    participant Notif as Notification.Api (SignalR)
    participant UI as Angular AlertHubService

    Scanner->>Rec: Trigger Scan (or PeriodicTimer tick)
    Rec->>Mkt: GET /api/market/universe
    Rec->>Mkt: POST /api/market/candles/batch
    Mkt->>Ext: Throttled concurrent fetch (Daily + 5m Intraday)
    Ext-->>Mkt: OHLCV candles + 5m intervals
    Mkt-->>Rec: StockMarketSeriesDto[]
    Rec->>Rec: Evaluate 5/10/15/20/25/30D SMAs + Today Buy/Sell % & Volume
    alt Category matches watch list & changed (or forced)
        Rec->>Notif: POST /api/notifications/publish
        Notif-->>UI: SignalR "ReceiveStockAlert"
        UI-->>UI: Filter watched categories & display toast popup
    end
```

---

## Service Responsibilities & Repository Structure

| Component | Path | Port | Responsibility |
| :--- | :--- | :--- | :--- |
| **TradeTicker.Contracts** | `backend/src/Shared/TradeTicker.Contracts` | — | Shared immutable `record` DTOs, `RecommendationCategory` / `WindowSignal` enums, and the 100-stock [`Nifty100Universe`](backend/src/Shared/TradeTicker.Contracts/Models/Nifty100Universe.cs). |
| **ApiGateway** | `backend/src/Gateway/ApiGateway` | `5100` | Single entry point using **YARP (`Yarp.ReverseProxy`)** with WebSocket forwarding for SignalR and CORS for `http://localhost:4200`. |
| **MarketData.Api** | `backend/src/Services/MarketData.Api` | `5101` | Fetches NSE daily OHLCV and 5-minute intraday intervals from Yahoo Finance, enriches single-stock quotes from Google Finance, caches via `IMemoryCache`, and persists custom non-Nifty-100 NSE tickers in `custom-stocks.json`. |
| **Recommendation.Api** | `backend/src/Services/Recommendation.Api` | `5102` | Runs `SessionRecommendationEngine`, maintains evaluated snapshots in `RecommendationCoordinator`, executes periodic scans via `Nifty100ScannerHostedService`, and dispatches alerts. |
| **Notification.Api** | `backend/src/Services/Notification.Api` | `5103` | Hosts SignalR `AlertsHub` (`/hubs/alerts`) and maintains a bounded in-memory ring buffer (`AlertStore`) of the latest 100 alerts. |
| **Angular UI** | `frontend/` | `4200` | Standalone Angular 22 dashboard with `lightweight-charts` v5 candlesticks + 5–30D SMA overlays, today's buy/sell order flow bars, custom stock manager, and SignalR popup toasts. |

---

## Recommendation & Scoring Methodology

`SessionRecommendationEngine` combines **multi-horizon trend analysis** with **today's intraday buy/sell order flow and trade volume**:

1. **Multi-Session Windows (`5, 10, 15, 20, 25, 30` trading sessions)** — *65% weight*:
   - Computes Simple Moving Average (`Sma`), `PriceVsSmaPct`, `ReturnPct`, `PeriodHigh` / `PeriodLow`, `PositionInRangePct`, `AverageVolume`, `VolumeRatio`, and per-window `WindowSignal` (`Bullish`, `Neutral`, `Bearish`).
   - Adds trend-alignment bonuses across all 6 windows, 30-session breakout/breakdown position, and 14-session RSI momentum.
2. **Today's Intraday Buy/Sell Order % & Trade Volume** — *35% weight*:
   - Extracts today's 5-minute NSE intervals (`range=1d&interval=5m`) in `YahooFinanceMarketProvider` (`Intraday5mFlow`) to classify buy-initiated vs. sell-initiated trade volume (`BuyOrderPct` vs. `SellOrderPct`) and compares `TodayVolume` against the 20-session average volume (`TodayVolumeRatio`).
   - Computes `TodayScore` (`-100..+100`) and `TodayCategory` by weighting net order imbalance `(BuyOrderPct - SellOrderPct)` by volume conviction (`0.75x` to `1.5x`).
3. **Overall Classification (`CompositeScore` `-100..+100`)**:
   - `>= 50.0` → **`StrongBuy`**
   - `>= 18.0` → **`Buy`**
   - `-18.0 < score < 18.0` → **`Neutral`**
   - `<= -18.0` → **`Sell`**
   - `<= -50.0` → **`StrongSell`**

---

## Design Patterns Followed

### Backend Patterns
- **API Gateway / Backend-for-Frontend Routing (`Yarp.ReverseProxy`)**: `ApiGateway` decouples the Angular client from internal service ports (`5101`–`5103`), centralizes CORS and WebSocket proxying, and presents a unified `/api/*` and `/hubs/*` surface.
- **Shared Contracts Pattern**: `TradeTicker.Contracts` defines the canonical schema (`StockMarketSeriesDto`, `StockRecommendationDto`, `StockAlertDto`, `NiftyStockDefinition`) shared across services to prevent contract drift.
- **Provider / Adapter Pattern**: `YahooFinanceMarketProvider` and `GoogleFinanceQuoteProvider` encapsulate external HTTP endpoints, HTML/JSON parsing, and NSE symbol formatting (`.NS` / `:NSE`) so upstream data source changes stay isolated from business logic.
- **Coordinator / Facade Pattern**:
  - `MarketDataService` coordinates cache lookups, concurrent daily + intraday fetching, optional Google Finance quote enrichment, and custom ticker validation.
  - `RecommendationCoordinator` orchestrates universe fetching, batch evaluation, filtering, and alert publishing.
- **Typed HTTP Client Pattern**: `MarketDataClient` and `NotificationClient` use `AddHttpClient<T>()` with configured base addresses and per-client timeouts instead of ad-hoc `HttpClient` instantiation.
- **Cache-Aside & Throttled Fan-Out Pattern**: `MarketDataService` checks `IMemoryCache` (configurable TTL, default `120s`) before hitting external APIs and uses `SemaphoreSlim` (`MaxConcurrentFetches: 8`) to bound parallel requests across 100+ stocks.
- **Publish/Subscribe over WebSockets (Observer Pattern)**: `Notification.Api` decouples alert generation from UI presentation using SignalR (`AlertsHub` pushing `ReceiveStockAlert` events).
- **Hosted Background Worker Pattern**: `Nifty100ScannerHostedService` derives from `BackgroundService` and uses `PeriodicTimer` for scheduled market scans without blocking HTTP request threads.

### Frontend Patterns (Angular 22)
- **Reactive State with Angular Signals**: Uses `signal()`, `computed()`, and `effect()` across `App`, `AlertHubService`, and `StockChartComponent` for fine-grained reactivity without manual subscription boilerplate.
- **Smart / Presentational Component Split**: `App` coordinates API calls and filters, while `StockChartComponent` (TradingView `lightweight-charts`) and `AlertPopupsComponent` are focused, standalone UI components driven by `input()` / `output()`.
- **Service Layer Abstraction**: `TradeApiService` encapsulates REST calls and `AlertHubService` manages SignalR lifecycle, reconnection (`withAutomaticReconnect`), watched-category filtering, toast timers, and Web Audio notifications.
- **Dev Proxy Pattern**: `frontend/proxy.conf.json` forwards `/api` and WebSocket `/hubs` traffic to `ApiGateway` (`http://localhost:5100`), avoiding hardcoded environment URLs in components.

---

## Architectural & Engineering Principles

- **Single Responsibility Principle (SRP)**: Market data ingestion (`MarketData.Api`), quantitative scoring (`Recommendation.Api`), real-time alerting (`Notification.Api`), and edge routing (`ApiGateway`) live in independently deployable services.
- **Dependency Inversion & Externalized Configuration**: Services depend on injected abstractions and `IConfiguration` (`appsettings.json` controls ports, cache TTL, concurrency limits, scanner intervals, and internal service URLs).
- **Immutability & Cross-Stack Type Safety**: Backend DTOs use C# `sealed record` types with `JsonStringEnumConverter`, mirrored by strict TypeScript interfaces in `frontend/src/app/models/market.models.ts`.
- **Thread Safety & Concurrency Hygiene**:
  - `ConcurrentDictionary` and `SemaphoreSlim` protect recommendation caches and prevent overlapping scans.
  - `ConcurrentQueue` bounded to 100 entries prevents unbounded memory growth in `AlertStore`.
  - `System.Threading.Lock` guards `custom-stocks.json` persistence in `StockUniverseStore`.
- **Resilience & Graceful Degradation**:
  - If today's 5-minute intraday series is unavailable, `YahooFinanceMarketProvider` falls back to `DailyCandleFallback` using the latest daily bar.
  - Google Finance quote failures are caught and logged at debug level without failing OHLCV or recommendation calculations.
  - SignalR uses automatic reconnect backoff (`0s`, `2s`, `5s`, `10s`).
- **Alert Deduplication**: `RecommendationCoordinator` tracks `_lastAlertedCategory` per symbol so repeated background scans do not spam duplicate popup notifications unless the stock's category changes or `forceAlerts=true` is requested.

---

## Key API Endpoints (via Gateway `:5100`)

| Method & Path | Target Service | Description |
| :--- | :--- | :--- |
| `GET /api/market/universe` | `MarketData.Api` | Returns Nifty 100 + user-added custom NSE stocks |
| `POST /api/market/universe/custom` | `MarketData.Api` | Validates `{ symbol, companyName?, sector? }` live on NSE and persists it |
| `DELETE /api/market/universe/custom/{symbol}` | `MarketData.Api` | Removes a custom stock |
| `GET /api/market/candles/{symbol}` | `MarketData.Api` | Returns daily OHLCV candles, intraday 5m flow, and optional Google quote enrichment |
| `GET /api/recommendations` | `Recommendation.Api` | Returns evaluated summary (`?category=&sector=&search=`) |
| `GET /api/recommendations/{symbol}` | `Recommendation.Api` | Detailed 5/10/15/20/25/30-session metrics, today's order flow, and candles |
| `POST /api/recommendations/scan` | `Recommendation.Api` | Triggers live scan (`?forceAlerts=true&watchCategories=StrongBuy,StrongSell`) |
| `GET /api/notifications/recent` | `Notification.Api` | Fetches recent triggered alerts |
| `POST /api/notifications/test` | `Notification.Api` | Broadcasts a sample SignalR popup alert |
| `WS /hubs/alerts` | `Notification.Api` | SignalR hub emitting `ReceiveStockAlert` |

---

## Prerequisites & Running Locally

1. **Install Prerequisites**:
   - **.NET 9 SDK** (`9.0+`)
   - **Node.js 22+** and **npm 10+**
2. **Build & Test**:
   ```powershell
   dotnet build backend/TradeTicker.sln
   cd frontend
   npm install
   npm run build
   npm test -- --watch=false
   ```
3. **Run All Services + UI**:
   From the repository root:
   ```powershell
   .\start-dev.ps1
   ```
   Or launch each service manually on ports `5101` (`MarketData.Api`), `5103` (`Notification.Api`), `5102` (`Recommendation.Api`), `5100` (`ApiGateway`), and run `npm start` inside `frontend/`. Then open **`http://localhost:4200`**.
