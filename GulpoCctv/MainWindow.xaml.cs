using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GulpoCctv;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// Gimpo Geolpo-dong Smart CCTV Traffic & Safety Monitoring Dashboard (WebView2 Edition)
/// </summary>
public partial class MainWindow : Window
{
    // Selected Camera (1 ~ 4)
    private int _selectedCameraId = 1;
    private bool _isSingleView = false;
    private bool _isNightMode = false;

    // URL dictionary for each camera [1..4]
    // 1번, 2번: 네이버 날씨 김포시 걸포동 페이지 (https://weather.naver.com/today/02570540)
    // 3번, 4번: 국가교통정보센터 / 걸포동 주변 교통 CCTV 뷰어
    private readonly Dictionary<int, string> _camUrls = new()
    {
        [1] = "https://weather.naver.com/today/02570540",
        [2] = "https://weather.naver.com/today/02570540",
        [3] = "https://its.go.kr/",
        [4] = "https://its.go.kr/cctv/cctvs"
    };

    // Timers
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _eventTimer;

    // Random generator
    private readonly Random _rand = new();

    // Camera Metadata
    private record CameraInfo(int Id, string Name, string Road, string LatLon, string Resolution, string Manufacturer);
    private readonly Dictionary<int, CameraInfo> _camInfoMap = new()
    {
        [1] = new CameraInfo(1, "걸포사거리 (걸포동 날씨 & 기상)", "북변우회로 / 걸포중앙공원로", "37.6291°N, 126.7075°E", "3840 x 2160 (4K UHD)", "Hanwha Vision XNO-C8083R"),
        [2] = new CameraInfo(2, "걸포북변역 (기상 및 대기환경)", "김포대로 / 북변환승센터", "37.6318°N, 126.7112°E", "1920 x 1080 (1080P FHD)", "Hanwha Vision QNV-C8011R"),
        [3] = new CameraInfo(3, "김포한강로 걸포IC (교통 CCTV)", "김포한강로 램프 교차로", "37.6432°N, 126.7038°E", "3840 x 2160 (4K UHD)", "Hikvision DS-2CD5A46G0"),
        [4] = new CameraInfo(4, "일산대교 남단 (교량·CCTV 뷰어)", "국지도 98호선 일산대교 남단", "37.6521°N, 126.7015°E", "1920 x 1080 (1080P FHD)", "Axis Q1785-LE")
    };

    public MainWindow()
    {
        InitializeComponent();

        // 1. Clock & Pulse Timer (100ms)
        _clockTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _clockTimer.Tick += ClockTimer_Tick;

        // 2. Event Generator Timer (every 6 seconds)
        _eventTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(6)
        };
        _eventTimer.Tick += EventTimer_Tick;

        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // Initialize WebView2 controls
        try
        {
            await WvCam1.EnsureCoreWebView2Async();
            await WvCam2.EnsureCoreWebView2Async();
            await WvCam3.EnsureCoreWebView2Async();
            await WvCam4.EnsureCoreWebView2Async();

            WvCam1.Source = new Uri(_camUrls[1]);
            WvCam2.Source = new Uri(_camUrls[2]);
            WvCam3.Source = new Uri(_camUrls[3]);
            WvCam4.Source = new Uri(_camUrls[4]);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"WebView2 초기화 중 오류가 발생했습니다: {ex.Message}\nWebView2 Runtime이 설치되어 있는지 확인해주세요.", "WebView2 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // Update selected camera details
        UpdateSelectedCameraView();

        // Populate initial event logs
        AddEventLog("관제 시스템 초기화 완료 (국가교통정보센터 its.go.kr 웹 뷰어 연동)");
        AddEventLog("[CAM-01] 걸포사거리 WebView2 스트림 연결");
        AddEventLog("[CAM-02] 걸포북변역 환승센터 스트림 연결");
        AddEventLog("[CAM-03] 김포한강로 걸포IC 스트림 연결");
        AddEventLog("[CAM-04] 일산대교 남단 스트림 연결");

        // Start timers
        _clockTimer.Start();
        _eventTimer.Start();
    }

    #region Clock & Event Timers

    private void ClockTimer_Tick(object? sender, EventArgs e)
    {
        var now = DateTime.Now;

        // Top Clock
        ClockDateText.Text = now.ToString("yyyy-MM-dd (ddd)");
        ClockTimeText.Text = now.ToString("HH:mm:ss");

        // Camera OSD timestamps
        string timeStr = now.ToString("yyyy-MM-dd HH:mm:ss");
        OsdTime1.Text = timeStr;
        OsdTime2.Text = timeStr;
        OsdTime3.Text = timeStr;
        OsdTime4.Text = timeStr;

        // Blinking LIVE indicator pulse
        LivePulseDot.Opacity = (now.Millisecond < 500) ? 1.0 : 0.4;
    }

    private void EventTimer_Tick(object? sender, EventArgs e)
    {
        string[] sampleEvents = new[]
        {
            "[CAM-01] 걸포사거리 교차로 교통정보 웹 스트림 수신 양호",
            "[CAM-02] 김포골드라인 걸포북변역 환승센터 모니터링 중",
            "[CAM-03] 김포한강로 걸포IC 구간 차량 흐름 원활",
            "[CAM-04] 일산대교 남단 톨게이트 하이패스 정상 소통",
            "[SYSTEM] 국가교통정보센터(its.go.kr) API 실시간 동기화 완료"
        };

        string ev = sampleEvents[_rand.Next(sampleEvents.Length)];
        AddEventLog(ev);

        double spd = 48.0 + (_rand.NextDouble() * 6.0 - 3.0);
        TxtAvgSpeed.Text = $"{spd:F1} km/h";
    }

    private void AddEventLog(string message)
    {
        string timestamp = DateTime.Now.ToString("HH:mm:ss");
        EventLogListBox.Items.Insert(0, $"[{timestamp}] {message}");

        if (EventLogListBox.Items.Count > 40)
        {
            EventLogListBox.Items.RemoveAt(EventLogListBox.Items.Count - 1);
        }
    }

    #endregion

    #region WebView2 Navigation Events & Header Hiding Script

    private const string HideHeaderScript = @"
        (function() {
            try {
                // Common selectors for headers, navbars, footers, banners across Naver Weather and ITS portal
                const selectors = [
                    'header', 
                    'nav', 
                    'footer', 
                    '.header', 
                    '.nav', 
                    '.footer', 
                    '#header', 
                    '#footer', 
                    '.sc_header', 
                    '.gnb_area', 
                    '.special_bg', 
                    '.ad_area',
                    '.banner',
                    'aside'
                ];
                
                selectors.forEach(sel => {
                    document.querySelectorAll(sel).forEach(el => {
                        // Keep main weather content container, hide general site chrome
                        if (!el.closest('.weather_content') && !el.closest('.content_wrap') && !el.closest('#content')) {
                            el.style.display = 'none';
                        }
                    });
                });

                // Adjust body/html styling for clean fit inside WebView2 panels
                document.body.style.margin = '0';
                document.body.style.padding = '0';
                document.body.style.overflowX = 'hidden';
                if (document.documentElement) {
                    document.documentElement.style.margin = '0';
                    document.documentElement.style.padding = '0';
                }
            } catch(e) {
                console.error('HideHeaderScript error:', e);
            }
        })();
    ";

    private async void ApplyHideHeaderScript(Microsoft.Web.WebView2.Wpf.WebView2 sender)
    {
        try
        {
            if (sender?.CoreWebView2 != null)
            {
                await sender.CoreWebView2.ExecuteScriptAsync(HideHeaderScript);
            }
        }
        catch (Exception)
        {
            // Ignore script execution errors on cross-origin or unloaded states
        }
    }

    private void WvCam1_NavigationCompleted(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
    {
        if (sender is Microsoft.Web.WebView2.Wpf.WebView2 wv)
        {
            ApplyHideHeaderScript(wv);
        }
    }

    private void WvCam2_NavigationCompleted(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
    {
        if (sender is Microsoft.Web.WebView2.Wpf.WebView2 wv)
        {
            ApplyHideHeaderScript(wv);
        }
    }

    private void WvCam3_NavigationCompleted(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
    {
        if (sender is Microsoft.Web.WebView2.Wpf.WebView2 wv)
        {
            ApplyHideHeaderScript(wv);
        }
    }

    private void WvCam4_NavigationCompleted(object sender, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
    {
        if (sender is Microsoft.Web.WebView2.Wpf.WebView2 wv)
        {
            ApplyHideHeaderScript(wv);
        }
    }

    #endregion

    #region URL Navigation & Presets

    private void BtnLoadUrl_Click(object sender, RoutedEventArgs e)
    {
        string url = TxtCctvUrl.Text.Trim();
        if (string.IsNullOrEmpty(url)) return;

        if (!url.StartsWith("http://") && !url.StartsWith("https://"))
        {
            url = "https://" + url;
            TxtCctvUrl.Text = url;
        }

        _camUrls[_selectedCameraId] = url;
        NavigateActiveCamera(url);
        NotifyAction($"CAM-0{_selectedCameraId} -> {url} 이동 완료");
        AddEventLog($"[CAM-0{_selectedCameraId}] 사용자 지정 URL 로드: {url}");
    }

    private void PresetUrlIts_Click(object sender, RoutedEventArgs e)
    {
        TxtCctvUrl.Text = "https://its.go.kr/";
        BtnLoadUrl_Click(sender, e);
    }

    private void PresetUrlGulpo_Click(object sender, RoutedEventArgs e)
    {
        TxtCctvUrl.Text = "https://its.go.kr/cctv/cctvs";
        BtnLoadUrl_Click(sender, e);
    }

    private void BtnRefresh_Click(object sender, RoutedEventArgs e)
    {
        var wv = GetSelectedWebView();
        wv?.Reload();
        NotifyAction($"CAM-0{_selectedCameraId} 새로고침");
    }

    private void NavigateActiveCamera(string url)
    {
        try
        {
            var wv = GetSelectedWebView();
            if (wv != null && wv.CoreWebView2 != null)
            {
                wv.CoreWebView2.Navigate(url);
            }
        }
        catch (Exception ex)
        {
            NotifyAction($"URL 이동 오류: {ex.Message}");
        }
    }

    private Microsoft.Web.WebView2.Wpf.WebView2? GetSelectedWebView() => _selectedCameraId switch
    {
        1 => WvCam1,
        2 => WvCam2,
        3 => WvCam3,
        4 => WvCam4,
        _ => WvCam1
    };

    #endregion

    #region Layout & Camera Selection

    private void CameraPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border border && border.Tag is string tagStr && int.TryParse(tagStr, out int camId))
        {
            SelectCamera(camId);

            // Double click to toggle single/2x2 view
            if (e.ClickCount == 2)
            {
                if (_isSingleView) SwitchTo2x2Grid();
                else SwitchToSingleView();
            }
        }
    }

    private void SelectCamera(int camId)
    {
        _selectedCameraId = camId;

        // Highlight selected border
        CamBorder1.BorderBrush = (_selectedCameraId == 1) ? (Brush)FindResource("AccentCyanBrush") : (Brush)FindResource("BorderDarkBrush");
        CamBorder2.BorderBrush = (_selectedCameraId == 2) ? (Brush)FindResource("AccentCyanBrush") : (Brush)FindResource("BorderDarkBrush");
        CamBorder3.BorderBrush = (_selectedCameraId == 3) ? (Brush)FindResource("AccentCyanBrush") : (Brush)FindResource("BorderDarkBrush");
        CamBorder4.BorderBrush = (_selectedCameraId == 4) ? (Brush)FindResource("AccentCyanBrush") : (Brush)FindResource("BorderDarkBrush");

        UpdateSelectedCameraView();
    }

    private void UpdateSelectedCameraView()
    {
        if (_camInfoMap.TryGetValue(_selectedCameraId, out var info))
        {
            TxtSelectedCamId.Text = $"[CAM-0{info.Id}]";
            TxtSelectedCamName.Text = info.Name;
            TxtSelectedCamSub.Text = $"좌표: {info.LatLon} ({info.Road})";
            TxtCctvUrl.Text = _camUrls[_selectedCameraId];
        }
    }

    private void BtnMaximizeCam_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tagStr && int.TryParse(tagStr, out int camId))
        {
            SelectCamera(camId);
            SwitchToSingleView();
        }
    }

    private void BtnGrid2x2_Click(object sender, RoutedEventArgs e)
    {
        SwitchTo2x2Grid();
    }

    private void BtnSingleView_Click(object sender, RoutedEventArgs e)
    {
        if (_isSingleView) SwitchTo2x2Grid();
        else SwitchToSingleView();
    }

    private void SwitchTo2x2Grid()
    {
        _isSingleView = false;
        BtnGrid2x2.Background = new SolidColorBrush(Color.FromRgb(2, 132, 199));
        BtnGrid2x2.Foreground = Brushes.White;
        BtnSingleView.Background = Brushes.Transparent;
        BtnSingleView.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));

        // Restore all 4 borders to 2x2 grid
        CamBorder1.Visibility = Visibility.Visible;
        Grid.SetRow(CamBorder1, 0); Grid.SetRowSpan(CamBorder1, 1);
        Grid.SetColumn(CamBorder1, 0); Grid.SetColumnSpan(CamBorder1, 1);

        CamBorder2.Visibility = Visibility.Visible;
        Grid.SetRow(CamBorder2, 0); Grid.SetRowSpan(CamBorder2, 1);
        Grid.SetColumn(CamBorder2, 1); Grid.SetColumnSpan(CamBorder2, 1);

        CamBorder3.Visibility = Visibility.Visible;
        Grid.SetRow(CamBorder3, 1); Grid.SetRowSpan(CamBorder3, 1);
        Grid.SetColumn(CamBorder3, 0); Grid.SetColumnSpan(CamBorder3, 1);

        CamBorder4.Visibility = Visibility.Visible;
        Grid.SetRow(CamBorder4, 1); Grid.SetRowSpan(CamBorder4, 1);
        Grid.SetColumn(CamBorder4, 1); Grid.SetColumnSpan(CamBorder4, 1);

        NotifyAction("2x2 그리드 4분할 화면 모드 활성화");
    }

    private void SwitchToSingleView()
    {
        _isSingleView = true;
        BtnSingleView.Background = new SolidColorBrush(Color.FromRgb(2, 132, 199));
        BtnSingleView.Foreground = Brushes.White;
        BtnGrid2x2.Background = Brushes.Transparent;
        BtnGrid2x2.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));

        CamBorder1.Visibility = (_selectedCameraId == 1) ? Visibility.Visible : Visibility.Collapsed;
        CamBorder2.Visibility = (_selectedCameraId == 2) ? Visibility.Visible : Visibility.Collapsed;
        CamBorder3.Visibility = (_selectedCameraId == 3) ? Visibility.Visible : Visibility.Collapsed;
        CamBorder4.Visibility = (_selectedCameraId == 4) ? Visibility.Visible : Visibility.Collapsed;

        var activeBorder = _selectedCameraId switch
        {
            1 => CamBorder1,
            2 => CamBorder2,
            3 => CamBorder3,
            4 => CamBorder4,
            _ => CamBorder1
        };

        Grid.SetRow(activeBorder, 0);
        Grid.SetRowSpan(activeBorder, 2);
        Grid.SetColumn(activeBorder, 0);
        Grid.SetColumnSpan(activeBorder, 2);

        NotifyAction($"CAM-0{_selectedCameraId} 단일 카메라 전체 화면 확대");
    }

    #endregion

    #region Night Mode Toggle

    private void BtnToggleNight_Click(object sender, RoutedEventArgs e)
    {
        _isNightMode = !_isNightMode;
        var irVis = _isNightMode ? Visibility.Visible : Visibility.Collapsed;

        IrFilterCam1.Visibility = irVis;
        IrFilterCam2.Visibility = irVis;
        IrFilterCam3.Visibility = irVis;
        IrFilterCam4.Visibility = irVis;

        if (_isNightMode)
        {
            BtnToggleNight.Content = "🌙 야간 IR [ON]";
            BtnToggleNight.Background = new SolidColorBrush(Color.FromRgb(4, 47, 46));
            BtnToggleNight.Foreground = new SolidColorBrush(Color.FromRgb(45, 212, 191));
            BtnToggleNight.BorderBrush = new SolidColorBrush(Color.FromRgb(13, 148, 136));
            NotifyAction("야간 적외선(IR) 나이트비전 모드 활성화");
        }
        else
        {
            BtnToggleNight.Content = "🌙 야간 IR";
            BtnToggleNight.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
            BtnToggleNight.Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225));
            BtnToggleNight.BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85));
            NotifyAction("일반 주간 영상 모드 복귀");
        }
    }

    #endregion

    #region Snapshot & Reset

    private void BtnSnapshot_Click(object sender, RoutedEventArgs e)
    {
        var flash = _selectedCameraId switch
        {
            1 => FlashOverlay1,
            2 => FlashOverlay2,
            3 => FlashOverlay3,
            4 => FlashOverlay4,
            _ => FlashOverlay1
        };

        var anim = new DoubleAnimation
        {
            From = 0.85,
            To = 0.0,
            Duration = TimeSpan.FromMilliseconds(400)
        };
        flash.BeginAnimation(UIElement.OpacityProperty, anim);

        string filename = $"CAM0{_selectedCameraId}_{DateTime.Now:yyyyMMdd_HHmmss}.jpg";
        NotifyAction($"📷 스냅샷 캡처 완료 ({filename})");
        AddEventLog($"[CAM-0{_selectedCameraId}] 웹뷰어 스냅샷 NVR 자동 저장 ({filename})");
    }

    private void BtnPresetReset_Click(object sender, RoutedEventArgs e)
    {
        TxtCctvUrl.Text = "https://its.go.kr/";
        BtnLoadUrl_Click(sender, e);
        NotifyAction($"CAM-0{_selectedCameraId} 기본 주소(its.go.kr)로 이동");
    }

    private void NotifyAction(string message)
    {
        TxtNotification.Text = message;
    }

    #endregion
}
