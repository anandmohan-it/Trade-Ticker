namespace TradeTicker.Contracts.Models;

public sealed record NiftyStockDefinition(
    string Symbol,
    string CompanyName,
    string Sector,
    bool IsCustom = false);

/// <summary>
/// Nifty 100 NSE constituents for trade recommendation analysis.
/// </summary>
public static class Nifty100Universe
{
    public static readonly IReadOnlyList<NiftyStockDefinition> Stocks =
    [
        // Energy & Utilities (12)
        new("RELIANCE", "Reliance Industries Ltd.", "Energy"),
        new("ONGC", "Oil & Natural Gas Corporation Ltd.", "Energy"),
        new("BPCL", "Bharat Petroleum Corporation Ltd.", "Energy"),
        new("IOC", "Indian Oil Corporation Ltd.", "Energy"),
        new("GAIL", "GAIL (India) Ltd.", "Energy"),
        new("NTPC", "NTPC Ltd.", "Utilities"),
        new("POWERGRID", "Power Grid Corporation of India Ltd.", "Utilities"),
        new("TATAPOWER", "Tata Power Company Ltd.", "Utilities"),
        new("ADANIGREEN", "Adani Green Energy Ltd.", "Utilities"),
        new("ADANIPOWER", "Adani Power Ltd.", "Utilities"),
        new("ADANIENSOL", "Adani Energy Solutions Ltd.", "Utilities"),
        new("JSWENERGY", "JSW Energy Ltd.", "Utilities"),

        // IT & Technology (7)
        new("TCS", "Tata Consultancy Services Ltd.", "IT"),
        new("INFY", "Infosys Ltd.", "IT"),
        new("HCLTECH", "HCL Technologies Ltd.", "IT"),
        new("WIPRO", "Wipro Ltd.", "IT"),
        new("TECHM", "Tech Mahindra Ltd.", "IT"),
        new("LTIM", "LTIMindtree Ltd.", "IT"),
        new("NAUKRI", "Info Edge (India) Ltd.", "IT"),

        // Banking & Financial Services (24)
        new("HDFCBANK", "HDFC Bank Ltd.", "Financial Services"),
        new("ICICIBANK", "ICICI Bank Ltd.", "Financial Services"),
        new("SBIN", "State Bank of India", "Financial Services"),
        new("KOTAKBANK", "Kotak Mahindra Bank Ltd.", "Financial Services"),
        new("AXISBANK", "Axis Bank Ltd.", "Financial Services"),
        new("INDUSINDBK", "IndusInd Bank Ltd.", "Financial Services"),
        new("BANKBARODA", "Bank of Baroda", "Financial Services"),
        new("PNB", "Punjab National Bank", "Financial Services"),
        new("CANBK", "Canara Bank", "Financial Services"),
        new("BAJFINANCE", "Bajaj Finance Ltd.", "Financial Services"),
        new("BAJAJFINSV", "Bajaj Finserv Ltd.", "Financial Services"),
        new("JIOFIN", "Jio Financial Services Ltd.", "Financial Services"),
        new("CHOLAFIN", "Cholamandalam Investment & Finance Co. Ltd.", "Financial Services"),
        new("SHRIRAMFIN", "Shriram Finance Ltd.", "Financial Services"),
        new("PFC", "Power Finance Corporation Ltd.", "Financial Services"),
        new("RECLTD", "REC Ltd.", "Financial Services"),
        new("HDFCLIFE", "HDFC Life Insurance Company Ltd.", "Financial Services"),
        new("SBILIFE", "SBI Life Insurance Company Ltd.", "Financial Services"),
        new("ICICIGI", "ICICI Lombard General Insurance Co. Ltd.", "Financial Services"),
        new("ICICIPRULI", "ICICI Prudential Life Insurance Co. Ltd.", "Financial Services"),
        new("LICI", "Life Insurance Corporation of India", "Financial Services"),
        new("BAJAJHLDNG", "Bajaj Holdings & Investment Ltd.", "Financial Services"),
        new("MUTHOOTFIN", "Muthoot Finance Ltd.", "Financial Services"),
        new("IRFC", "Indian Railway Finance Corporation Ltd.", "Financial Services"),

        // Automobiles & Auto Ancillaries (9)
        new("MARUTI", "Maruti Suzuki India Ltd.", "Automobile"),
        new("M&M", "Mahindra & Mahindra Ltd.", "Automobile"),
        new("TATAMOTORS", "Tata Motors Ltd.", "Automobile"),
        new("BAJAJ-AUTO", "Bajaj Auto Ltd.", "Automobile"),
        new("EICHERMOT", "Eicher Motors Ltd.", "Automobile"),
        new("HEROMOTOCO", "Hero MotoCorp Ltd.", "Automobile"),
        new("TVSMOTOR", "TVS Motor Company Ltd.", "Automobile"),
        new("BOSCHLTD", "Bosch Ltd.", "Automobile"),
        new("MOTHERSON", "Samvardhana Motherson International Ltd.", "Automobile"),

        // FMCG, Consumer Durables & Retail (16)
        new("HINDUNILVR", "Hindustan Unilever Ltd.", "FMCG"),
        new("ITC", "ITC Ltd.", "FMCG"),
        new("NESTLEIND", "Nestle India Ltd.", "FMCG"),
        new("BRITANNIA", "Britannia Industries Ltd.", "FMCG"),
        new("TATACONSUM", "Tata Consumer Products Ltd.", "FMCG"),
        new("DABUR", "Dabur India Ltd.", "FMCG"),
        new("GODREJCP", "Godrej Consumer Products Ltd.", "FMCG"),
        new("MARICO", "Marico Ltd.", "FMCG"),
        new("COLPAL", "Colgate-Palmolive (India) Ltd.", "FMCG"),
        new("VBL", "Varun Beverages Ltd.", "FMCG"),
        new("UNITDSPR", "United Spirits Ltd.", "FMCG"),
        new("TITAN", "Titan Company Ltd.", "Consumer Durables"),
        new("ASIANPAINT", "Asian Paints Ltd.", "Consumer Durables"),
        new("HAVELLS", "Havells India Ltd.", "Consumer Durables"),
        new("TRENT", "Trent Ltd.", "Retail"),
        new("DMART", "Avenue Supermarts Ltd.", "Retail"),

        // Pharma & Healthcare (9)
        new("SUNPHARMA", "Sun Pharmaceutical Industries Ltd.", "Healthcare"),
        new("CIPLA", "Cipla Ltd.", "Healthcare"),
        new("DRREDDY", "Dr. Reddy's Laboratories Ltd.", "Healthcare"),
        new("DIVISLAB", "Divi's Laboratories Ltd.", "Healthcare"),
        new("APOLLOHOSP", "Apollo Hospitals Enterprise Ltd.", "Healthcare"),
        new("TORNTPHARM", "Torrent Pharmaceuticals Ltd.", "Healthcare"),
        new("ZYDUSLIFE", "Zydus Lifesciences Ltd.", "Healthcare"),
        new("LUPIN", "Lupin Ltd.", "Healthcare"),
        new("MAXHEALTH", "Max Healthcare Institute Ltd.", "Healthcare"),

        // Metals, Mining & Cement (10)
        new("TATASTEEL", "Tata Steel Ltd.", "Metals"),
        new("JSWSTEEL", "JSW Steel Ltd.", "Metals"),
        new("HINDALCO", "Hindalco Industries Ltd.", "Metals"),
        new("VEDL", "Vedanta Ltd.", "Metals"),
        new("JINDALSTEL", "Jindal Steel & Power Ltd.", "Metals"),
        new("COALINDIA", "Coal India Ltd.", "Metals"),
        new("ULTRACEMCO", "UltraTech Cement Ltd.", "Construction Materials"),
        new("GRASIM", "Grasim Industries Ltd.", "Construction Materials"),
        new("AMBUJACEM", "Ambuja Cements Ltd.", "Construction Materials"),
        new("SHREECEM", "Shree Cement Ltd.", "Construction Materials"),

        // Industrials, Capital Goods, Defence, Infra & Aviation (8)
        new("LT", "Larsen & Toubro Ltd.", "Capital Goods"),
        new("SIEMENS", "Siemens Ltd.", "Capital Goods"),
        new("ABB", "ABB India Ltd.", "Capital Goods"),
        new("HAL", "Hindustan Aeronautics Ltd.", "Defence"),
        new("BEL", "Bharat Electronics Ltd.", "Defence"),
        new("BHEL", "Bharat Heavy Electricals Ltd.", "Capital Goods"),
        new("ADANIPORTS", "Adani Ports and Special Economic Zone Ltd.", "Infrastructure"),
        new("INDIGO", "InterGlobe Aviation Ltd.", "Aviation"),

        // Telecom, Chemicals, Realty & Diversified (5)
        new("BHARTIARTL", "Bharti Airtel Ltd.", "Telecom"),
        new("PIDILITIND", "Pidilite Industries Ltd.", "Chemicals"),
        new("DLF", "DLF Ltd.", "Realty"),
        new("LODHA", "Macrotech Developers Ltd.", "Realty"),
        new("ADANIENT", "Adani Enterprises Ltd.", "Diversified")
    ];
}
