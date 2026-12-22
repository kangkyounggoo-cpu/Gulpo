using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GulpoCctv.Controls;
using GulpoCctv.Services;
using Microsoft.Web.WebView2.Core;

namespace GulpoCctv;

/// <summary>
/// 좌측 2/3 영역에 교통 CCTV 4곳(2x2), 우측 1/3 영역에 네이버 날씨(상단 3/4) + 관심종목 현재가(하단 1/4)를 표시하는 메인 윈도우.
/// </summary>
public partial class MainWindow : Window
{
    private const string MobileUserAgent =
        "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Mobile Safari/537.36";

    private sealed record WeatherRegion(string Code, string Name)
    {
        public string Url => $"https://weather.naver.com/today/{Code}";
    }

    public sealed record StockDisplayItem(
        string Name,
        string Price,
        string RatioBadge,
        Brush DirectionBrush,
        Brush CardBgBrush,
        Brush CardBorderBrush);

    private static readonly IReadOnlyList<WeatherRegion> GimpoWeatherRegions =
    [
        new("02570102", "김포시 걸포동"),
        new("02570101", "김포시 북변동"),
        new("02570103", "김포시 운양동"),
        new("02570104", "김포시 장기동"),
        new("02570105", "김포시 감정동"),
        new("02570106", "김포시 사우동"),
        new("02570107", "김포시 풍무동"),
        new("02570108", "김포시 마산동"),
        new("02570109", "김포시 구래동"),
    ];

    private static readonly SolidColorBrush UpBrush = new(Color.FromRgb(220, 38, 38));
    private static readonly SolidColorBrush DownBrush = new(Color.FromRgb(37, 99, 235));
    private static readonly SolidColorBrush FlatBrush = new(Color.FromRgb(100, 116, 139));
    private static readonly SolidColorBrush UpCardBg = new(Color.FromRgb(254, 242, 242));
    private static readonly SolidColorBrush UpCardBorder = new(Color.FromRgb(254, 202, 202));
    private static readonly SolidColorBrush DownCardBg = new(Color.FromRgb(239, 246, 255));
    private static readonly SolidColorBrush DownCardBorder = new(Color.FromRgb(191, 219, 254));
    private static readonly SolidColorBrush FlatCardBg = new(Color.FromRgb(248, 250, 252));
    private static readonly SolidColorBrush FlatCardBorder = new(Color.FromRgb(226, 232, 240));

    private readonly GimpoCctvService _cctvService = new();
    private readonly StockQuoteService _stockService = new();
    private readonly WeatherAlertService _alertService = new();
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _weatherRefreshTimer;
    private readonly DispatcherTimer _stockRefreshTimer;
    private readonly CctvTileControl[] _tiles;

    private bool _coverFit = true;
    private bool _isDarkTheme;
    private bool _isFullscreen;
    private bool _isWeatherVisible = true;
    private bool _weatherInitialized;
    private bool _suppressWeatherSelection;
    private GridLength _savedWeatherWidth = new(1, GridUnitType.Star);
    private GridLength _savedCctvWidth = new(2, GridUnitType.Star);

    private WindowState _previousWindowState = WindowState.Maximized;
    private WindowStyle _previousWindowStyle = WindowStyle.SingleBorderWindow;
    private CctvTileControl? _maximizedTile;

    public MainWindow()
    {
        InitializeComponent();

        _tiles = [Tile1, Tile2, Tile3, Tile4];
        foreach (var tile in _tiles)
        {
            tile.MaximizeToggleRequested += Tile_MaximizeToggleRequested;
        }

        _suppressWeatherSelection = true;
        WeatherRegionSelector.ItemsSource = GimpoWeatherRegions;
        WeatherRegionSelector.SelectedIndex = 0;
        _suppressWeatherSelection = false;

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += (_, _) => UpdateClock();

        _weatherRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        _weatherRefreshTimer.Tick += async (_, _) =>
        {
            if (_weatherInitialized && WeatherWebView.CoreWebView2 is not null)
            {
                WeatherWebView.CoreWebView2.Reload();
            }
            await RefreshAlertsAsync();
        };

        _stockRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _stockRefreshTimer.Tick += async (_, _) => await RefreshStocksAsync();

        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateClock();
        _clockTimer.Start();

        var assetsFolder = Path.Combine(AppContext.BaseDirectory, "Assets");
        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GulpoCctv",
            "WebView2");

        CoreWebView2Environment env;
        try
        {
            env = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"WebView2 런타임을 초기화할 수 없습니다.\n{ex.Message}", "WebView2 오류", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var defaultFour = GimpoCctvService.GetDefaultFourCameras();
        var fallbackNearby = GimpoCctvService.GetFallbackNearbyCameras();

        var tasks = _tiles.Select((tile, idx) =>
            tile.InitializeAsync(
                channelNumber: idx + 1,
                environment: env,
                assetsFolderPath: assetsFolder,
                availableCameras: fallbackNearby,
                initialCamera: defaultFour[idx],
                coverFit: _coverFit))
            .Append(InitializeWeatherWebViewAsync(env));

        await Task.WhenAll(tasks);

        _ = RefreshStocksAsync();
        _stockRefreshTimer.Start();
        _ = RefreshAlertsAsync();

        var latestNearby = await _cctvService.FetchNearbyCamerasAsync(maxCount: 30);
        foreach (var tile in _tiles)
        {
            tile.UpdateCameraOptions(latestNearby);
        }
    }

    private async Task RefreshStocksAsync()
    {
        try
        {
            var quotes = await _stockService.FetchQuotesAsync();
            if (quotes.Count == 0) return;

            var items = quotes.Select(q =>
            {
                var (brush, bg, bd) = q.Direction switch
                {
                    "RISING" => (UpBrush, UpCardBg, UpCardBorder),
                    "FALLING" => (DownBrush, DownCardBg, DownCardBorder),
                    _ => (FlatBrush, FlatCardBg, FlatCardBorder)
                };
                var badge = q.Direction switch
                {
                    "RISING" => $"▲ {q.Change}",
                    "FALLING" => $"▼ {q.Change.TrimStart('-')}",
                    _ => "0"
                };
                return (q.Direction, Item: new StockDisplayItem(q.Name, q.Price, badge, brush, bg, bd));
            }).ToList();

            var rising = items.Where(x => x.Direction == "RISING").Select(x => x.Item).ToList();
            var falling = items.Where(x => x.Direction != "RISING").Select(x => x.Item).ToList();

            RisingHeaderText.Text = $"▲ 상승 ({rising.Count})";
            FallingHeaderText.Text = $"▼ 하락 · 보합 ({falling.Count})";
            RisingStockItemsControl.ItemsSource = rising;
            FallingStockItemsControl.ItemsSource = falling;

            StockUpdatedText.Text = DateTime.Now.ToString("HH:mm:ss");
        }
        catch
        {
            // Keep last displayed quotes on transient network errors
        }
    }

    private async Task RefreshAlertsAsync()
    {
        var msg = await _alertService.FetchGeolpoAlertBadgeAsync();
        if (string.IsNullOrWhiteSpace(msg))
        {
            AlertBadgeBorder.Visibility = Visibility.Collapsed;
        }
        else
        {
            AlertBadgeText.Text = msg;
            AlertBadgeBorder.Visibility = Visibility.Visible;
        }
    }

    private async Task InitializeWeatherWebViewAsync(CoreWebView2Environment env)
    {
        try
        {
            await WeatherWebView.EnsureCoreWebView2Async(env);
            var core = WeatherWebView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.UserAgent = MobileUserAgent;
            core.NewWindowRequested += WeatherCore_NewWindowRequested;

            _weatherInitialized = true;
            _weatherRefreshTimer.Start();

            var region = WeatherRegionSelector.SelectedItem as WeatherRegion ?? GimpoWeatherRegions[0];
            core.Navigate(region.Url);
        }
        catch
        {
            _weatherInitialized = false;
        }
    }

    private void WeatherCore_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.Uri)) return;
        e.Handled = true;
        WeatherWebView.CoreWebView2?.Navigate(e.Uri);
    }

    private void UpdateClock()
    {
        ClockText.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        LiveIndicatorDot.Opacity = DateTime.Now.Second % 2 == 0 ? 1.0 : 0.45;
    }

    private async Task ApplyPresetAsync(params string[] cameraIds)
    {
        var tasks = new List<Task>();
        for (int i = 0; i < Math.Min(_tiles.Length, cameraIds.Length); i++)
        {
            tasks.Add(_tiles[i].SelectCameraByIdAsync(cameraIds[i]));
        }
        await Task.WhenAll(tasks);
    }

    private async void BtnPresetGeolpoPungmu_Click(object sender, RoutedEventArgs e) =>
        await ApplyPresetAsync("CCTV049", "CCTV036", "CCTV041", "CCTV040");

    private async void BtnPresetGeolpo_Click(object sender, RoutedEventArgs e) =>
        await ApplyPresetAsync("CCTV049", "CCTV036", "CCTV028", "CCTV039");

    private async void BtnPresetHangang_Click(object sender, RoutedEventArgs e) =>
        await ApplyPresetAsync("CCTV103", "CCTV104", "CCTV014", "CCTV044");

    private void BtnTheme_Click(object sender, RoutedEventArgs e)
    {
        _isDarkTheme = !_isDarkTheme;
        BtnTheme.Content = _isDarkTheme ? "테마: 어둡게" : "테마: 밝게";

        var bg = new SolidColorBrush(_isDarkTheme ? Color.FromRgb(9, 13, 22) : Color.FromRgb(241, 245, 249));
        var panel = new SolidColorBrush(_isDarkTheme ? Color.FromRgb(15, 23, 42) : Color.FromRgb(255, 255, 255));
        var border = new SolidColorBrush(_isDarkTheme ? Color.FromRgb(30, 41, 59) : Color.FromRgb(203, 213, 225));
        var text = new SolidColorBrush(_isDarkTheme ? Color.FromRgb(241, 245, 249) : Color.FromRgb(15, 23, 42));

        RootGrid.Background = bg;
        TopBarBorder.Background = panel;
        TopBarBorder.BorderBrush = border;
        TitleText.Foreground = text;
        WeatherPanel.Background = panel;
        WeatherPanel.BorderBrush = border;
        WeatherHeaderBorder.Background = panel;
        WeatherHeaderBorder.BorderBrush = border;
        StockPanel.Background = panel;
        StockPanel.BorderBrush = border;
        StockHeaderBorder.Background = panel;
        StockHeaderBorder.BorderBrush = border;
        ClockBorder.Background = panel;
        ClockBorder.BorderBrush = border;
    }

    private void Tile_MaximizeToggleRequested(object? sender, EventArgs e)
    {
        if (sender is not CctvTileControl tile) return;
        if (_maximizedTile == tile) RestoreQuadLayout();
        else MaximizeTile(tile);
    }

    private void MaximizeTile(CctvTileControl target)
    {
        _maximizedTile = target;
        BtnRestoreQuad.IsEnabled = true;

        var targetRow = Grid.GetRow(target);
        var targetCol = Grid.GetColumn(target);

        Row0.Height = targetRow == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Row1.Height = targetRow == 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Col0.Width = targetCol == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Col1.Width = targetCol == 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        foreach (var tile in _tiles)
        {
            var isTarget = tile == target;
            tile.Visibility = isTarget ? Visibility.Visible : Visibility.Collapsed;
            tile.SetMaximizedVisual(isTarget);
        }
    }

    private void RestoreQuadLayout()
    {
        _maximizedTile = null;
        BtnRestoreQuad.IsEnabled = false;

        Row0.Height = new GridLength(1, GridUnitType.Star);
        Row1.Height = new GridLength(1, GridUnitType.Star);
        Col0.Width = new GridLength(1, GridUnitType.Star);
        Col1.Width = new GridLength(1, GridUnitType.Star);

        foreach (var tile in _tiles)
        {
            tile.Visibility = Visibility.Visible;
            tile.SetMaximizedVisual(false);
        }
    }

    private void WeatherRegionSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressWeatherSelection || !_weatherInitialized) return;
        if (WeatherRegionSelector.SelectedItem is not WeatherRegion region) return;
        WeatherWebView.CoreWebView2?.Navigate(region.Url);
    }

    private void BtnWeatherHome_Click(object sender, RoutedEventArgs e)
    {
        _suppressWeatherSelection = true;
        WeatherRegionSelector.SelectedIndex = 0;
        _suppressWeatherSelection = false;
        if (_weatherInitialized) WeatherWebView.CoreWebView2?.Navigate(GimpoWeatherRegions[0].Url);
    }

    private void BtnWeatherReload_Click(object sender, RoutedEventArgs e)
    {
        if (_weatherInitialized) WeatherWebView.CoreWebView2?.Reload();
    }

    private async void BtnStockReload_Click(object sender, RoutedEventArgs e) => await RefreshStocksAsync();

    private void BtnToggleWeather_Click(object sender, RoutedEventArgs e)
    {
        if (_isWeatherVisible)
        {
            _savedCctvWidth = CctvAreaColumn.Width;
            _savedWeatherWidth = WeatherAreaColumn.Width;

            RightColumnGrid.Visibility = Visibility.Collapsed;
            MainSplitter.Visibility = Visibility.Collapsed;
            SplitterColumn.Width = new GridLength(0);
            WeatherAreaColumn.Width = new GridLength(0);
            CctvAreaColumn.Width = new GridLength(1, GridUnitType.Star);

            _isWeatherVisible = false;
            BtnToggleWeather.Content = "우측 패널: 꺼짐";
        }
        else
        {
            RightColumnGrid.Visibility = Visibility.Visible;
            MainSplitter.Visibility = Visibility.Visible;
            CctvAreaColumn.Width = _savedCctvWidth;
            SplitterColumn.Width = new GridLength(6);
            WeatherAreaColumn.Width = _savedWeatherWidth;

            _isWeatherVisible = true;
            BtnToggleWeather.Content = "우측 패널: 켜짐";
        }
    }

    private async void BtnFitMode_Click(object sender, RoutedEventArgs e)
    {
        _coverFit = !_coverFit;
        BtnFitMode.Content = _coverFit ? "비율: 꽉 채우기" : "비율: 원본 유지";
        await Task.WhenAll(_tiles.Select(t => t.SetFitModeAsync(_coverFit)));
    }

    private void BtnRestoreQuad_Click(object sender, RoutedEventArgs e) => RestoreQuadLayout();

    private async void BtnRefreshAll_Click(object sender, RoutedEventArgs e)
    {
        await Task.WhenAll(_tiles.Select(t => t.ReloadStreamAsync()));
        if (_weatherInitialized) WeatherWebView.CoreWebView2?.Reload();
        await RefreshStocksAsync();
    }

    private void BtnFullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _previousWindowState = WindowState;
            _previousWindowStyle = WindowStyle;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            _isFullscreen = true;
            BtnFullscreen.Content = "창 모드 (F11)";
        }
        else
        {
            WindowStyle = _previousWindowStyle;
            WindowState = _previousWindowState;
            _isFullscreen = false;
            BtnFullscreen.Content = "전체화면 (F11)";
        }
    }

    private async void MainWindow_KeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.F11: ToggleFullscreen(); e.Handled = true; break;
            case Key.Escape:
                if (_maximizedTile is not null) { RestoreQuadLayout(); e.Handled = true; }
                else if (_isFullscreen) { ToggleFullscreen(); e.Handled = true; }
                break;
            case Key.F5:
                await Task.WhenAll(_tiles.Select(t => t.ReloadStreamAsync()));
                if (_weatherInitialized) WeatherWebView.CoreWebView2?.Reload();
                await RefreshStocksAsync();
                e.Handled = true;
                break;
            case Key.D1 or Key.NumPad1: Tile_MaximizeToggleRequested(Tile1, EventArgs.Empty); break;
            case Key.D2 or Key.NumPad2: Tile_MaximizeToggleRequested(Tile2, EventArgs.Empty); break;
            case Key.D3 or Key.NumPad3: Tile_MaximizeToggleRequested(Tile3, EventArgs.Empty); break;
            case Key.D4 or Key.NumPad4: Tile_MaximizeToggleRequested(Tile4, EventArgs.Empty); break;
        }
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        _clockTimer.Stop();
        _weatherRefreshTimer.Stop();
        _stockRefreshTimer.Stop();

        foreach (var tile in _tiles) tile.DisposeWebView();

        if (WeatherWebView.CoreWebView2 is not null)
            WeatherWebView.CoreWebView2.NewWindowRequested -= WeatherCore_NewWindowRequested;
        WeatherWebView.Dispose();
    }
}
