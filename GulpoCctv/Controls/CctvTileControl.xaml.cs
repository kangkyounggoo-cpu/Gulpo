using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GulpoCctv.Models;
using Microsoft.Web.WebView2.Core;

namespace GulpoCctv.Controls;

/// <summary>
/// 2x2 대시보드의 개별 CCTV 셀. WebView2를 통해 HLS 실시간 영상을 여백 없이 재생합니다.
/// </summary>
public partial class CctvTileControl : UserControl
{
    private const string VirtualHostName = "app.local";

    private static readonly SolidColorBrush PlayingBrush = new(Color.FromRgb(16, 185, 129));
    private static readonly SolidColorBrush ConnectingBrush = new(Color.FromRgb(245, 158, 11));
    private static readonly SolidColorBrush ErrorBrush = new(Color.FromRgb(239, 68, 68));

    private bool _isInitialized;
    private bool _suppressSelectionEvent;
    private bool _coverFit = true;
    private CctvCamera? _currentCamera;

    public int ChannelNumber { get; private set; }
    public bool IsMaximized { get; private set; }

    public event EventHandler? MaximizeToggleRequested;

    public CctvTileControl()
    {
        InitializeComponent();
    }

    public async Task InitializeAsync(
        int channelNumber,
        CoreWebView2Environment environment,
        string assetsFolderPath,
        IReadOnlyList<CctvCamera> availableCameras,
        CctvCamera initialCamera,
        bool coverFit)
    {
        ChannelNumber = channelNumber;
        ChannelLabel.Text = $"CAM {channelNumber}";
        _coverFit = coverFit;
        _currentCamera = initialCamera;

        SetCameraOptions(availableCameras, initialCamera);
        UpdateHeaderMetadata(initialCamera);

        try
        {
            await WebView.EnsureCoreWebView2Async(environment);

            var core = WebView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.AreDevToolsEnabled = false;

            core.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                assetsFolderPath,
                CoreWebView2HostResourceAccessKind.Allow);

            core.WebMessageReceived += Core_WebMessageReceived;

            _isInitialized = true;

            var fit = coverFit ? "cover" : "contain";
            var playerUrl = $"https://{VirtualHostName}/player.html?url={Uri.EscapeDataString(initialCamera.StreamUrl)}&fit={fit}";
            core.Navigate(playerUrl);
        }
        catch (Exception ex)
        {
            SetStatus("초기화 오류", ErrorBrush);
            StatusText.ToolTip = ex.Message;
        }
    }

    public void UpdateCameraOptions(IReadOnlyList<CctvCamera> availableCameras)
    {
        var selected = _currentCamera;
        SetCameraOptions(availableCameras, selected);
    }

    public async Task SelectCameraByIdAsync(string cameraId)
    {
        if (CameraSelector.ItemsSource is not IEnumerable<CctvCamera> items) return;
        var match = items.FirstOrDefault(c => c.Id == cameraId);
        if (match is null || _currentCamera?.Id == match.Id) return;

        _suppressSelectionEvent = true;
        try
        {
            CameraSelector.SelectedItem = match;
        }
        finally
        {
            _suppressSelectionEvent = false;
        }

        _currentCamera = match;
        UpdateHeaderMetadata(match);
        SetStatus("연결 중", ConnectingBrush);

        if (_isInitialized && WebView.CoreWebView2 is not null)
        {
            var urlLiteral = JsonSerializer.Serialize(match.StreamUrl);
            await WebView.CoreWebView2.ExecuteScriptAsync($"window.gulpoPlayer?.loadStream({urlLiteral});");
        }
    }

    public async Task SetFitModeAsync(bool coverFit)
    {
        _coverFit = coverFit;
        if (!_isInitialized || WebView.CoreWebView2 is null) return;

        var mode = coverFit ? "cover" : "contain";
        await WebView.CoreWebView2.ExecuteScriptAsync($"window.gulpoPlayer?.setFitMode('{mode}');");
    }

    public async Task ReloadStreamAsync()
    {
        if (!_isInitialized || WebView.CoreWebView2 is null) return;
        SetStatus("재연결 중", ConnectingBrush);
        await WebView.CoreWebView2.ExecuteScriptAsync("window.gulpoPlayer?.reload();");
    }

    public void SetMaximizedVisual(bool isMaximized)
    {
        IsMaximized = isMaximized;
        BtnMaximize.Content = isMaximized ? "🗗" : "⛶";
        BtnMaximize.ToolTip = isMaximized ? "4분할 화면으로 복귀 (Esc)" : "단독 크게 보기 (영상 더블클릭)";
    }

    public void DisposeWebView()
    {
        if (WebView.CoreWebView2 is not null)
        {
            WebView.CoreWebView2.WebMessageReceived -= Core_WebMessageReceived;
        }
        WebView.Dispose();
    }

    private void SetCameraOptions(IReadOnlyList<CctvCamera> availableCameras, CctvCamera? target)
    {
        _suppressSelectionEvent = true;
        try
        {
            var list = availableCameras.ToList();
            if (target is not null && list.All(c => c.Id != target.Id))
            {
                list.Insert(0, target);
            }

            CameraSelector.ItemsSource = list;
            if (target is not null)
            {
                CameraSelector.SelectedItem = list.FirstOrDefault(c => c.Id == target.Id) ?? list.FirstOrDefault();
            }
        }
        finally
        {
            _suppressSelectionEvent = false;
        }
    }

    private void UpdateHeaderMetadata(CctvCamera camera)
    {
        AddressText.Text = string.IsNullOrWhiteSpace(camera.Address)
            ? $"{camera.DistanceKm:0.0}km"
            : $"{camera.Address} · {camera.DistanceKm:0.0}km";
    }

    private void SetStatus(string label, Brush dotBrush)
    {
        StatusText.Text = label;
        StatusDot.Fill = dotBrush;
    }

    private async void CameraSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvent) return;
        if (CameraSelector.SelectedItem is not CctvCamera selected) return;

        _currentCamera = selected;
        UpdateHeaderMetadata(selected);
        SetStatus("연결 중", ConnectingBrush);

        if (_isInitialized && WebView.CoreWebView2 is not null)
        {
            var urlLiteral = JsonSerializer.Serialize(selected.StreamUrl);
            await WebView.CoreWebView2.ExecuteScriptAsync($"window.gulpoPlayer?.loadStream({urlLiteral});");
        }
    }

    private async void BtnReload_Click(object sender, RoutedEventArgs e)
    {
        await ReloadStreamAsync();
    }

    private void BtnMaximize_Click(object sender, RoutedEventArgs e)
    {
        MaximizeToggleRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Core_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp)) return;

            var msgType = typeProp.GetString();
            if (msgType == "toggleMaximize")
            {
                Dispatcher.Invoke(() => MaximizeToggleRequested?.Invoke(this, EventArgs.Empty));
                return;
            }

            if (msgType == "status")
            {
                var state = root.TryGetProperty("state", out var s) ? s.GetString() : string.Empty;
                var detail = root.TryGetProperty("detail", out var d) ? d.GetString() : string.Empty;

                Dispatcher.Invoke(() =>
                {
                    switch (state)
                    {
                        case "playing":
                            SetStatus(string.IsNullOrWhiteSpace(detail) ? "LIVE" : detail, PlayingBrush);
                            break;
                        case "buffering":
                            SetStatus("버퍼링", ConnectingBrush);
                            break;
                        case "reconnecting":
                            SetStatus("재연결", ConnectingBrush);
                            break;
                        case "error":
                            SetStatus("연결 오류", ErrorBrush);
                            break;
                        default:
                            SetStatus("연결 중", ConnectingBrush);
                            break;
                    }
                });
            }
        }
        catch
        {
            // Ignore malformed messages from WebView
        }
    }
}
