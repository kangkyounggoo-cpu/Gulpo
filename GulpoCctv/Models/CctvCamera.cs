namespace GulpoCctv.Models;

/// <summary>
/// 김포시 교통정보센터 실시간 CCTV 카메라 메타데이터 모델.
/// </summary>
public sealed record CctvCamera(
    string Id,
    string Name,
    string Address,
    string StreamUrl,
    double Latitude,
    double Longitude,
    double DistanceKm)
{
    public string DisplayName => string.IsNullOrWhiteSpace(Address)
        ? Name
        : $"{Name} ({Address})";

    public override string ToString() => DisplayName;
}
