# Trade-Ticker — Nifty 100 Multi-Session Trade Recommender (Indian Stock Market)

A microservices-based Indian stock market (NSE Nifty 100) trade recommendation platform built with **.NET 10 Core Web APIs** and **Angular 22**.

## Architecture

### Backend (`backend/` — `.NET 10` / `net10.0`)
- **`TradeTicker.Contracts`** (`src/Shared/TradeTicker.Contracts`): Shared DTOs, enums (`StrongBuy`, `Buy`, `Neutral`, `Sell`, `StrongSell`), and the 100-stock NSE Nifty 100 universe (`Nifty100Universe`).
- **`MarketData.Api`** (`src/Services/MarketData.Api`, port `5101`):
  - Fetches daily OHLCV candles for NSE `.NS` symbols via Yahoo Finance Chart API (`3mo`/`6mo`, `1d`) with `IMemoryCache` and throttled batch concurrency.
  - Enriches/validates live NSE quotes from Google Finance (`https://www.google.com/finance/quote/{SYMBOL}:NSE`).
- **`Recommendation.Api`** (`src/Services/Recommendation.Api`, port `5102`):
  - Evaluates every Nifty 100 share across **5, 10, 15, 20, 25, and 30 trading sessions** (SMA, Price vs SMA %, Session Return %, Period High/Low position, Volume Ratio, 14-session RSI, and composite score `-100..+100`).
  - Runs a background scanner (`Nifty100ScannerHostedService`) and pushes category matches to `Notification.Api`.
- **`Notification.Api`** (`src/Services/Notification.Api`, port `5103`):
  - Hosts SignalR hub `/hubs/alerts` (`AlertsHub`) to stream real-time `StockAlertDto` popup notifications.
- **`ApiGateway`** (`src/Gateway/ApiGateway`, port `5100`):
  - YARP Reverse Proxy routing `/api/market/*`, `/api/recommendations/*`, `/api/notifications/*`, and WebSocket `/hubs/alerts/*`.

### Frontend (`frontend/` — Angular 22)
- Screener dashboard for Nifty 100 shares with category KPI filters, sector filter, and search.
- Interactive candlestick + volume + toggleable **5D / 10D / 15D / 20D / 25D / 30D SMA** chart (`lightweight-charts`).
- Multi-session horizon breakdown bars and full 6-window metrics matrix.
- Configurable watched-category popup notifications over SignalR (`@microsoft/signalr`) with alert feed drawer and optional chime.

## Prerequisites & Running

1. **Install .NET 10 SDK** (backend targets `net10.0`) and **Node.js 22+**.
2. Build backend:
   ```powershell
   dotnet build backend/TradeTicker.sln
   ```
3. Run all services + Angular UI:
   ```powershell
   .\start-dev.ps1
   ```
   Or start services manually on ports `5101` (`MarketData.Api`), `5103` (`Notification.Api`), `5102` (`Recommendation.Api`), `5100` (`ApiGateway`), and run `npm start` inside `frontend/` (proxies `/api` and `/hubs` to `http://localhost:5100`).
