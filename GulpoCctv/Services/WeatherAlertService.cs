using System.Net.Http;
using System.Text.Json;

namespace GulpoCctv.Services;

/// <summary>
/// 걸포동 기상/미세먼지 주의 배지 및 김포시 도로 돌발정보 요약 서비스.
/// </summary>
public sealed class WeatherAlertService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    public async Task<string> FetchGeolpoAlertBadgeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            const string forecastUrl =
                "https://api.open-meteo.com/v1/forecast?latitude=37.6315&longitude=126.7080" +
                "&current=temperature_2m,weather_code&daily=precipitation_probability_max&timezone=Asia%2FSeoul&forecast_days=1";
            const string airUrl =
                "https://air-quality-api.open-meteo.com/v1/air-quality?latitude=37.6315&longitude=126.7080" +
                "&current=pm10,pm2_5&timezone=Asia%2FSeoul";

            var fTask = Http.GetStringAsync(forecastUrl, cancellationToken);
            var aTask = Http.GetStringAsync(airUrl, cancellationToken);
            await Task.WhenAll(fTask, aTask);

            var alerts = new List<string>();

            using (var fDoc = JsonDocument.Parse(fTask.Result))
            {
                var cur = fDoc.RootElement.GetProperty("current");
                var temp = cur.GetProperty("temperature_2m").GetDouble();
                var wCode = cur.GetProperty("weather_code").GetInt32();
                var pop = fDoc.RootElement.GetProperty("daily").GetProperty("precipitation_probability_max")[0].GetInt32();

                if (wCode is >= 51 and <= 99 || pop >= 60)
                    alerts.Add($"☔ 강수주의 ({pop}%)");
                if (temp <= -10)
                    alerts.Add($"❄️ 한파주의 ({temp:0.#}°C)");
                else if (temp >= 33)
                    alerts.Add($"🔥 폭염주의 ({temp:0.#}°C)");
            }

            using (var aDoc = JsonDocument.Parse(aTask.Result))
            {
                var cur = aDoc.RootElement.GetProperty("current");
                var pm10 = cur.TryGetProperty("pm10", out var p10) && p10.ValueKind == JsonValueKind.Number ? p10.GetDouble() : 0;
                var pm25 = cur.TryGetProperty("pm2_5", out var p25) && p25.ValueKind == JsonValueKind.Number ? p25.GetDouble() : 0;

                if (pm10 > 80 || pm25 > 35)
                    alerts.Add($"😷 미세먼지 나쁨 (PM10 {pm10:0} / PM2.5 {pm25:0})");
            }

            return alerts.Count > 0 ? string.Join(" · ", alerts) : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}
