using System.Net.Http;
using System.Text;
using System.Text.Json;
using GulpoCctv.Models;

namespace GulpoCctv.Services;

/// <summary>
/// 김포시 교통정보센터(its.gimpo.go.kr)에서 걸포동 주변 실시간 CCTV 목록을 조회하는 서비스.
/// </summary>
public sealed class GimpoCctvService
{
    private const string GimpoCctvListEndpoint = "https://its.gimpo.go.kr/traf/selectMainCCTVList.do";

    // 걸포동 중심 좌표 (걸포사거리 ~ 걸포북변역 일대)
    private const double GeolpoCenterLat = 37.6315;
    private const double GeolpoCenterLon = 126.7080;

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(6)
    };

    /// <summary>
    /// 초기 실행 시 즉시 로드할 실시간 CCTV 4곳 (상단: 걸포동 2곳, 하단: 풍무동 2곳).
    /// </summary>
    public static IReadOnlyList<CctvCamera> GetDefaultFourCameras() =>
    [
        new("CCTV049", "걸포사거리", "북변동 657-9", "https://gimpo.cctvstream.net:8443/c048/playlist.m3u8", 37.630428, 126.710930, 0.28),
        new("CCTV036", "북변사거리", "걸포동 340-2", "https://gimpo.cctvstream.net:8443/c035/playlist.m3u8", 37.631191, 126.702866, 0.45),
        new("CCTV041", "유현사거리", "풍무동 762", "https://gimpo.cctvstream.net:8443/c040/playlist.m3u8", 37.596117, 126.721887, 4.12),
        new("CCTV040", "풍무사거리", "풍무동 115-7", "https://gimpo.cctvstream.net:8443/c039/playlist.m3u8", 37.606411, 126.722656, 3.07),
    ];

    /// <summary>
    /// 오프라인/네트워크 지연 시 사용할 걸포동 인근 CCTV 기본 후보 목록.
    /// </summary>
    public static IReadOnlyList<CctvCamera> GetFallbackNearbyCameras() =>
    [
        new("CCTV049", "걸포사거리", "북변동 657-9", "https://gimpo.cctvstream.net:8443/c048/playlist.m3u8", 37.630428, 126.710930, 0.28),
        new("CCTV036", "북변사거리", "걸포동 340-2", "https://gimpo.cctvstream.net:8443/c035/playlist.m3u8", 37.631191, 126.702866, 0.45),
        new("CCTV028", "서촌교인근", "걸포동 4-220", "https://gimpo.cctvstream.net:8443/c027/playlist.m3u8", 37.638981, 126.703246, 0.93),
        new("CCTV104", "북변IC(북변교)_강화방향", "걸포동 908-3", "https://gimpo.cctvstream.net:8443/v2/n081/playlist.m3u8", 37.637312, 126.715791, 0.94),
        new("CCTV039", "북변IC(북변교)", "걸포동 907-4", "https://gimpo.cctvstream.net:8443/c038/playlist.m3u8", 37.637205, 126.716072, 0.95),
        new("CCTV103", "북변IC(북변교)_한강로방향", "걸포동 908-3", "https://gimpo.cctvstream.net:8443/v2/n080/playlist.m3u8", 37.637379, 126.716166, 0.97),
        new("CCTV037", "한국통신삼거리", "사우동 930-6", "https://gimpo.cctvstream.net:8443/c036/playlist.m3u8", 37.622223, 126.714966, 1.20),
        new("CCTV050", "구두물삼거리", "감정동 502-31", "https://gimpo.cctvstream.net:8443/c049/playlist.m3u8", 37.625240, 126.696571, 1.22),
        new("CCTV035", "인천송포간 나진육교", "운양동 213-5", "https://gimpo.cctvstream.net:8443/c034/playlist.m3u8", 37.636772, 126.692749, 1.46),
        new("CCTV001", "김포레코파크앞", "걸포동 2-307", "https://gimpo.cctvstream.net:8443/c001/playlist.m3u8", 37.646105, 126.707712, 1.62),
        new("CCTV029", "감정1교앞", "감정동 382-5", "https://gimpo.cctvstream.net:8443/c028/playlist.m3u8", 37.626224, 126.686041, 2.02),
        new("CCTV045", "사우아이파크정문앞", "사우동 166-5", "https://gimpo.cctvstream.net:8443/c044/playlist.m3u8", 37.620022, 126.727764, 2.16),
        new("CCTV041", "유현사거리", "풍무동 762", "https://gimpo.cctvstream.net:8443/c040/playlist.m3u8", 37.596117, 126.721887, 4.12),
        new("CCTV040", "풍무사거리", "풍무동 115-7", "https://gimpo.cctvstream.net:8443/c039/playlist.m3u8", 37.606411, 126.722656, 3.07),
        new("CCTV044", "풍무역2번출구앞", "풍무동 249-5", "https://gimpo.cctvstream.net:8443/c043/playlist.m3u8", 37.612759, 126.731790, 2.95),
        new("CCTV043", "새장터공원사거리", "풍무동 368-11", "https://gimpo.cctvstream.net:8443/c042/playlist.m3u8", 37.606664, 126.730970, 3.41),
    ];

    /// <summary>
    /// 김포시 교통정보센터 API에서 실시간 CCTV 목록을 가져와 걸포동 반경 가까운 순으로 정렬해 반환합니다.
    /// </summary>
    public async Task<IReadOnlyList<CctvCamera>> FetchNearbyCamerasAsync(int maxCount = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new StringContent("{}", Encoding.UTF8, "application/json");
            using var response = await Http.PostAsync(GimpoCctvListEndpoint, content, cancellationToken);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!doc.RootElement.TryGetProperty("resultList", out var listElement) ||
                listElement.ValueKind != JsonValueKind.Array)
            {
                return GetFallbackNearbyCameras();
            }

            var cameras = new List<CctvCamera>();
            foreach (var item in listElement.EnumerateArray())
            {
                var streamUrl = GetString(item, "STRM_HTTP_ADDR");
                if (string.IsNullOrWhiteSpace(streamUrl) || !streamUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var lat = GetDouble(item, "Y_CRDN");
                var lon = GetDouble(item, "X_CRDN");
                var distKm = CalculateApproxKm(GeolpoCenterLat, GeolpoCenterLon, lat, lon);

                cameras.Add(new CctvCamera(
                    Id: GetString(item, "CTLR_ID"),
                    Name: GetString(item, "LOC_NAME"),
                    Address: GetString(item, "LOC_ADDR"),
                    StreamUrl: streamUrl,
                    Latitude: lat,
                    Longitude: lon,
                    DistanceKm: Math.Round(distKm, 2)));
            }

            if (cameras.Count == 0)
            {
                return GetFallbackNearbyCameras();
            }

            return cameras
                .OrderBy(c => c.DistanceKm)
                .Take(maxCount)
                .ToList();
        }
        catch
        {
            return GetFallbackNearbyCameras();
        }
    }

    private static string GetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? string.Empty
            : string.Empty;

    private static double GetDouble(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number
            ? v.GetDouble()
            : 0.0;

    private static double CalculateApproxKm(double lat1, double lon1, double lat2, double lon2)
    {
        var dy = (lat2 - lat1) * 111.0;
        var dx = (lon2 - lon1) * 88.0;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
