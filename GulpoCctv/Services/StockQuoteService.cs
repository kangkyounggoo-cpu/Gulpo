using System.Net.Http;
using System.Text.Json;

namespace GulpoCctv.Services;

public sealed record StockQuote(
    string Code,
    string Name,
    string Price,
    string Change,
    string RatioText,
    string Direction) // "RISING" | "FALLING" | "UNCHANGED"
{
    public string FormattedChange => Direction switch
    {
        "RISING" => $"▲ {Change} (+{RatioText}%)",
        "FALLING" => $"▼ {Change.TrimStart('-')} ({RatioText}%)",
        _ => $"- 0 (0.00%)"
    };
}

/// <summary>
/// 네이버 금융 실시간 시세 API에서 18개 관심 종목/ETF 현재가를 조회합니다.
/// </summary>
public sealed class StockQuoteService
{
    public static readonly string[] WatchlistCodes =
    [
        "005935", // 삼성전자우
        "005930", // 삼성전자
        "010120", // LS ELECTRIC
        "030200", // KT
        "000660", // SK하이닉스
        "006400", // 삼성SDI
        "0219E0", // KODEX 200커버드콜액티브
        "000270", // 기아
        "379800", // KODEX 미국S&P500
        "379810", // KODEX 미국나스닥100
        "472150", // TIGER 배당커버드콜액티브
        "441640", // KODEX 미국배당커버드콜액티브
        "368590", // RISE 미국나스닥100
        "0162Z0", // RISE 삼성전자SK하이닉스채권혼합50
        "438080", // ACE 미국S&P500미국채혼합50액티브
        "438100", // ACE 미국나스닥100미국채혼합50액티브
        "490490", // SOL 미국배당미국채혼합50
        "458730", // TIGER 미국배당다우존스
    ];

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(6)
    };

    public async Task<IReadOnlyList<StockQuote>> FetchQuotesAsync(CancellationToken cancellationToken = default)
    {
        var url = $"https://polling.finance.naver.com/api/realtime/domestic/stock/{string.Join(",", WatchlistCodes)}";
        using var res = await Http.GetAsync(url, cancellationToken);
        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!doc.RootElement.TryGetProperty("datas", out var datas) || datas.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<StockQuote>();
        foreach (var item in datas.EnumerateArray())
        {
            var code = GetStr(item, "itemCode");
            var name = GetStr(item, "stockName");
            var price = GetStr(item, "closePrice");
            var change = GetStr(item, "compareToPreviousClosePrice");
            var ratio = GetStr(item, "fluctuationsRatio");
            var dir = "UNCHANGED";
            if (item.TryGetProperty("compareToPreviousPrice", out var cmp) &&
                cmp.TryGetProperty("name", out var dirProp) &&
                dirProp.ValueKind == JsonValueKind.String)
            {
                dir = dirProp.GetString() ?? "UNCHANGED";
            }

            list.Add(new StockQuote(code, name, price, change, ratio, dir));
        }

        return list;
    }

    private static string GetStr(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? string.Empty
            : string.Empty;
}
