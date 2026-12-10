using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GulpoCctv;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// Gimpo Geolpo-dong Smart CCTV Traffic & Safety Monitoring Dashboard
/// </summary>
public partial class MainWindow : Window
{
    // Selected Camera (1 ~ 4)
    private int _selectedCameraId = 1;
    private bool _isSingleView = false;
    private bool _isAiEnabled = true;
    private bool _isNightMode = false;

    // PTZ Transform states for each camera [1..4]
    private readonly double[] _panX = new double[5];
    private readonly double[] _panY = new double[5];
    private readonly double[] _zoom = new double[] { 1.0, 1.0, 1.0, 1.0, 1.0 };

    // Timers
    private readonly DispatcherTimer _renderTimer;
    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _eventTimer;

    // Simulation Data for 4 Cameras
    private readonly List<SimulatedCar> _cam1Vehicles = new();
    private readonly List<SimulatedPedestrian> _cam1Pedestrians = new();
    private readonly List<SimulatedCar> _cam2Vehicles = new();
    private readonly List<SimulatedCar> _cam3Vehicles = new();
    private readonly List<SimulatedCar> _cam4Vehicles = new();
    private double _goldLineTrainX = -200;
    private FrameworkElement? _goldLineTrainShape;

    // Cam 1 Traffic Signal state
    // 0: NS Green, EW Red | 1: NS Yellow, EW Red | 2: NS Red, EW Green | 3: NS Red, EW Yellow
    private int _cam1SignalState = 0;
    private double _cam1SignalTimer = 0;

    // Random generator
    private readonly Random _rand = new();

    // Camera Metadata
    private record CameraInfo(int Id, string Name, string Road, string LatLon, string Resolution, string Codec, string Bitrate, string Manufacturer);
    private readonly Dictionary<int, CameraInfo> _camInfoMap = new()
    {
        [1] = new CameraInfo(1, "걸포사거리 (걸포중앙공원 교차로)", "북변우회로 / 걸포중앙공원로", "37.6291°N, 126.7075°E", "3840 x 2160 (4K UHD)", "H.265 / CBR", "4.2 Mbps", "Hanwha Vision XNO-C8083R"),
        [2] = new CameraInfo(2, "걸포북변역 (골드라인 환승센터)", "김포대로 / 북변환승센터", "37.6318°N, 126.7112°E", "1920 x 1080 (1080P FHD)", "H.265 / CBR", "4.1 Mbps", "Hanwha Vision QNV-C8011R"),
        [3] = new CameraInfo(3, "김포한강로 걸포IC (서울·강화 방면)", "김포한강로 램프 교차로", "37.6432°N, 126.7038°E", "3840 x 2160 (4K UHD)", "H.265 / VBR", "4.4 Mbps", "Hikvision DS-2CD5A46G0"),
        [4] = new CameraInfo(4, "일산대교 남단 (교량·톨게이트 진입)", "국지도 98호선 일산대교 남단", "37.6521°N, 126.7015°E", "1920 x 1080 (1080P FHD)", "H.265 / CBR", "4.3 Mbps", "Axis Q1785-LE")
    };

    public MainWindow()
    {
        InitializeComponent();

        // 1. Live Render Animation Timer (~30 FPS)
        _renderTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(33)
        };
        _renderTimer.Tick += RenderTimer_Tick;

        // 2. Clock & Pulse Timer (100ms)
        _clockTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _clockTimer.Tick += ClockTimer_Tick;

        // 3. Event Generator Timer (every 6 seconds)
        _eventTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(6)
        };
        _eventTimer.Tick += EventTimer_Tick;

        Loaded += MainWindow_Loaded;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        // Initial setup for all 4 camera scenes
        SetupCamera1Scene();
        SetupCamera2Scene();
        SetupCamera3Scene();
        SetupCamera4Scene();

        // Update selected camera details
        UpdateSelectedCameraView();

        // Populate initial event logs
        AddEventLog("관제 시스템 초기화 완료 (김포시 스마트시티 플랫폼 연동)");
        AddEventLog("[CAM-01] 걸포사거리 지능형 영상 분석 활성화");
        AddEventLog("[CAM-02] 걸포북변역 버스환승센터 실시간 모니터링");
        AddEventLog("[CAM-03] 김포한강로 걸포IC 차량 속도 감지 정상");
        AddEventLog("[CAM-04] 일산대교 남단 교량 진입로 영상 스트림 수신");

        // Start timers
        _renderTimer.Start();
        _clockTimer.Start();
        _eventTimer.Start();

        // Handle window resize to re-layout backgrounds
        CanvasCam1.SizeChanged += (s, ev) => SetupCamera1Scene();
        CanvasCam2.SizeChanged += (s, ev) => SetupCamera2Scene();
        CanvasCam3.SizeChanged += (s, ev) => SetupCamera3Scene();
        CanvasCam4.SizeChanged += (s, ev) => SetupCamera4Scene();
    }

    #region Scene Setups & Background Rendering

    // -------------------------------------------------------------
    // CAM 1: 걸포사거리 (4-Way Crossroad Intersection)
    // -------------------------------------------------------------
    private void SetupCamera1Scene()
    {
        CanvasCam1.Children.Clear();
        _cam1Vehicles.Clear();
        _cam1Pedestrians.Clear();

        double w = CanvasCam1.ActualWidth > 0 ? CanvasCam1.ActualWidth : 500;
        double h = CanvasCam1.ActualHeight > 0 ? CanvasCam1.ActualHeight : 320;

        double roadW = 120;
        double cx = w / 2;
        double cy = h / 2;

        // Ground / Sidewalks
        var ground = new Rectangle { Width = w, Height = h, Fill = new SolidColorBrush(Color.FromRgb(18, 26, 38)) };
        CanvasCam1.Children.Add(ground);

        // North-South Road
        var roadNS = new Rectangle
        {
            Width = roadW,
            Height = h,
            Fill = new SolidColorBrush(Color.FromRgb(30, 41, 59))
        };
        Canvas.SetLeft(roadNS, cx - roadW / 2);
        Canvas.SetTop(roadNS, 0);
        CanvasCam1.Children.Add(roadNS);

        // East-West Road
        var roadEW = new Rectangle
        {
            Width = w,
            Height = roadW,
            Fill = new SolidColorBrush(Color.FromRgb(30, 41, 59))
        };
        Canvas.SetLeft(roadEW, 0);
        Canvas.SetTop(roadEW, cy - roadW / 2);
        CanvasCam1.Children.Add(roadEW);

        // Intersection Center
        var centerBox = new Rectangle
        {
            Width = roadW,
            Height = roadW,
            Fill = new SolidColorBrush(Color.FromRgb(34, 46, 66))
        };
        Canvas.SetLeft(centerBox, cx - roadW / 2);
        Canvas.SetTop(centerBox, cy - roadW / 2);
        CanvasCam1.Children.Add(centerBox);

        // Yellow Double Center Lines
        DrawCenterLines(CanvasCam1, cx, 0, cx, cy - roadW / 2); // North
        DrawCenterLines(CanvasCam1, cx, cy + roadW / 2, cx, h); // South
        DrawCenterLines(CanvasCam1, 0, cy, cx - roadW / 2, cy); // West
        DrawCenterLines(CanvasCam1, cx + roadW / 2, cy, w, cy); // East

        // Zebra Crosswalks
        DrawCrosswalk(CanvasCam1, cx - roadW / 2 + 5, cy - roadW / 2 - 22, roadW - 10, 18, true); // North
        DrawCrosswalk(CanvasCam1, cx - roadW / 2 + 5, cy + roadW / 2 + 4, roadW - 10, 18, true);  // South
        DrawCrosswalk(CanvasCam1, cx - roadW / 2 - 22, cy - roadW / 2 + 5, 18, roadW - 10, false); // West
        DrawCrosswalk(CanvasCam1, cx + roadW / 2 + 4, cy - roadW / 2 + 5, 18, roadW - 10, false);  // East

        // Stop Lines (White solid)
        DrawStopLine(CanvasCam1, cx, cy - roadW / 2 - 26, roadW / 2 - 5, true); // NS North
        DrawStopLine(CanvasCam1, cx - roadW / 2 + 5, cy + roadW / 2 + 26, roadW / 2 - 5, true); // NS South
        DrawStopLine(CanvasCam1, cx - roadW / 2 - 26, cy, roadW / 2 - 5, false); // EW West
        DrawStopLine(CanvasCam1, cx + roadW / 2 + 26, cy - roadW / 2 + 5, roadW / 2 - 5, false); // EW East

        // Add initial vehicles
        // Direction 0: West->East, 1: East->West, 2: North->South, 3: South->North
        AddVehicleToScene(CanvasCam1, _cam1Vehicles, 1, 0, cx - 180, cy + 22, 2.2, "승용차", "CAR-101", Color.FromRgb(59, 130, 246));
        AddVehicleToScene(CanvasCam1, _cam1Vehicles, 1, 0, cx - 290, cy + 44, 2.6, "택시", "TAXI-22", Color.FromRgb(245, 158, 11));
        AddVehicleToScene(CanvasCam1, _cam1Vehicles, 1, 1, cx + 160, cy - 26, 2.1, "SUV", "SUV-308", Color.FromRgb(239, 68, 68));
        AddVehicleToScene(CanvasCam1, _cam1Vehicles, 1, 1, cx + 280, cy - 48, 1.9, "버스", "BUS-90", Color.FromRgb(16, 185, 129), 42, 16);
        AddVehicleToScene(CanvasCam1, _cam1Vehicles, 1, 2, cx + 24, cy - 140, 2.3, "승용차", "CAR-405", Color.FromRgb(241, 245, 249));
        AddVehicleToScene(CanvasCam1, _cam1Vehicles, 1, 3, cx - 28, cy + 130, 2.0, "트럭", "TRK-55", Color.FromRgb(100, 116, 139), 36, 15);

        // Add Pedestrians on crosswalk
        AddPedestrianToScene(CanvasCam1, _cam1Pedestrians, cx - 35, cy - roadW / 2 - 13, 0.8, "보행자-01");
        AddPedestrianToScene(CanvasCam1, _cam1Pedestrians, cx + 20, cy + roadW / 2 + 13, -0.7, "보행자-02");

        ApplyCameraTransform(1, CanvasCam1);
    }

    // -------------------------------------------------------------
    // CAM 2: 걸포북변역 (Geolpo-Bukbyeon Station & Bus Bay)
    // -------------------------------------------------------------
    private void SetupCamera2Scene()
    {
        CanvasCam2.Children.Clear();
        _cam2Vehicles.Clear();

        double w = CanvasCam2.ActualWidth > 0 ? CanvasCam2.ActualWidth : 500;
        double h = CanvasCam2.ActualHeight > 0 ? CanvasCam2.ActualHeight : 320;

        // Ground
        var ground = new Rectangle { Width = w, Height = h, Fill = new SolidColorBrush(Color.FromRgb(15, 23, 42)) };
        CanvasCam2.Children.Add(ground);

        // Top Area: Elevated Light Rail Track (김포골드라인)
        var railwayBed = new Rectangle
        {
            Width = w,
            Height = 48,
            Fill = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Stroke = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
            StrokeThickness = 1
        };
        Canvas.SetLeft(railwayBed, 0);
        Canvas.SetTop(railwayBed, 12);
        CanvasCam2.Children.Add(railwayBed);

        // Rail Lines
        for (int r = 0; r < 2; r++)
        {
            var rail1 = new Line { X1 = 0, Y1 = 24 + r * 16, X2 = w, Y2 = 24 + r * 16, Stroke = new SolidColorBrush(Color.FromRgb(217, 119, 6)), StrokeThickness = 2 };
            CanvasCam2.Children.Add(rail1);
        }

        // Station Label Banner
        var stationBanner = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(200, 15, 23, 42)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2, 6, 2)
        };
        var stText = new TextBlock
        {
            Text = "김포골드라인 [걸포북변역 1번출구] 환승센터",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36))
        };
        stationBanner.Child = stText;
        Canvas.SetLeft(stationBanner, 16);
        Canvas.SetTop(stationBanner, 66);
        CanvasCam2.Children.Add(stationBanner);

        // Gimpo Goldline Train shape
        var train = new Border
        {
            Width = 140,
            Height = 22,
            Background = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(254, 240, 138)),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(4)
        };
        var trainText = new TextBlock
        {
            Text = "김포골드라인 양촌행 (2량)",
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        train.Child = trainText;
        Canvas.SetLeft(train, _goldLineTrainX);
        Canvas.SetTop(train, 25);
        CanvasCam2.Children.Add(train);
        _goldLineTrainShape = train;

        // Main Road (태장로)
        double roadY = 100;
        double roadH = 130;
        var mainRoad = new Rectangle { Width = w, Height = roadH, Fill = new SolidColorBrush(Color.FromRgb(30, 41, 59)) };
        Canvas.SetLeft(mainRoad, 0);
        Canvas.SetTop(mainRoad, roadY);
        CanvasCam2.Children.Add(mainRoad);

        // Center divider
        var divider = new Line { X1 = 0, Y1 = roadY + roadH / 2, X2 = w, Y2 = roadY + roadH / 2, Stroke = new SolidColorBrush(Color.FromRgb(245, 158, 11)), StrokeThickness = 3 };
        CanvasCam2.Children.Add(divider);

        // Lane markings
        DrawDashedLane(CanvasCam2, 0, roadY + roadH * 0.25, w, roadY + roadH * 0.25);
        DrawDashedLane(CanvasCam2, 0, roadY + roadH * 0.75, w, roadY + roadH * 0.75);

        // Bus Transit Bay (Bottom Area)
        var busBay = new Rectangle
        {
            Width = 240,
            Height = 36,
            Fill = new SolidColorBrush(Color.FromArgb(140, 6, 78, 59)),
            Stroke = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            StrokeThickness = 1.5,
            StrokeDashArray = new DoubleCollection { 4, 2 }
        };
        Canvas.SetLeft(busBay, 120);
        Canvas.SetTop(busBay, roadY + roadH + 6);
        CanvasCam2.Children.Add(busBay);

        var busBayLabel = new TextBlock
        {
            Text = "BUS STOP / 환승 정류장",
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153))
        };
        Canvas.SetLeft(busBayLabel, 130);
        Canvas.SetTop(busBayLabel, roadY + roadH + 14);
        CanvasCam2.Children.Add(busBayLabel);

        // Add vehicles
        AddVehicleToScene(CanvasCam2, _cam2Vehicles, 2, 0, 50, roadY + 80, 2.5, "승용차", "CAR-201", Color.FromRgb(59, 130, 246));
        AddVehicleToScene(CanvasCam2, _cam2Vehicles, 2, 0, 260, roadY + 98, 2.2, "택시", "TAXI-88", Color.FromRgb(245, 158, 11));
        AddVehicleToScene(CanvasCam2, _cam2Vehicles, 2, 0, 140, roadY + roadH + 10, 0, "광역버스", "G6000", Color.FromRgb(220, 38, 38), 50, 18, isBusStopping: true);
        AddVehicleToScene(CanvasCam2, _cam2Vehicles, 2, 1, 380, roadY + 12, 2.6, "승용차", "CAR-208", Color.FromRgb(241, 245, 249));
        AddVehicleToScene(CanvasCam2, _cam2Vehicles, 2, 1, 180, roadY + 36, 2.0, "시내버스", "BUS-33", Color.FromRgb(16, 185, 129), 46, 17);

        ApplyCameraTransform(2, CanvasCam2);
    }

    // -------------------------------------------------------------
    // CAM 3: 김포한강로 걸포IC (Expressway & Merging Ramp)
    // -------------------------------------------------------------
    private void SetupCamera3Scene()
    {
        CanvasCam3.Children.Clear();
        _cam3Vehicles.Clear();

        double w = CanvasCam3.ActualWidth > 0 ? CanvasCam3.ActualWidth : 500;
        double h = CanvasCam3.ActualHeight > 0 ? CanvasCam3.ActualHeight : 320;

        // Ground / Embankment
        var ground = new Rectangle { Width = w, Height = h, Fill = new SolidColorBrush(Color.FromRgb(16, 24, 39)) };
        CanvasCam3.Children.Add(ground);

        // Main Expressway (김포한강로 본선 - 서울/강화 방면 4차선)
        double expY = 50;
        double expH = 120;
        var expressway = new Rectangle { Width = w, Height = expH, Fill = new SolidColorBrush(Color.FromRgb(30, 41, 59)) };
        Canvas.SetLeft(expressway, 0);
        Canvas.SetTop(expressway, expY);
        CanvasCam3.Children.Add(expressway);

        // Concrete Guardrail / Median
        var median = new Rectangle { Width = w, Height = 6, Fill = new SolidColorBrush(Color.FromRgb(71, 85, 105)) };
        Canvas.SetLeft(median, 0);
        Canvas.SetTop(median, expY + expH / 2 - 3);
        CanvasCam3.Children.Add(median);

        // Dashed lines
        DrawDashedLane(CanvasCam3, 0, expY + expH * 0.25, w, expY + expH * 0.25);
        DrawDashedLane(CanvasCam3, 0, expY + expH * 0.75, w, expY + expH * 0.75);

        // IC Curved Ramp (진출입 연결로)
        var rampPath = new Path
        {
            Stroke = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            StrokeThickness = 48,
            Data = Geometry.Parse($"M 0,{h - 20} Q {w * 0.45},{h - 30} {w * 0.8},{expY + expH - 10} L {w},{expY + expH - 10}")
        };
        CanvasCam3.Children.Add(rampPath);

        // Ramp dashed lane line
        var rampLine = new Path
        {
            Stroke = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            StrokeThickness = 2,
            StrokeDashArray = new DoubleCollection { 6, 4 },
            Data = Geometry.Parse($"M 0,{h - 20} Q {w * 0.45},{h - 30} {w * 0.8},{expY + expH - 10} L {w},{expY + expH - 10}")
        };
        CanvasCam3.Children.Add(rampLine);

        // Directional Highway Signboard
        var gantry = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(5, 150, 105)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(8, 3, 8, 3)
        };
        var signText = new TextBlock
        {
            Text = "◀ 올림픽대로(서울) 20km | 걸포IC | 강화 16km ▶",
            FontSize = 10,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White
        };
        gantry.Child = signText;
        Canvas.SetLeft(gantry, w * 0.4 - 100);
        Canvas.SetTop(gantry, expY - 32);
        CanvasCam3.Children.Add(gantry);

        // Add High-Speed Vehicles
        AddVehicleToScene(CanvasCam3, _cam3Vehicles, 3, 0, 40, expY + 70, 3.8, "승용차", "CAR-301", Color.FromRgb(239, 68, 68));
        AddVehicleToScene(CanvasCam3, _cam3Vehicles, 3, 0, 260, expY + 92, 3.4, "SUV", "SUV-315", Color.FromRgb(59, 130, 246));
        AddVehicleToScene(CanvasCam3, _cam3Vehicles, 3, 1, 390, expY + 12, 4.0, "승용차", "CAR-320", Color.FromRgb(245, 158, 11));
        AddVehicleToScene(CanvasCam3, _cam3Vehicles, 3, 1, 180, expY + 34, 3.2, "트럭", "TRK-33", Color.FromRgb(148, 163, 184), 44, 16);
        // Ramp vehicle
        AddVehicleToScene(CanvasCam3, _cam3Vehicles, 3, 0, 120, h - 36, 2.5, "승용차", "RAMP-01", Color.FromRgb(241, 245, 249));

        ApplyCameraTransform(3, CanvasCam3);
    }

    // -------------------------------------------------------------
    // CAM 4: 일산대교 남단 (Ilsan Bridge Approach & Toll Gate)
    // -------------------------------------------------------------
    private void SetupCamera4Scene()
    {
        CanvasCam4.Children.Clear();
        _cam4Vehicles.Clear();

        double w = CanvasCam4.ActualWidth > 0 ? CanvasCam4.ActualWidth : 500;
        double h = CanvasCam4.ActualHeight > 0 ? CanvasCam4.ActualHeight : 320;

        // Han River Background (Dark River Water)
        var water = new Rectangle
        {
            Width = w,
            Height = h,
            Fill = new LinearGradientBrush(Color.FromRgb(10, 30, 50), Color.FromRgb(6, 18, 32), 45)
        };
        CanvasCam4.Children.Add(water);

        // Bridge Deck spanning across the screen
        double bridgeY = 60;
        double bridgeH = 140;
        var bridgeDeck = new Rectangle
        {
            Width = w,
            Height = bridgeH,
            Fill = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            Stroke = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            StrokeThickness = 3
        };
        Canvas.SetLeft(bridgeDeck, 0);
        Canvas.SetTop(bridgeDeck, bridgeY);
        CanvasCam4.Children.Add(bridgeDeck);

        // Center Barrier
        var barrier = new Rectangle { Width = w, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(148, 163, 184)) };
        Canvas.SetLeft(barrier, 0);
        Canvas.SetTop(barrier, bridgeY + bridgeH / 2 - 4);
        CanvasCam4.Children.Add(barrier);

        // Lane markings (6 lanes total)
        DrawDashedLane(CanvasCam4, 0, bridgeY + bridgeH * 0.18, w, bridgeY + bridgeH * 0.18);
        DrawDashedLane(CanvasCam4, 0, bridgeY + bridgeH * 0.34, w, bridgeY + bridgeH * 0.34);
        DrawDashedLane(CanvasCam4, 0, bridgeY + bridgeH * 0.66, w, bridgeY + bridgeH * 0.66);
        DrawDashedLane(CanvasCam4, 0, bridgeY + bridgeH * 0.82, w, bridgeY + bridgeH * 0.82);

        // Bridge Stay Cables & Pylon Tower (일산대교 주탑)
        double pylonX = w * 0.72;
        var pylon = new Line { X1 = pylonX, Y1 = 0, X2 = pylonX, Y2 = bridgeY + bridgeH + 30, Stroke = new SolidColorBrush(Color.FromRgb(226, 232, 240)), StrokeThickness = 6 };
        CanvasCam4.Children.Add(pylon);

        for (int i = 1; i <= 4; i++)
        {
            var cableL = new Line { X1 = pylonX, Y1 = 15, X2 = pylonX - i * 55, Y2 = bridgeY, Stroke = new SolidColorBrush(Color.FromArgb(180, 203, 213, 225)), StrokeThickness = 1.5 };
            var cableR = new Line { X1 = pylonX, Y1 = 15, X2 = pylonX + i * 55, Y2 = bridgeY, Stroke = new SolidColorBrush(Color.FromArgb(180, 203, 213, 225)), StrokeThickness = 1.5 };
            CanvasCam4.Children.Add(cableL);
            CanvasCam4.Children.Add(cableR);
        }

        // Toll Gate / Hi-Pass Gantry Sign
        var tollSign = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(37, 99, 235)),
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(8, 2, 8, 2)
        };
        var tollText = new TextBlock
        {
            Text = "일산대교 톨게이트 [하이패스 1·2차로 | 화물 3차로]",
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White
        };
        tollSign.Child = tollText;
        Canvas.SetLeft(tollSign, 30);
        Canvas.SetTop(tollSign, bridgeY - 26);
        CanvasCam4.Children.Add(tollSign);

        // Add Heavy Trucks and Cars
        AddVehicleToScene(CanvasCam4, _cam4Vehicles, 4, 0, 80, bridgeY + 80, 3.2, "승용차", "CAR-401", Color.FromRgb(241, 245, 249));
        AddVehicleToScene(CanvasCam4, _cam4Vehicles, 4, 0, 280, bridgeY + 105, 2.5, "컨테이너트럭", "TRK-440", Color.FromRgb(59, 130, 246), 56, 19);
        AddVehicleToScene(CanvasCam4, _cam4Vehicles, 4, 1, 360, bridgeY + 15, 3.0, "SUV", "SUV-412", Color.FromRgb(245, 158, 11));
        AddVehicleToScene(CanvasCam4, _cam4Vehicles, 4, 1, 170, bridgeY + 38, 2.4, "대형화물", "CARGO-82", Color.FromRgb(16, 185, 129), 50, 18);

        ApplyCameraTransform(4, CanvasCam4);
    }

    #endregion

    #region Helper Drawing Functions

    private void DrawCenterLines(Canvas canvas, double x1, double y1, double x2, double y2)
    {
        var line1 = new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = new SolidColorBrush(Color.FromRgb(245, 158, 11)), StrokeThickness = 2 };
        canvas.Children.Add(line1);
    }

    private void DrawCrosswalk(Canvas canvas, double x, double y, double width, double height, bool isHorizontalStripes)
    {
        var container = new Canvas { Width = width, Height = height };
        Canvas.SetLeft(container, x);
        Canvas.SetTop(container, y);

        int count = isHorizontalStripes ? (int)(width / 10) : (int)(height / 10);
        for (int i = 0; i < count; i++)
        {
            var stripe = new Rectangle
            {
                Fill = new SolidColorBrush(Color.FromArgb(220, 241, 245, 249)),
                Width = isHorizontalStripes ? 6 : width,
                Height = isHorizontalStripes ? height : 6
            };
            Canvas.SetLeft(stripe, isHorizontalStripes ? i * 10 : 0);
            Canvas.SetTop(stripe, isHorizontalStripes ? 0 : i * 10);
            container.Children.Add(stripe);
        }
        canvas.Children.Add(container);
    }

    private void DrawStopLine(Canvas canvas, double x, double y, double length, bool isHorizontal)
    {
        var line = new Line
        {
            X1 = x,
            Y1 = y,
            X2 = isHorizontal ? x + length : x,
            Y2 = isHorizontal ? y : y + length,
            Stroke = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            StrokeThickness = 3
        };
        canvas.Children.Add(line);
    }

    private void DrawDashedLane(Canvas canvas, double x1, double y1, double x2, double y2)
    {
        var line = new Line
        {
            X1 = x1,
            Y1 = y1,
            X2 = x2,
            Y2 = y2,
            Stroke = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
            StrokeThickness = 1.5,
            StrokeDashArray = new DoubleCollection { 8, 6 }
        };
        canvas.Children.Add(line);
    }

    #endregion

    #region Vehicle & Pedestrian Classes & Creation

    private class SimulatedCar
    {
        public FrameworkElement Element { get; set; } = null!;
        public Border AiBox { get; set; } = null!;
        public TextBlock AiText { get; set; } = null!;
        public double X { get; set; }
        public double Y { get; set; }
        public double BaseY { get; set; }
        public double Speed { get; set; }
        public int Direction { get; set; } // 0: East, 1: West, 2: South, 3: North
        public string TypeName { get; set; } = "";
        public string PlateNumber { get; set; } = "";
        public bool IsBusStopping { get; set; }
        public double StopTimer { get; set; }
    }

    private class SimulatedPedestrian
    {
        public FrameworkElement Element { get; set; } = null!;
        public Border AiBox { get; set; } = null!;
        public double X { get; set; }
        public double Y { get; set; }
        public double Speed { get; set; }
        public string Name { get; set; } = "";
    }

    private void AddVehicleToScene(Canvas canvas, List<SimulatedCar> list, int camId, int direction,
        double x, double y, double speed, string typeName, string plate, Color carColor,
        double width = 30, double height = 14, bool isBusStopping = false)
    {
        // Container Grid
        var carGrid = new Grid { Width = width, Height = height + 16 };

        // AI Bounding Box & Label
        var aiBox = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(0, 240, 255)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromArgb(40, 0, 240, 255)),
            CornerRadius = new CornerRadius(2),
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(3, 0, 3, 0),
            Margin = new Thickness(0, 0, 0, 2),
            Visibility = _isAiEnabled ? Visibility.Visible : Visibility.Collapsed
        };
        var aiText = new TextBlock
        {
            Text = $"{typeName} [{(int)(speed * 20)}km/h]",
            FontSize = 8,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0, 240, 255)),
            FontFamily = new FontFamily("Consolas, Segoe UI")
        };
        aiBox.Child = aiText;

        // Vehicle Body
        var body = new Border
        {
            Width = width,
            Height = height,
            Background = new SolidColorBrush(carColor),
            CornerRadius = new CornerRadius(3),
            VerticalAlignment = VerticalAlignment.Bottom,
            BorderBrush = new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)),
            BorderThickness = new Thickness(0.5)
        };

        // Headlights & Taillights
        var lightsGrid = new Grid { Width = width, Height = height, VerticalAlignment = VerticalAlignment.Bottom };
        if (direction == 0) // Eastbound
        {
            var head1 = new Ellipse { Width = 3, Height = 3, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 1, 0) };
            var head2 = new Ellipse { Width = 3, Height = 3, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 1, 1) };
            var tail1 = new Ellipse { Width = 2.5, Height = 2.5, Fill = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 1, 0, 0) };
            var tail2 = new Ellipse { Width = 2.5, Height = 2.5, Fill = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(1, 0, 0, 1) };
            lightsGrid.Children.Add(head1);
            lightsGrid.Children.Add(head2);
            lightsGrid.Children.Add(tail1);
            lightsGrid.Children.Add(tail2);
        }
        else if (direction == 1) // Westbound
        {
            var head1 = new Ellipse { Width = 3, Height = 3, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 1, 0, 0) };
            var head2 = new Ellipse { Width = 3, Height = 3, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(1, 0, 0, 1) };
            var tail1 = new Ellipse { Width = 2.5, Height = 2.5, Fill = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 1, 0) };
            var tail2 = new Ellipse { Width = 2.5, Height = 2.5, Fill = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 1, 1) };
            lightsGrid.Children.Add(head1);
            lightsGrid.Children.Add(head2);
            lightsGrid.Children.Add(tail1);
            lightsGrid.Children.Add(tail2);
        }
        else // North/South
        {
            // Vertical orientation swap width/height
            carGrid.Width = height;
            carGrid.Height = width + 14;
            body.Width = height;
            body.Height = width;
            lightsGrid.Width = height;
            lightsGrid.Height = width;
        }

        carGrid.Children.Add(aiBox);
        carGrid.Children.Add(body);
        carGrid.Children.Add(lightsGrid);

        Canvas.SetLeft(carGrid, x);
        Canvas.SetTop(carGrid, y);
        canvas.Children.Add(carGrid);

        var carObj = new SimulatedCar
        {
            Element = carGrid,
            AiBox = aiBox,
            AiText = aiText,
            X = x,
            Y = y,
            BaseY = y,
            Speed = speed,
            Direction = direction,
            TypeName = typeName,
            PlateNumber = plate,
            IsBusStopping = isBusStopping
        };
        list.Add(carObj);
    }

    private void AddPedestrianToScene(Canvas canvas, List<SimulatedPedestrian> list, double x, double y, double speed, string name)
    {
        var pedGrid = new Grid { Width = 14, Height = 18 };
        var aiBox = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromArgb(50, 16, 185, 129)),
            CornerRadius = new CornerRadius(2),
            Visibility = _isAiEnabled ? Visibility.Visible : Visibility.Collapsed
        };
        var dot = new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        pedGrid.Children.Add(aiBox);
        pedGrid.Children.Add(dot);

        Canvas.SetLeft(pedGrid, x);
        Canvas.SetTop(pedGrid, y);
        canvas.Children.Add(pedGrid);

        list.Add(new SimulatedPedestrian
        {
            Element = pedGrid,
            AiBox = aiBox,
            X = x,
            Y = y,
            Speed = speed,
            Name = name
        });
    }

    #endregion

    #region Animation & Real-time Loop

    private void RenderTimer_Tick(object? sender, EventArgs e)
    {
        // 1. Update Cam 1 Traffic Signals
        _cam1SignalTimer += 0.033;
        if (_cam1SignalTimer > 10.0)
        {
            _cam1SignalState = (_cam1SignalState + 1) % 4;
            _cam1SignalTimer = 0;
        }

        // 2. Animate Cam 1 Vehicles (Intersection)
        double w1 = CanvasCam1.ActualWidth > 0 ? CanvasCam1.ActualWidth : 500;
        double h1 = CanvasCam1.ActualHeight > 0 ? CanvasCam1.ActualHeight : 320;
        double cx1 = w1 / 2;
        double cy1 = h1 / 2;

        foreach (var car in _cam1Vehicles)
        {
            bool stopForLight = false;

            // Signal check
            if (car.Direction == 0 && (_cam1SignalState == 0 || _cam1SignalState == 1)) // EW has red when NS is green (state 0/1)
            {
                if (car.X < cx1 - 90 && car.X > cx1 - 130) stopForLight = true;
            }
            else if (car.Direction == 1 && (_cam1SignalState == 0 || _cam1SignalState == 1))
            {
                if (car.X > cx1 + 90 && car.X < cx1 + 130) stopForLight = true;
            }
            else if (car.Direction == 2 && (_cam1SignalState == 2 || _cam1SignalState == 3)) // NS has red
            {
                if (car.Y < cy1 - 90 && car.Y > cy1 - 130) stopForLight = true;
            }
            else if (car.Direction == 3 && (_cam1SignalState == 2 || _cam1SignalState == 3))
            {
                if (car.Y > cy1 + 90 && car.Y < cy1 + 130) stopForLight = true;
            }

            if (!stopForLight)
            {
                if (car.Direction == 0) car.X += car.Speed;
                else if (car.Direction == 1) car.X -= car.Speed;
                else if (car.Direction == 2) car.Y += car.Speed;
                else if (car.Direction == 3) car.Y -= car.Speed;
            }

            // Screen Loop Wrap
            if (car.Direction == 0 && car.X > w1 + 40) car.X = -50;
            if (car.Direction == 1 && car.X < -50) car.X = w1 + 40;
            if (car.Direction == 2 && car.Y > h1 + 40) car.Y = -50;
            if (car.Direction == 3 && car.Y < -50) car.Y = h1 + 40;

            Canvas.SetLeft(car.Element, car.X);
            Canvas.SetTop(car.Element, car.Y);
        }

        // Animate Cam 1 Pedestrians
        foreach (var ped in _cam1Pedestrians)
        {
            ped.X += ped.Speed;
            if (ped.X > cx1 + 50) ped.Speed = -Math.Abs(ped.Speed);
            if (ped.X < cx1 - 50) ped.Speed = Math.Abs(ped.Speed);
            Canvas.SetLeft(ped.Element, ped.X);
        }

        // 3. Animate Cam 2 Vehicles & Goldline Train
        double w2 = CanvasCam2.ActualWidth > 0 ? CanvasCam2.ActualWidth : 500;
        foreach (var car in _cam2Vehicles)
        {
            if (car.IsBusStopping)
            {
                car.StopTimer += 0.033;
                if (car.StopTimer > 5.0)
                {
                    car.IsBusStopping = false;
                    car.Speed = 2.0;
                }
            }
            else
            {
                if (car.Direction == 0) car.X += car.Speed;
                else car.X -= car.Speed;

                if (car.Direction == 0 && car.X > w2 + 60)
                {
                    car.X = -60;
                    if (car.TypeName.Contains("버스")) { car.IsBusStopping = true; car.StopTimer = 0; car.Speed = 0; }
                }
                if (car.Direction == 1 && car.X < -60) car.X = w2 + 60;
            }

            Canvas.SetLeft(car.Element, car.X);
        }

        // GoldLine train motion
        if (_goldLineTrainShape != null)
        {
            _goldLineTrainX += 1.8;
            if (_goldLineTrainX > w2 + 100) _goldLineTrainX = -180;
            Canvas.SetLeft(_goldLineTrainShape, _goldLineTrainX);
        }

        // 4. Animate Cam 3 Vehicles (IC Ramp)
        double w3 = CanvasCam3.ActualWidth > 0 ? CanvasCam3.ActualWidth : 500;
        foreach (var car in _cam3Vehicles)
        {
            if (car.PlateNumber == "RAMP-01")
            {
                // Ramp curve trajectory
                car.X += car.Speed;
                double progress = Math.Clamp(car.X / (w3 * 0.8), 0, 1);
                car.Y = (car.BaseY) * (1 - progress) + 120 * progress;
                if (car.X > w3 + 40) { car.X = -40; car.Y = car.BaseY; }
            }
            else
            {
                if (car.Direction == 0) car.X += car.Speed;
                else car.X -= car.Speed;

                if (car.Direction == 0 && car.X > w3 + 50) car.X = -50;
                if (car.Direction == 1 && car.X < -50) car.X = w3 + 50;
            }

            Canvas.SetLeft(car.Element, car.X);
            Canvas.SetTop(car.Element, car.Y);
        }

        // 5. Animate Cam 4 Vehicles (Ilsan Bridge)
        double w4 = CanvasCam4.ActualWidth > 0 ? CanvasCam4.ActualWidth : 500;
        foreach (var car in _cam4Vehicles)
        {
            if (car.Direction == 0) car.X += car.Speed;
            else car.X -= car.Speed;

            if (car.Direction == 0 && car.X > w4 + 60) car.X = -60;
            if (car.Direction == 1 && car.X < -60) car.X = w4 + 60;

            Canvas.SetLeft(car.Element, car.X);
        }
    }

    private void ClockTimer_Tick(object? sender, EventArgs e)
    {
        var now = DateTime.Now;

        // Top Clock
        ClockDateText.Text = now.ToString("yyyy-MM-dd (ddd)");
        ClockTimeText.Text = now.ToString("HH:mm:ss");

        // Camera OSD timestamps with milliseconds
        string msTime = now.ToString("yyyy-MM-dd HH:mm:ss.fff");
        OsdTime1.Text = msTime;
        OsdTime2.Text = msTime;
        OsdTime3.Text = msTime;
        OsdTime4.Text = msTime;

        // Blinking LIVE indicator pulse
        LivePulseDot.Opacity = (now.Millisecond < 500) ? 1.0 : 0.4;
    }

    private void EventTimer_Tick(object? sender, EventArgs e)
    {
        // Dynamic event generator to make dashboard feel alive
        string[] sampleEvents = new[]
        {
            "[CAM-01] 걸포사거리 횡단보도 보행 신호 작동 (정상)",
            "[CAM-02] 김포골드라인 걸포북변역 상행 열차 도착",
            "[CAM-02] 버스환승센터 G6000번 버스 정차 및 승하차",
            "[CAM-03] 김포한강로 서울방면 차량 통행량 소폭 증가",
            "[CAM-03] 걸포IC 진출입 램프 합류 지점 정상 흐름",
            "[CAM-04] 일산대교 남단 하이패스 1·2차로 원활 소통",
            "[CAM-04] 일산대교 고양방면 대형 화물차량 통과",
            "[CAM-01] 북변우회로 방향 차량 평균속도 52km/h 유지"
        };

        string ev = sampleEvents[_rand.Next(sampleEvents.Length)];
        AddEventLog(ev);

        // Fluctuate traffic stats slightly
        int count = 35 + _rand.Next(15);
        double spd = 48.0 + (_rand.NextDouble() * 6.0 - 3.0);
        int ped = 3 + _rand.Next(5);

        TxtVehicleCount.Text = $"{count} 대/분";
        TxtAvgSpeed.Text = $"{spd:F1} km/h";
        TxtPedCount.Text = $"{ped} 명";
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

    #region PTZ Remote Controls & Zoom Transforms

    private void ApplyCameraTransform(int camId, Canvas canvas)
    {
        var group = new TransformGroup();
        group.Children.Add(new ScaleTransform(_zoom[camId], _zoom[camId], canvas.ActualWidth / 2, canvas.ActualHeight / 2));
        group.Children.Add(new TranslateTransform(_panX[camId], _panY[camId]));
        canvas.RenderTransform = group;
    }

    private Canvas GetSelectedCanvas() => _selectedCameraId switch
    {
        1 => CanvasCam1,
        2 => CanvasCam2,
        3 => CanvasCam3,
        4 => CanvasCam4,
        _ => CanvasCam1
    };

    private void PtzUp_Click(object sender, RoutedEventArgs e)
    {
        _panY[_selectedCameraId] -= 25;
        ApplyCameraTransform(_selectedCameraId, GetSelectedCanvas());
        NotifyAction($"CAM-0{_selectedCameraId} TILT UP (Pan: {_panX[_selectedCameraId]}, Tilt: {_panY[_selectedCameraId]})");
    }

    private void PtzDown_Click(object sender, RoutedEventArgs e)
    {
        _panY[_selectedCameraId] += 25;
        ApplyCameraTransform(_selectedCameraId, GetSelectedCanvas());
        NotifyAction($"CAM-0{_selectedCameraId} TILT DOWN (Pan: {_panX[_selectedCameraId]}, Tilt: {_panY[_selectedCameraId]})");
    }

    private void PtzLeft_Click(object sender, RoutedEventArgs e)
    {
        _panX[_selectedCameraId] -= 25;
        ApplyCameraTransform(_selectedCameraId, GetSelectedCanvas());
        NotifyAction($"CAM-0{_selectedCameraId} PAN LEFT (Pan: {_panX[_selectedCameraId]}, Tilt: {_panY[_selectedCameraId]})");
    }

    private void PtzRight_Click(object sender, RoutedEventArgs e)
    {
        _panX[_selectedCameraId] += 25;
        ApplyCameraTransform(_selectedCameraId, GetSelectedCanvas());
        NotifyAction($"CAM-0{_selectedCameraId} PAN RIGHT (Pan: {_panX[_selectedCameraId]}, Tilt: {_panY[_selectedCameraId]})");
    }

    private void PtzCenter_Click(object sender, RoutedEventArgs e)
    {
        _panX[_selectedCameraId] = 0;
        _panY[_selectedCameraId] = 0;
        ApplyCameraTransform(_selectedCameraId, GetSelectedCanvas());
        NotifyAction($"CAM-0{_selectedCameraId} 화각 중심 복귀");
    }

    private void PtzZoomIn_Click(object sender, RoutedEventArgs e)
    {
        _zoom[_selectedCameraId] = Math.Min(3.0, _zoom[_selectedCameraId] + 0.25);
        ApplyCameraTransform(_selectedCameraId, GetSelectedCanvas());
        NotifyAction($"CAM-0{_selectedCameraId} ZOOM IN ({_zoom[_selectedCameraId]:F2}x)");
    }

    private void PtzZoomOut_Click(object sender, RoutedEventArgs e)
    {
        _zoom[_selectedCameraId] = Math.Max(1.0, _zoom[_selectedCameraId] - 0.25);
        ApplyCameraTransform(_selectedCameraId, GetSelectedCanvas());
        NotifyAction($"CAM-0{_selectedCameraId} ZOOM OUT ({_zoom[_selectedCameraId]:F2}x)");
    }

    private void PtzFocus_Click(object sender, RoutedEventArgs e)
    {
        NotifyAction($"CAM-0{_selectedCameraId} 오토포커스(Auto-Focus) 보정 완료");
    }

    private void BtnPresetReset_Click(object sender, RoutedEventArgs e)
    {
        _panX[_selectedCameraId] = 0;
        _panY[_selectedCameraId] = 0;
        _zoom[_selectedCameraId] = 1.0;
        ApplyCameraTransform(_selectedCameraId, GetSelectedCanvas());
        NotifyAction($"CAM-0{_selectedCameraId} 프리셋 및 줌/팬 초기화 완료");
    }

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

        // Hide all, expand selected to Row 0..1, Col 0..1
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

    #region AI & Night Mode Toggles

    private void BtnToggleAi_Click(object sender, RoutedEventArgs e)
    {
        _isAiEnabled = !_isAiEnabled;
        var vis = _isAiEnabled ? Visibility.Visible : Visibility.Collapsed;

        if (_isAiEnabled)
        {
            BtnToggleAi.Content = "AI 감지 [ON]";
            BtnToggleAi.Background = new SolidColorBrush(Color.FromRgb(6, 78, 59));
            BtnToggleAi.Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153));
            BtnToggleAi.BorderBrush = new SolidColorBrush(Color.FromRgb(5, 150, 105));
            NotifyAction("AI 객체 인식 바운딩 박스 표시 활성화");
        }
        else
        {
            BtnToggleAi.Content = "AI 감지 [OFF]";
            BtnToggleAi.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
            BtnToggleAi.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            BtnToggleAi.BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85));
            NotifyAction("AI 객체 인식 바운딩 박스 표시 해제");
        }

        // Toggle visibility on all vehicles
        foreach (var car in _cam1Vehicles) car.AiBox.Visibility = vis;
        foreach (var ped in _cam1Pedestrians) ped.AiBox.Visibility = vis;
        foreach (var car in _cam2Vehicles) car.AiBox.Visibility = vis;
        foreach (var car in _cam3Vehicles) car.AiBox.Visibility = vis;
        foreach (var car in _cam4Vehicles) car.AiBox.Visibility = vis;
    }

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

    #region Snapshot & Notifications

    private void BtnSnapshot_Click(object sender, RoutedEventArgs e)
    {
        // Flash animation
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
        AddEventLog($"[CAM-0{_selectedCameraId}] 영상 스냅샷 NVR 자동 저장 ({filename})");
    }

    private void NotifyAction(string message)
    {
        TxtNotification.Text = message;
    }

    #endregion
}
