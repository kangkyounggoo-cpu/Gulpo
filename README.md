# Gulpo Traffic CCTV & Weather Dashboard

김포시 걸포동 주변 실시간 교통 CCTV 4곳(2×2)과 걸포동 날씨를 한눈에 보는 대시보드 프로젝트입니다.

## 프로젝트 구성

### 1. `GulpoCctv/` — Windows 데스크톱 버전 (C# WPF · .NET 8.0)
- **좌측 2/3**: 걸포동 주변 김포시 교통정보센터(`its.gimpo.go.kr`) 실시간 HLS CCTV 4곳 (2×2 4분할, WebView2 + `hls.js`)
- **우측 1/3**: 네이버 날씨 모바일 뷰(`weather.naver.com/today/02570102`, 기본값 김포시 걸포동)
- **빌드 / 실행**:
  ```powershell
  dotnet build GulpoCctv/GulpoCctv.csproj -c Release
  ```

### 2. `GulpoCctvWeb/` — 모바일·태블릿·웹 PWA 버전
- **좌측 2/3**: 걸포동 주변 실시간 HLS CCTV 4곳 (2×2 4분할, 카메라 전환, 비율 전환, 더블클릭 단독 확대)
- **우측 1/3**: 걸포동 실시간 기상·체감온도·습도·풍속·미세먼지/초미세먼지·시간대별/7일 예보(Open-Meteo) + 네이버 날씨 바로가기
- **PWA 지원**: Cloudflare Pages / Workers Static Assets / GitHub Pages 등에 정적 파일 그대로 업로드 가능하며, 안드로이드 크롬에서 **홈 화면에 추가**로 전체화면 앱처럼 실행할 수 있습니다.
