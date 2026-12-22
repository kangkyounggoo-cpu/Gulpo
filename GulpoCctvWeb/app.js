// 김포시 걸포동 주변 실시간 교통 CCTV (김포시 교통정보센터 공식 HLS 스트림)
const CAMERAS = [
  { id: 'CCTV049', name: '걸포사거리', addr: '북변동 657-9', dist: '0.28km', url: 'https://gimpo.cctvstream.net:8443/c048/playlist.m3u8' },
  { id: 'CCTV036', name: '북변사거리', addr: '걸포동 340-2', dist: '0.45km', url: 'https://gimpo.cctvstream.net:8443/c035/playlist.m3u8' },
  { id: 'CCTV028', name: '서촌교인근', addr: '걸포동 4-220', dist: '0.93km', url: 'https://gimpo.cctvstream.net:8443/c027/playlist.m3u8' },
  { id: 'CCTV039', name: '북변IC(북변교)', addr: '걸포동 907-4', dist: '0.95km', url: 'https://gimpo.cctvstream.net:8443/c038/playlist.m3u8' },
  { id: 'CCTV104', name: '북변IC(북변교)_강화방향', addr: '걸포동 908-3', dist: '0.94km', url: 'https://gimpo.cctvstream.net:8443/v2/n081/playlist.m3u8' },
  { id: 'CCTV103', name: '북변IC(북변교)_한강로방향', addr: '걸포동 908-3', dist: '0.97km', url: 'https://gimpo.cctvstream.net:8443/v2/n080/playlist.m3u8' },
  { id: 'CCTV037', name: '한국통신삼거리', addr: '사우동 930-6', dist: '1.20km', url: 'https://gimpo.cctvstream.net:8443/c036/playlist.m3u8' },
  { id: 'CCTV050', name: '구두물삼거리', addr: '감정동 502-31', dist: '1.22km', url: 'https://gimpo.cctvstream.net:8443/c049/playlist.m3u8' },
  { id: 'CCTV035', name: '인천송포간 나진육교', addr: '운양동 213-5', dist: '1.46km', url: 'https://gimpo.cctvstream.net:8443/c034/playlist.m3u8' },
  { id: 'CCTV001', name: '김포레코파크앞', addr: '걸포동 2-307', dist: '1.62km', url: 'https://gimpo.cctvstream.net:8443/c001/playlist.m3u8' },
  { id: 'CCTV029', name: '감정1교앞', addr: '감정동 382-5', dist: '2.02km', url: 'https://gimpo.cctvstream.net:8443/c028/playlist.m3u8' },
  { id: 'CCTV045', name: '사우아이파크정문앞', addr: '사우동 166-5', dist: '2.16km', url: 'https://gimpo.cctvstream.net:8443/c044/playlist.m3u8' },
  { id: 'CCTV041', name: '유현사거리', addr: '풍무동 762', dist: '4.12km', url: 'https://gimpo.cctvstream.net:8443/c040/playlist.m3u8' },
  { id: 'CCTV040', name: '풍무사거리', addr: '풍무동 115-7', dist: '3.07km', url: 'https://gimpo.cctvstream.net:8443/c039/playlist.m3u8' },
  { id: 'CCTV044', name: '풍무역2번출구앞', addr: '풍무동 249-5', dist: '2.95km', url: 'https://gimpo.cctvstream.net:8443/c043/playlist.m3u8' },
  { id: 'CCTV043', name: '새장터공원사거리', addr: '풍무동 368-11', dist: '3.41km', url: 'https://gimpo.cctvstream.net:8443/c042/playlist.m3u8' },
];

// 김포시 주요 지역 좌표 및 네이버 날씨 코드
const WEATHER_REGIONS = [
  { code: '02570102', name: '김포시 걸포동', lat: 37.6315, lon: 126.7080 },
  { code: '02570101', name: '김포시 북변동', lat: 37.6310, lon: 126.7160 },
  { code: '02570103', name: '김포시 운양동', lat: 37.6540, lon: 126.6840 },
  { code: '02570104', name: '김포시 장기동', lat: 37.6400, lon: 126.6710 },
  { code: '02570105', name: '김포시 감정동', lat: 37.6240, lon: 126.6930 },
  { code: '02570106', name: '김포시 사우동', lat: 37.6200, lon: 126.7190 },
  { code: '02570107', name: '김포시 풍무동', lat: 37.6060, lon: 126.7230 },
  { code: '02570109', name: '김포시 구래동', lat: 37.6440, lon: 126.6290 },
];

const DEFAULT_FOUR_IDS = ['CCTV049', 'CCTV036', 'CCTV041', 'CCTV040'];
const PRESETS = {
  geolpoPungmu: ['CCTV049', 'CCTV036', 'CCTV041', 'CCTV040'],
  geolpo: ['CCTV049', 'CCTV036', 'CCTV028', 'CCTV039'],
  hangang: ['CCTV103', 'CCTV104', 'CCTV014', 'CCTV044'],
};
const STORAGE_KEY = 'gulpo_cctv_web_prefs_v2';

const state = {
  coverFit: true,
  darkTheme: false,
  wakeLockEnabled: false,
  wakeLockSentinel: null,
  weatherVisible: true,
  maximizedIndex: null,
  selectedCamIds: loadPrefs().selectedCamIds || [...DEFAULT_FOUR_IDS],
  weatherCode: loadPrefs().weatherCode || WEATHER_REGIONS[0].code,
  tiles: [],
};

function loadPrefs() {
  try {
    return JSON.parse(localStorage.getItem(STORAGE_KEY) || '{}');
  } catch {
    return {};
  }
}

function savePrefs() {
  try {
    localStorage.setItem(
      STORAGE_KEY,
      JSON.stringify({
        selectedCamIds: state.selectedCamIds,
        weatherCode: state.weatherCode,
        coverFit: state.coverFit,
        darkTheme: state.darkTheme,
        weatherVisible: state.weatherVisible,
      })
    );
  } catch {
    // Ignore storage quota errors
  }
}

/* ==================== CCTV Player Tile ==================== */

function createTile(index) {
  const camId = state.selectedCamIds[index] || DEFAULT_FOUR_IDS[index];
  const cam = CAMERAS.find((c) => c.id === camId) || CAMERAS[index];

  const tileEl = document.createElement('article');
  tileEl.className = 'cctv-tile';
  tileEl.innerHTML = `
    <div class="panel-header">
      <div class="panel-header-left">
        <span class="cam-badge">CAM ${index + 1}</span>
        <span class="status-dot" data-role="dot"></span>
        <select class="dark-select" data-role="select" aria-label="CAM ${index + 1} 위치 선택"></select>
        <span class="cam-addr" data-role="addr"></span>
      </div>
      <div class="panel-header-right">
        <span class="status-label" data-role="status">연결 중</span>
        <button type="button" class="icon-btn" data-role="reload" title="영상 새로고침">↻</button>
        <button type="button" class="icon-btn" data-role="max" title="단독 크게 보기 / 4분할 복귀">⛶</button>
      </div>
    </div>
    <div class="video-wrap">
      <video class="video-el" autoplay muted playsinline></video>
      <div class="video-overlay">
        <div class="spinner"></div>
        <span data-role="overlayText">실시간 CCTV 연결 중...</span>
      </div>
    </div>
  `;

  const selectEl = tileEl.querySelector('[data-role="select"]');
  const addrEl = tileEl.querySelector('[data-role="addr"]');
  const dotEl = tileEl.querySelector('[data-role="dot"]');
  const statusEl = tileEl.querySelector('[data-role="status"]');
  const reloadBtn = tileEl.querySelector('[data-role="reload"]');
  const maxBtn = tileEl.querySelector('[data-role="max"]');
  const videoEl = tileEl.querySelector('video');
  const overlayEl = tileEl.querySelector('.video-overlay');
  const overlayTextEl = tileEl.querySelector('[data-role="overlayText"]');

  CAMERAS.forEach((c) => {
    const opt = document.createElement('option');
    opt.value = c.id;
    opt.textContent = c.name;
    selectEl.appendChild(opt);
  });
  selectEl.value = cam.id;

  const controller = {
    index,
    tileEl,
    videoEl,
    maxBtn,
    hls: null,
    retryTimer: null,
    watchdogTimer: null,
    lastTime: -1,
    stallCount: 0,
    currentCam: cam,

    setStatus(kind, label) {
      dotEl.className = 'status-dot' + (kind === 'playing' ? ' playing' : kind === 'error' ? ' error' : '');
      statusEl.textContent = label;
    },

    setOverlay(visible, text) {
      if (text) overlayTextEl.textContent = text;
      overlayEl.classList.toggle('hidden', !visible);
    },

    applyFitMode(coverFit) {
      videoEl.classList.toggle('fit-contain', !coverFit);
    },

    destroyPlayer() {
      if (this.retryTimer) {
        clearTimeout(this.retryTimer);
        this.retryTimer = null;
      }
      if (this.watchdogTimer) {
        clearInterval(this.watchdogTimer);
        this.watchdogTimer = null;
      }
      if (this.hls) {
        this.hls.destroy();
        this.hls = null;
      }
      videoEl.removeAttribute('src');
      videoEl.load();
    },

    scheduleReconnect(delayMs, reason) {
      if (this.retryTimer) return;
      this.setStatus('connecting', '재연결');
      this.setOverlay(true, reason || '스트림 재연결 중...');
      this.retryTimer = setTimeout(() => {
        this.retryTimer = null;
        this.loadCamera(this.currentCam);
      }, delayMs);
    },

    loadCamera(nextCam) {
      this.currentCam = nextCam;
      addrEl.textContent = `${nextCam.addr} · ${nextCam.dist}`;
      this.destroyPlayer();
      this.lastTime = -1;
      this.stallCount = 0;
      this.setStatus('connecting', '연결 중');
      this.setOverlay(true, `${nextCam.name} 연결 중...`);

      if (window.Hls && window.Hls.isSupported()) {
        const hls = new window.Hls({
          enableWorker: true,
          lowLatencyMode: true,
          liveSyncDurationCount: 2,
          liveMaxLatencyDurationCount: 6,
          maxBufferLength: 10,
          maxMaxBufferLength: 20,
          manifestLoadingTimeOut: 8000,
          fragLoadingTimeOut: 8000,
        });
        this.hls = hls;
        hls.loadSource(nextCam.url);
        hls.attachMedia(videoEl);

        hls.on(window.Hls.Events.MANIFEST_PARSED, () => {
          videoEl.play().catch(() => {});
        });

        hls.on(window.Hls.Events.FRAG_LOADED, () => {
          this.stallCount = 0;
        });

        hls.on(window.Hls.Events.ERROR, (_e, data) => {
          if (!data.fatal) return;
          if (data.type === window.Hls.ErrorTypes.NETWORK_ERROR) {
            this.scheduleReconnect(2500, '네트워크 지연 — 재연결 중...');
          } else if (data.type === window.Hls.ErrorTypes.MEDIA_ERROR) {
            hls.recoverMediaError();
          } else {
            this.scheduleReconnect(3000, '스트림 재초기화 중...');
          }
        });
      } else if (videoEl.canPlayType('application/vnd.apple.mpegurl')) {
        videoEl.src = nextCam.url;
        videoEl.play().catch(() => {});
      } else {
        this.setStatus('error', '미지원');
        this.setOverlay(true, '이 브라우저는 HLS 재생을 지원하지 않습니다.');
        return;
      }

      this.watchdogTimer = setInterval(() => {
        if (videoEl.readyState >= 2 && !videoEl.paused) {
          if (videoEl.currentTime === this.lastTime) {
            this.stallCount += 1;
            if (this.stallCount >= 6) {
              this.scheduleReconnect(1000, '영상 응답 지연 — 자동 복구 중...');
            }
          } else {
            this.stallCount = 0;
            this.lastTime = videoEl.currentTime;
          }
        }
      }, 2000);
    },
  };

  videoEl.addEventListener('playing', () => {
    controller.setOverlay(false);
    const res = videoEl.videoWidth && videoEl.videoHeight ? `${videoEl.videoWidth}x${videoEl.videoHeight}` : 'LIVE';
    controller.setStatus('playing', res);
  });

  videoEl.addEventListener('waiting', () => {
    controller.setStatus('connecting', '버퍼링');
  });

  selectEl.addEventListener('change', () => {
    const chosen = CAMERAS.find((c) => c.id === selectEl.value);
    if (!chosen) return;
    state.selectedCamIds[index] = chosen.id;
    savePrefs();
    controller.loadCamera(chosen);
  });

  reloadBtn.addEventListener('click', () => controller.loadCamera(controller.currentCam));
  maxBtn.addEventListener('click', () => toggleMaximizeTile(index));
  videoEl.addEventListener('dblclick', () => toggleMaximizeTile(index));

  controller.applyFitMode(state.coverFit);
  controller.loadCamera(cam);
  return controller;
}

/* ==================== Layout & Controls ==================== */

const cctvGrid = document.getElementById('cctvGrid');
const workspace = document.getElementById('workspace');
const btnFitMode = document.getElementById('btnFitMode');
const btnTheme = document.getElementById('btnTheme');
const btnWakeLock = document.getElementById('btnWakeLock');
const themeColorMeta = document.getElementById('themeColorMeta');
const btnToggleWeather = document.getElementById('btnToggleWeather');
const btnRestoreQuad = document.getElementById('btnRestoreQuad');
const btnRefreshAll = document.getElementById('btnRefreshAll');
const btnFullscreen = document.getElementById('btnFullscreen');
const clockText = document.getElementById('clockText');
const liveDot = document.getElementById('liveDot');

function toggleMaximizeTile(index) {
  state.maximizedIndex = state.maximizedIndex === index ? null : index;
  const hasMax = state.maximizedIndex !== null;

  cctvGrid.classList.toggle('has-maximized', hasMax);
  btnRestoreQuad.disabled = !hasMax;

  state.tiles.forEach((tile, idx) => {
    const isTarget = idx === state.maximizedIndex;
    tile.tileEl.classList.toggle('hidden-tile', hasMax && !isTarget);
    tile.maxBtn.textContent = isTarget ? '🗗' : '⛶';
    tile.maxBtn.title = isTarget ? '4분할 화면으로 복귀' : '단독 크게 보기';
  });
}

function updateFitUI() {
  btnFitMode.textContent = state.coverFit ? '비율: 꽉 채우기' : '비율: 원본 유지';
  state.tiles.forEach((t) => t.applyFitMode(state.coverFit));
}

function updateWeatherPanelUI() {
  workspace.classList.toggle('weather-hidden', !state.weatherVisible);
  btnToggleWeather.textContent = state.weatherVisible ? '우측: 켜짐' : '우측: 꺼짐';
}

function updateThemeUI() {
  document.documentElement.dataset.theme = state.darkTheme ? 'dark' : 'light';
  btnTheme.textContent = state.darkTheme ? '테마: 어둡게' : '테마: 밝게';
  if (themeColorMeta) themeColorMeta.content = state.darkTheme ? '#090d16' : '#f1f5f9';
}

async function toggleWakeLock() {
  if (!('wakeLock' in navigator)) {
    btnWakeLock.textContent = '화면유지: 미지원';
    btnWakeLock.disabled = true;
    return;
  }
  try {
    if (!state.wakeLockEnabled) {
      state.wakeLockSentinel = await navigator.wakeLock.request('screen');
      state.wakeLockEnabled = true;
      btnWakeLock.textContent = '화면유지: 켬';
    } else {
      await state.wakeLockSentinel?.release();
      state.wakeLockSentinel = null;
      state.wakeLockEnabled = false;
      btnWakeLock.textContent = '화면유지: 끔';
    }
  } catch {
    state.wakeLockEnabled = false;
    btnWakeLock.textContent = '화면유지: 끔';
  }
}

document.querySelectorAll('.preset-btn').forEach((btn) => {
  btn.addEventListener('click', () => {
    const ids = PRESETS[btn.dataset.preset];
    if (!ids) return;
    state.selectedCamIds = [...ids];
    savePrefs();
    state.tiles.forEach((tile, idx) => {
      const cam = CAMERAS.find((c) => c.id === ids[idx]);
      if (!cam) return;
      const sel = tile.tileEl.querySelector('[data-role="select"]');
      if (sel) sel.value = cam.id;
      tile.loadCamera(cam);
    });
  });
});

btnTheme.addEventListener('click', () => {
  state.darkTheme = !state.darkTheme;
  savePrefs();
  updateThemeUI();
});

btnWakeLock.addEventListener('click', toggleWakeLock);

btnFitMode.addEventListener('click', () => {
  state.coverFit = !state.coverFit;
  savePrefs();
  updateFitUI();
});

btnToggleWeather.addEventListener('click', () => {
  state.weatherVisible = !state.weatherVisible;
  savePrefs();
  updateWeatherPanelUI();
});

btnRestoreQuad.addEventListener('click', () => {
  if (state.maximizedIndex !== null) toggleMaximizeTile(state.maximizedIndex);
});

btnRefreshAll.addEventListener('click', () => {
  state.tiles.forEach((t) => t.loadCamera(t.currentCam));
  loadWeather();
});

btnFullscreen.addEventListener('click', async () => {
  try {
    if (!document.fullscreenElement) {
      await document.documentElement.requestFullscreen();
    } else {
      await document.exitFullscreen();
    }
  } catch {
    // Fullscreen may be blocked by browser policy
  }
});

document.addEventListener('fullscreenchange', () => {
  btnFullscreen.textContent = document.fullscreenElement ? '창 모드' : '전체화면';
});

document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape' && state.maximizedIndex !== null) {
    toggleMaximizeTile(state.maximizedIndex);
  }
});

function updateClock() {
  const now = new Date();
  const pad = (n) => String(n).padStart(2, '0');
  clockText.textContent =
    `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())} ` +
    `${pad(now.getHours())}:${pad(now.getMinutes())}:${pad(now.getSeconds())}`;
  liveDot.style.opacity = now.getSeconds() % 2 === 0 ? '1' : '0.45';
}

/* ==================== Weather Panel (Open-Meteo + Naver Link) ==================== */

const weatherRegionSelect = document.getElementById('weatherRegionSelect');
const naverWeatherLink = document.getElementById('naverWeatherLink');
const btnWeatherReload = document.getElementById('btnWeatherReload');
const weatherBody = document.getElementById('weatherBody');

WEATHER_REGIONS.forEach((r) => {
  const opt = document.createElement('option');
  opt.value = r.code;
  opt.textContent = r.name;
  weatherRegionSelect.appendChild(opt);
});
weatherRegionSelect.value = state.weatherCode;

function weatherCodeToMeta(code) {
  if (code === 0) return { icon: '☀️', text: '맑음' };
  if (code === 1 || code === 2) return { icon: '🌤️', text: '구름 조금' };
  if (code === 3) return { icon: '☁️', text: '흐림' };
  if (code === 45 || code === 48) return { icon: '🌫️', text: '안개' };
  if ([51, 53, 55, 56, 57].includes(code)) return { icon: '🌦️', text: '이슬비' };
  if ([61, 63, 65, 66, 67, 80, 81, 82].includes(code)) return { icon: '🌧️', text: '비' };
  if ([71, 73, 75, 77, 85, 86].includes(code)) return { icon: '❄️', text: '눈' };
  if ([95, 96, 99].includes(code)) return { icon: '⛈️', text: '천둥·번개' };
  return { icon: '⛅', text: '구름 많음' };
}

function airGrade(val, isPm25) {
  if (val == null || Number.isNaN(val)) return { label: '-', cls: 'grade-fair' };
  if (isPm25) {
    if (val <= 15) return { label: '좋음', cls: 'grade-good' };
    if (val <= 35) return { label: '보통', cls: 'grade-fair' };
    if (val <= 75) return { label: '나쁨', cls: 'grade-poor' };
    return { label: '매우나쁨', cls: 'grade-bad' };
  }
  if (val <= 30) return { label: '좋음', cls: 'grade-good' };
  if (val <= 80) return { label: '보통', cls: 'grade-fair' };
  if (val <= 150) return { label: '나쁨', cls: 'grade-poor' };
  return { label: '매우나쁨', cls: 'grade-bad' };
}

function formatDayLabel(isoDate, idx) {
  if (idx === 0) return '오늘';
  if (idx === 1) return '내일';
  const days = ['일', '월', '화', '수', '목', '금', '토'];
  const d = new Date(`${isoDate}T00:00:00+09:00`);
  return `${d.getMonth() + 1}/${d.getDate()}(${days[d.getDay()]})`;
}

async function loadWeather() {
  const region = WEATHER_REGIONS.find((r) => r.code === state.weatherCode) || WEATHER_REGIONS[0];
  naverWeatherLink.href = `https://weather.naver.com/today/${region.code}`;

  const forecastUrl =
    `https://api.open-meteo.com/v1/forecast?latitude=${region.lat}&longitude=${region.lon}` +
    `&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m` +
    `&hourly=temperature_2m,weather_code,precipitation_probability` +
    `&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max` +
    `&wind_speed_unit=ms&timezone=Asia%2FSeoul&forecast_days=7`;

  const airUrl =
    `https://air-quality-api.open-meteo.com/v1/air-quality?latitude=${region.lat}&longitude=${region.lon}` +
    `&current=pm10,pm2_5&timezone=Asia%2FSeoul`;

  try {
    const [forecastRes, airRes] = await Promise.all([
      fetch(forecastUrl),
      fetch(airUrl).catch(() => null),
    ]);
    if (!forecastRes.ok) throw new Error(`HTTP ${forecastRes.status}`);

    const forecast = await forecastRes.json();
    const air = airRes && airRes.ok ? await airRes.json() : null;
    renderWeather(region, forecast, air);
  } catch (err) {
    weatherBody.innerHTML = `
      <div class="weather-loading">
        날씨 정보를 불러오지 못했습니다.<br />
        <small style="color:#64748b">${String(err?.message || '')}</small>
      </div>
    `;
  }
}

function renderWeather(region, forecast, air) {
  const cur = forecast.current;
  const meta = weatherCodeToMeta(cur.weather_code);
  const todayMin = Math.round(forecast.daily.temperature_2m_min[0]);
  const todayMax = Math.round(forecast.daily.temperature_2m_max[0]);

  const pm10Val = air?.current?.pm10 != null ? Math.round(air.current.pm10) : null;
  const pm25Val = air?.current?.pm2_5 != null ? Math.round(air.current.pm2_5) : null;
  const pm10Grade = airGrade(pm10Val, false);
  const pm25Grade = airGrade(pm25Val, true);

  const alerts = [];
  const todayPop = forecast.daily.precipitation_probability_max?.[0] ?? 0;
  if ((cur.weather_code >= 51 && cur.weather_code <= 99) || todayPop >= 60) {
    alerts.push(`☔ 강수주의 (${todayPop}%)`);
  }
  if (cur.temperature_2m <= -10) alerts.push(`❄️ 한파주의 (${Math.round(cur.temperature_2m)}°C)`);
  if (cur.temperature_2m >= 33) alerts.push(`🔥 폭염주의 (${Math.round(cur.temperature_2m)}°C)`);
  if ((pm10Val !== null && pm10Val > 80) || (pm25Val !== null && pm25Val > 35)) {
    alerts.push('😷 미세먼지 나쁨');
  }
  const alertHtml = alerts.length > 0 ? `<div class="alert-banner">${alerts.join(' · ')}</div>` : '';

  // 현재 시각 이후 12시간 추출
  const hourlyTimes = forecast.hourly.time;
  let startIdx = hourlyTimes.findIndex((t) => t.slice(0, 13) >= cur.time.slice(0, 13));
  if (startIdx < 0) startIdx = 0;

  const hourlyHtml = [];
  for (let i = startIdx; i < Math.min(startIdx + 12, hourlyTimes.length); i++) {
    const hMeta = weatherCodeToMeta(forecast.hourly.weather_code[i]);
    const hourStr = hourlyTimes[i].slice(11, 13) + '시';
    const temp = Math.round(forecast.hourly.temperature_2m[i]);
    const pop = forecast.hourly.precipitation_probability?.[i] ?? 0;
    hourlyHtml.push(`
      <div class="hour-item">
        <span class="hour-time">${hourStr}</span>
        <span class="hour-icon">${hMeta.icon}</span>
        <span class="hour-temp">${temp}°</span>
        <span class="hour-pop">${pop}%</span>
      </div>
    `);
  }

  const dailyHtml = forecast.daily.time.map((dateStr, idx) => {
    const dMeta = weatherCodeToMeta(forecast.daily.weather_code[idx]);
    const minT = Math.round(forecast.daily.temperature_2m_min[idx]);
    const maxT = Math.round(forecast.daily.temperature_2m_max[idx]);
    const pop = forecast.daily.precipitation_probability_max?.[idx] ?? 0;
    return `
      <div class="daily-row">
        <span class="daily-day">${formatDayLabel(dateStr, idx)}</span>
        <span>${dMeta.icon}</span>
        <span class="daily-pop">강수 ${pop}%</span>
        <span class="daily-temps"><span class="temp-min">${minT}°</span> / <span class="temp-max">${maxT}°</span></span>
      </div>
    `;
  }).join('');

  const updatedAt = new Date().toLocaleTimeString('ko-KR', { hour: '2-digit', minute: '2-digit' });

  weatherBody.innerHTML = `
    ${alertHtml}
    <div class="weather-hero">
      <div class="hero-top">
        <div class="hero-temp-wrap">
          <span class="hero-icon">${meta.icon}</span>
          <span class="hero-temp">${Math.round(cur.temperature_2m)}°</span>
        </div>
        <div style="text-align:right">
          <div class="hero-cond">${meta.text}</div>
          <div class="hero-sub">${region.name} · 최저 ${todayMin}° / 최고 ${todayMax}°</div>
        </div>
      </div>
      <div class="hero-metrics">
        <div class="metric-box">
          <div class="metric-label">체감온도</div>
          <div class="metric-val">${Math.round(cur.apparent_temperature)}°C</div>
        </div>
        <div class="metric-box">
          <div class="metric-label">습도</div>
          <div class="metric-val">${Math.round(cur.relative_humidity_2m)}%</div>
        </div>
        <div class="metric-box">
          <div class="metric-label">풍속</div>
          <div class="metric-val">${cur.wind_speed_10m.toFixed(1)} m/s</div>
        </div>
      </div>
    </div>

    <div class="air-row">
      <div class="air-card">
        <div>
          <div class="air-name">미세먼지</div>
          <div class="air-val">${pm10Val !== null ? `${pm10Val} ㎍/㎥` : '-'}</div>
        </div>
        <span class="air-grade ${pm10Grade.cls}">${pm10Grade.label}</span>
      </div>
      <div class="air-card">
        <div>
          <div class="air-name">초미세먼지</div>
          <div class="air-val">${pm25Val !== null ? `${pm25Val} ㎍/㎥` : '-'}</div>
        </div>
        <span class="air-grade ${pm25Grade.cls}">${pm25Grade.label}</span>
      </div>
    </div>

    <div class="section-card">
      <div class="section-title"><span>시간대별 예보</span><span>강수확률</span></div>
      <div class="hourly-scroll">${hourlyHtml.join('')}</div>
    </div>

    <div class="section-card">
      <div class="section-title"><span>주간 예보 (7일)</span><span>최저 / 최고</span></div>
      <div class="daily-list">${dailyHtml}</div>
    </div>

    <div class="weather-footer">업데이트 ${updatedAt} · Open-Meteo</div>
  `;
}

weatherRegionSelect.addEventListener('change', () => {
  state.weatherCode = weatherRegionSelect.value;
  savePrefs();
  loadWeather();
});

btnWeatherReload.addEventListener('click', loadWeather);

/* ==================== Live Stock Watchlist ==================== */

const stockBody = document.getElementById('stockBody');
const stockUpdated = document.getElementById('stockUpdated');
const btnStockReload = document.getElementById('btnStockReload');

async function loadStocks() {
  try {
    const res = await fetch('./api/stocks');
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    const data = await res.json();
    const list = data?.datas || [];
    if (list.length === 0) throw new Error('No stock data');

    const renderCard = (item) => {
      const dir = item.compareToPreviousPrice?.name || 'UNCHANGED';
      const cls = dir === 'RISING' ? 'stock-up' : dir === 'FALLING' ? 'stock-down' : 'stock-flat';
      const cardCls = dir === 'RISING' ? 'is-up' : dir === 'FALLING' ? 'is-down' : '';
      const diff = item.compareToPreviousClosePrice || '0';
      const badge = dir === 'RISING' ? `▲ ${diff}` : dir === 'FALLING' ? `▼ ${diff.replace(/^-/, '')}` : '0';
      return `
        <div class="stock-item ${cardCls}">
          <span class="stock-name" title="${item.stockName}">${item.stockName}</span>
          <span class="stock-right">
            <span class="stock-price">${item.closePrice}</span>
            <span class="stock-ratio ${cls}">${badge}</span>
          </span>
        </div>
      `;
    };

    const rising = list.filter((i) => i.compareToPreviousPrice?.name === 'RISING');
    const falling = list.filter((i) => i.compareToPreviousPrice?.name !== 'RISING');

    stockBody.innerHTML = `
      <div class="stock-group-title stock-up">▲ 상승 (${rising.length})</div>
      <div class="stock-group-grid">${rising.map(renderCard).join('')}</div>
      <div class="stock-group-title stock-down">▼ 하락 · 보합 (${falling.length})</div>
      <div class="stock-group-grid">${falling.map(renderCard).join('')}</div>
    `;
    stockUpdated.textContent = new Date().toLocaleTimeString('ko-KR', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
  } catch {
    if (!stockBody.querySelector('.stock-item')) {
      stockBody.innerHTML = `<div class="weather-loading">시세 조회 대기 중 (Cloudflare 배포 후 자동 표시)</div>`;
    }
  }
}

btnStockReload.addEventListener('click', loadStocks);

/* ==================== Bootstrap ==================== */

const savedPrefs = loadPrefs();
if (typeof savedPrefs.coverFit === 'boolean') state.coverFit = savedPrefs.coverFit;
if (typeof savedPrefs.darkTheme === 'boolean') state.darkTheme = savedPrefs.darkTheme;
if (typeof savedPrefs.weatherVisible === 'boolean') state.weatherVisible = savedPrefs.weatherVisible;

for (let i = 0; i < 4; i++) {
  const ctrl = createTile(i);
  state.tiles.push(ctrl);
  cctvGrid.appendChild(ctrl.tileEl);
}

updateThemeUI();
updateFitUI();
updateWeatherPanelUI();
updateClock();
setInterval(updateClock, 1000);

loadWeather();
setInterval(loadWeather, 10 * 60 * 1000);

loadStocks();
setInterval(loadStocks, 10 * 1000);

if ('serviceWorker' in navigator) {
  navigator.serviceWorker.register('./sw.js').catch(() => {});
}
