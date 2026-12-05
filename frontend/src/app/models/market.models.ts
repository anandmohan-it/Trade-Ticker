export type RecommendationCategory =
  | 'StrongBuy'
  | 'Buy'
  | 'Neutral'
  | 'Sell'
  | 'StrongSell';

export type WindowSignal = 'Bullish' | 'Neutral' | 'Bearish';

export interface NiftyStockDefinition {
  symbol: string;
  companyName: string;
  sector: string;
  isCustom: boolean;
}

export interface AddCustomStockRequest {
  symbol: string;
  companyName?: string | null;
  sector?: string | null;
}

export interface SymbolSuggestion {
  symbol: string;
  companyName: string;
  sector: string;
  exchange: string;
  inWatchlist: boolean;
}

export interface SessionWindowMetric {
  sessionCount: number;
  sma: number;
  priceVsSmaPct: number;
  returnPct: number;
  periodHigh: number;
  periodLow: number;
  positionInRangePct: number;
  averageVolume: number;
  volumeRatio: number;
  signal: WindowSignal;
}

export interface StockRecommendation {
  symbol: string;
  companyName: string;
  sector: string;
  isCustom: boolean;
  exchange: string;
  dataSource: string;
  lastPrice: number;
  previousClose: number;
  dayChangePct: number;
  rsi14: number;
  todayVolume: number;
  todayVolumeRatio: number;
  buyOrderPct: number;
  sellOrderPct: number;
  orderFlowSource: string;
  todayScore: number;
  todayCategory: RecommendationCategory;
  compositeScore: number;
  category: RecommendationCategory;
  matchedSignals: string[];
  sessionWindows: SessionWindowMetric[];
  evaluatedAtUtc: string;
}

export interface Candle {
  date: string;
  open: number;
  high: number;
  low: number;
  close: number;
  volume: number;
}

export interface StockDetailResponse {
  recommendation: StockRecommendation;
  candles: Candle[];
}

export interface RecommendationScanSummary {
  totalEvaluated: number;
  strongBuyCount: number;
  buyCount: number;
  neutralCount: number;
  sellCount: number;
  strongSellCount: number;
  alertsTriggered: number;
  scannedAtUtc: string;
  recommendations: StockRecommendation[];
}

export interface StockAlert {
  alertId: string;
  symbol: string;
  companyName: string;
  sector: string;
  lastPrice: number;
  dayChangePct: number;
  compositeScore: number;
  category: RecommendationCategory;
  reasonSummary: string;
  triggeredAtUtc: string;
}

export const CATEGORY_LABELS: Record<RecommendationCategory, string> = {
  StrongBuy: 'Strong Buy',
  Buy: 'Buy',
  Neutral: 'Neutral',
  Sell: 'Sell',
  StrongSell: 'Strong Sell'
};

export const ALL_CATEGORIES: RecommendationCategory[] = [
  'StrongBuy',
  'Buy',
  'Neutral',
  'Sell',
  'StrongSell'
];

export const WATCHABLE_CATEGORIES: RecommendationCategory[] = [
  'StrongBuy',
  'Buy',
  'Sell',
  'StrongSell'
];
