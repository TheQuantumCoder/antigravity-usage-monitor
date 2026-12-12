using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaPoint = System.Windows.Point;
using MediaSize = System.Windows.Size;

namespace AntigravityUsageMonitor
{
    internal sealed class WidgetSettings
    {
        public string theme { get; set; }
        public double left { get; set; }
        public double top { get; set; }
        public bool hasPosition { get; set; }
        public bool topmost { get; set; }
        public bool compact { get; set; }
        public int groupIndex { get; set; }

        public WidgetSettings()
        {
            topmost = true;
            theme = DetectSystemLightTheme() ? "light" : "dark";
        }

        private static bool DetectSystemLightTheme()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        var val = key.GetValue("AppsUseLightTheme");
                        if (val != null) return Convert.ToInt32(val) == 1;
                    }
                }
            }
            catch { }
            return false;
        }
    }

    internal sealed class ThemePalette
    {
        public MediaBrush Surface;
        public MediaBrush SurfaceContainer;
        public MediaBrush SurfaceContainerHigh;
        public MediaBrush Primary;
        public MediaBrush OnPrimary;
        public MediaBrush SecondaryContainer;
        public MediaBrush OnSecondaryContainer;
        public MediaBrush OnSurface;
        public MediaBrush OnSurfaceVariant;
        public MediaBrush OutlineVariant;
        public MediaBrush Track;
        public MediaBrush Green;
        public MediaBrush Amber;
        public MediaBrush Red;
        public MediaBrush OfflineBg;
        public MediaBrush OfflineFg;

        private static MediaBrush B(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            return brush;
        }

        public static readonly ThemePalette Dark = new ThemePalette
        {
            Surface = B("#F2111318"),
            SurfaceContainer = B("#1D2026"),
            SurfaceContainerHigh = B("#282A31"),
            Primary = B("#A8C7FA"),
            OnPrimary = B("#062E6F"),
            SecondaryContainer = B("#33445B"),
            OnSecondaryContainer = B("#D3E3FD"),
            OnSurface = B("#E3E2E6"),
            OnSurfaceVariant = B("#C4C6D0"),
            OutlineVariant = B("#3E4149"),
            Track = B("#2D3139"),
            Green = B("#34D399"),
            Amber = B("#FBBF24"),
            Red = B("#F87171"),
            OfflineBg = B("#3B2D1F"),
            OfflineFg = B("#FBBF24")
        };

        public static readonly ThemePalette Light = new ThemePalette
        {
            Surface = B("#F7F8F9FA"),
            SurfaceContainer = B("#FFFFFF"),
            SurfaceContainerHigh = B("#EAEFF5"),
            Primary = B("#0B57D0"),
            OnPrimary = B("#FFFFFF"),
            SecondaryContainer = B("#D3E3FD"),
            OnSecondaryContainer = B("#041E49"),
            OnSurface = B("#1A1C1E"),
            OnSurfaceVariant = B("#44474E"),
            OutlineVariant = B("#D3D7DD"),
            Track = B("#E1E5EC"),
            Green = B("#0F9D58"),
            Amber = B("#E37400"),
            Red = B("#D93025"),
            OfflineBg = B("#FEF3C7"),
            OfflineFg = B("#B45309")
        };
    }

    public sealed class WidgetApp : Window
    {
        private const string MutexName = "AntigravityUsageMonitorWidget_Mutex";
        private const string ShowEventName = "AntigravityUsageMonitorWidget_ShowEvent";
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "AntigravityUsageMonitor";

        private static readonly string SettingsDir = System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AntigravityUsageMonitor");
        private static readonly string SettingsPath = System.IO.Path.Combine(SettingsDir, "settings.json");
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        private readonly string _endpoint;
        private readonly WidgetSettings _settings;
        private Dictionary<string, object> _data;
        private DateTime? _reset5hUtc;
        private DateTime? _resetWeeklyUtc;
        private bool _isFetching;
        private int _tickCount;
        private bool _isConnected;
        private bool _isExiting;

        // UI Elements
        private Border _outerBorder;
        private StackPanel _fullPanel;
        private Grid _compactPanel;
        private Ellipse _statusDot;
        private TextBlock _titleText;
        private Border _planPill;
        private TextBlock _planText;
        private Button _themeBtn;
        private Button _compactBtn;
        private Button _pinBtn;
        private Button _refreshBtn;
        private Button _closeBtn;

        private Border _offlineBanner;
        private TextBlock _offlineText;

        private Border _modelCard;
        private TextBlock _modelNameText;
        private Border _contextChip;
        private TextBlock _contextText;
        private Border _modeChip;
        private TextBlock _modeText;

        private Border _segTrack;
        private Button _tabGemini;
        private Button _tab3p;

        private Border _card5h;
        private Ellipse _track5h;
        private System.Windows.Shapes.Path _arc5h;
        private TextBlock _title5h;
        private TextBlock _pct5h;
        private TextBlock _sub5h;
        private Border _resetPill5h;
        private TextBlock _reset5hText;

        private Border _cardWk;
        private Ellipse _trackWk;
        private System.Windows.Shapes.Path _arcWk;
        private TextBlock _titleWk;
        private TextBlock _pctWk;
        private TextBlock _subWk;
        private Border _resetPillWk;
        private TextBlock _resetWkText;

        // Compact mode controls
        private Ellipse _compactDot;
        private TextBlock _compactModelText;
        private TextBlock _compact5hText;
        private TextBlock _compactWkText;
        private Button _compactExpandBtn;
        private Button _compactCloseBtn;

        // Tray & timers
        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _trayStartupItem;
        private Forms.ToolStripMenuItem _trayCompactItem;
        private Forms.ToolStripMenuItem _trayThemeItem;
        private DispatcherTimer _timer;

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (var ev = EventWaitHandle.OpenExisting(ShowEventName))
                        {
                            ev.Set();
                        }
                    }
                    catch { }
                    return;
                }

                var app = new Application();
                var win = new WidgetApp();
                app.Run(win);
            }
        }

        public WidgetApp()
        {
            _endpoint = Environment.GetEnvironmentVariable("USAGE_WIDGET_URL");
            if (string.IsNullOrWhiteSpace(_endpoint)) _endpoint = "http://127.0.0.1:47821";

            _settings = LoadSettings();

            Title = "Antigravity Usage Monitor";
            Icon = LoadAppIconBitmapSource();
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = MediaBrushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            Topmost = _settings.topmost;

            BuildUI();
            BuildTrayIcon();
            ApplyTheme();
            ApplyMode();
            RestorePosition();

            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); SaveSettings(); } catch { }
                }
            };

            LocationChanged += (s, e) =>
            {
                if (IsLoaded)
                {
                    _settings.left = Left;
                    _settings.top = Top;
                    _settings.hasPosition = true;
                }
            };

            Closing += (s, e) =>
            {
                if (!_isExiting)
                {
                    e.Cancel = true;
                    Hide();
                }
            };

            Loaded += (s, e) =>
            {
                SyncDashboard(false);
                _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _timer.Tick += OnTimerTick;
                _timer.Start();
                StartShowListener();
            };
        }

        private void StartShowListener()
        {
            var thread = new Thread(() =>
            {
                try
                {
                    using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                    {
                        while (!_isExiting)
                        {
                            if (ev.WaitOne(1000))
                            {
                                Dispatcher.BeginInvoke(new Action(() =>
                                {
                                    Show();
                                    WindowState = WindowState.Normal;
                                    Activate();
                                }));
                            }
                        }
                    }
                }
                catch { }
            }) { IsBackground = true };
            thread.Start();
        }

        private void BuildUI()
        {
            _outerBorder = new Border
            {
                CornerRadius = new CornerRadius(20),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14),
                Margin = new Thickness(10),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 18,
                    ShadowDepth = 4,
                    Opacity = 0.35
                }
            };

            var rootStack = new StackPanel();
            _outerBorder.Child = rootStack;

            // === FULL PANEL ===
            _fullPanel = new StackPanel { Width = 280 };
            rootStack.Children.Add(_fullPanel);

            // Header
            var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var brandStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (Icon != null)
            {
                var appIcon = new System.Windows.Controls.Image
                {
                    Source = Icon,
                    Width = 16,
                    Height = 16,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(appIcon, BitmapScalingMode.HighQuality);
                brandStack.Children.Add(appIcon);
            }
            _statusDot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 7, 0) };
            _titleText = new TextBlock
            {
                Text = "Antigravity",
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable, Segoe UI"),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _planPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _planText = new TextBlock
            {
                Text = "Pro",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            };
            _planPill.Child = _planText;

            brandStack.Children.Add(_statusDot);
            brandStack.Children.Add(_titleText);
            brandStack.Children.Add(_planPill);
            header.Children.Add(brandStack);

            var btnStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(btnStack, 1);

            _themeBtn = MakeIconButton("◐", "Toggle Dark / Light Theme");
            _themeBtn.Click += (s, e) => ToggleTheme();

            _compactBtn = MakeIconButton("⤡", "Compact Pill Mode");
            _compactBtn.Click += (s, e) => ToggleCompact();

            _pinBtn = MakeIconButton("📌", "Toggle Always on Top");
            _pinBtn.Click += (s, e) =>
            {
                _settings.topmost = !_settings.topmost;
                Topmost = _settings.topmost;
                SaveSettings();
                ApplyTheme();
            };

            _refreshBtn = MakeIconButton("↻", "Refresh Now");
            _refreshBtn.Click += (s, e) => SyncDashboard(true);

            _closeBtn = MakeIconButton("—", "Minimize to Tray");
            _closeBtn.Margin = new Thickness(0);
            _closeBtn.Click += (s, e) => Hide();

            btnStack.Children.Add(_themeBtn);
            btnStack.Children.Add(_compactBtn);
            btnStack.Children.Add(_pinBtn);
            btnStack.Children.Add(_refreshBtn);
            btnStack.Children.Add(_closeBtn);
            header.Children.Add(btnStack);
            _fullPanel.Children.Add(header);

            // Offline Banner
            _offlineBanner = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 8),
                Visibility = Visibility.Collapsed
            };
            _offlineText = new TextBlock
            {
                Text = "Waiting for Antigravity to connect...",
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                TextAlignment = TextAlignment.Center
            };
            _offlineBanner.Child = _offlineText;
            _fullPanel.Children.Add(_offlineBanner);

            // Active Model Card
            _modelCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var modelStack = new StackPanel();
            _modelNameText = new TextBlock
            {
                Text = "Connecting...",
                FontFamily = new System.Windows.Media.FontFamily("Segoe UI Variable, Segoe UI"),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 5)
            };
            var chipStack = new StackPanel { Orientation = Orientation.Horizontal };
            _contextChip = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 6, 0) };
            _contextText = new TextBlock { Text = "--K", FontSize = 10, FontWeight = FontWeights.SemiBold };
            _contextChip.Child = _contextText;

            _modeChip = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 2, 7, 2) };
            _modeText = new TextBlock { Text = "Standard", FontSize = 10, FontWeight = FontWeights.SemiBold };
            _modeChip.Child = _modeText;

            chipStack.Children.Add(_contextChip);
            chipStack.Children.Add(_modeChip);
            modelStack.Children.Add(_modelNameText);
            modelStack.Children.Add(chipStack);
            _modelCard.Child = modelStack;
            _fullPanel.Children.Add(_modelCard);

            // Segmented Group Switcher
            _segTrack = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 0, 10)
            };
            var segGrid = new Grid();
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _tabGemini = MakeSegmentButton("Gemini");
            _tabGemini.Click += (s, e) => { _settings.groupIndex = 0; SaveSettings(); UpdateUI(); };
            _tab3p = MakeSegmentButton("Claude & GPT");
            _tab3p.Click += (s, e) => { _settings.groupIndex = 1; SaveSettings(); UpdateUI(); };
            Grid.SetColumn(_tab3p, 1);

            segGrid.Children.Add(_tabGemini);
            segGrid.Children.Add(_tab3p);
            _segTrack.Child = segGrid;
            _fullPanel.Children.Add(_segTrack);

            // Circular Gauges Grid
            var gaugesGrid = new Grid();
            gaugesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gaugesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            gaugesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _card5h = BuildGaugeCard("5-Hour", out _title5h, out _track5h, out _arc5h, out _pct5h, out _sub5h, out _resetPill5h, out _reset5hText);
            _cardWk = BuildGaugeCard("Weekly", out _titleWk, out _trackWk, out _arcWk, out _pctWk, out _subWk, out _resetPillWk, out _resetWkText);
            Grid.SetColumn(_cardWk, 2);

            gaugesGrid.Children.Add(_card5h);
            gaugesGrid.Children.Add(_cardWk);
            _fullPanel.Children.Add(gaugesGrid);

            // === COMPACT PILL PANEL ===
            _compactPanel = new Grid { Visibility = Visibility.Collapsed };
            _compactPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _compactPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _compactPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _compactPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _compactPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _compactDot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _compactModelText = new TextBlock { Text = "Antigravity", FontSize = 11.5, FontWeight = FontWeights.SemiBold, MaxWidth = 115, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            _compact5hText = new TextBlock { Text = "5h --%", FontSize = 11.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            _compactWkText = new TextBlock { Text = "Wk --%", FontSize = 11.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };

            var compactBtns = new StackPanel { Orientation = Orientation.Horizontal };
            _compactExpandBtn = MakeIconButton("⤢", "Expand Full Widget");
            _compactExpandBtn.Click += (s, e) => ToggleCompact();
            _compactCloseBtn = MakeIconButton("—", "Minimize to Tray");
            _compactCloseBtn.Margin = new Thickness(0);
            _compactCloseBtn.Click += (s, e) => Hide();
            compactBtns.Children.Add(_compactExpandBtn);
            compactBtns.Children.Add(_compactCloseBtn);

            Grid.SetColumn(_compactDot, 0);
            Grid.SetColumn(_compactModelText, 1);
            Grid.SetColumn(_compact5hText, 2);
            Grid.SetColumn(_compactWkText, 3);
            Grid.SetColumn(compactBtns, 4);

            _compactPanel.Children.Add(_compactDot);
            _compactPanel.Children.Add(_compactModelText);
            _compactPanel.Children.Add(_compact5hText);
            _compactPanel.Children.Add(_compactWkText);
            _compactPanel.Children.Add(compactBtns);
            rootStack.Children.Add(_compactPanel);

            Content = _outerBorder;
        }

        private Button MakeIconButton(string text, string tooltip)
        {
            return new Button
            {
                Content = text,
                ToolTip = tooltip,
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 4, 0),
                BorderThickness = new Thickness(0),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                Template = CreateRoundButtonTemplate(8)
            };
        }

        private Button MakeSegmentButton(string text)
        {
            return new Button
            {
                Content = text,
                Height = 26,
                BorderThickness = new Thickness(0),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                Template = CreateRoundButtonTemplate(9)
            };
        }

        private static ControlTemplate CreateRoundButtonTemplate(double radius)
        {
            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);
            template.VisualTree = borderFactory;
            return template;
        }

        private Border BuildGaugeCard(
            string title,
            out TextBlock titleText,
            out Ellipse trackRing,
            out System.Windows.Shapes.Path arcPath,
            out TextBlock pctText,
            out TextBlock subText,
            out Border resetPill,
            out TextBlock resetText)
        {
            var card = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 10, 10, 10)
            };
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            titleText = new TextBlock
            {
                Text = title,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 6)
            };
            stack.Children.Add(titleText);

            // 88x88 circular gauge
            var gaugeGrid = new Grid { Width = 88, Height = 88, HorizontalAlignment = HorizontalAlignment.Center };
            trackRing = new Ellipse
            {
                Width = 80,
                Height = 80,
                StrokeThickness = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            arcPath = new System.Windows.Shapes.Path
            {
                Width = 88,
                Height = 88,
                StrokeThickness = 8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            var centerStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            pctText = new TextBlock
            {
                Text = "--%",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            subText = new TextBlock
            {
                Text = "left",
                FontSize = 9.5,
                FontWeight = FontWeights.Medium,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            centerStack.Children.Add(pctText);
            centerStack.Children.Add(subText);

            gaugeGrid.Children.Add(trackRing);
            gaugeGrid.Children.Add(arcPath);
            gaugeGrid.Children.Add(centerStack);
            stack.Children.Add(gaugeGrid);

            resetPill = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 8, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            resetText = new TextBlock
            {
                Text = "--",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            resetPill.Child = resetText;
            stack.Children.Add(resetPill);

            card.Child = stack;
            return card;
        }

        private void BuildTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon
            {
                Icon = CreateTrayIcon(),
                Text = "Antigravity Usage Monitor",
                Visible = true
            };
            _trayIcon.DoubleClick += (s, e) => ToggleVisibility();

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Show / Hide Widget", null, (s, e) => ToggleVisibility());

            _trayCompactItem = new Forms.ToolStripMenuItem("Compact Pill Mode") { Checked = _settings.compact };
            _trayCompactItem.Click += (s, e) => ToggleCompact();
            menu.Items.Add(_trayCompactItem);

            _trayThemeItem = new Forms.ToolStripMenuItem("Switch Theme");
            _trayThemeItem.Click += (s, e) => ToggleTheme();
            menu.Items.Add(_trayThemeItem);

            menu.Items.Add("Refresh Now", null, (s, e) => SyncDashboard(true));
            menu.Items.Add(new Forms.ToolStripSeparator());

            _trayStartupItem = new Forms.ToolStripMenuItem("Launch at Windows Startup") { Checked = IsStartupEnabled() };
            _trayStartupItem.Click += (s, e) => ToggleStartup();
            menu.Items.Add(_trayStartupItem);

            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) =>
            {
                _isExiting = true;
                if (_timer != null) _timer.Stop();
                if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); }
                SaveSettings();
                Application.Current.Shutdown();
            });

            _trayIcon.ContextMenuStrip = menu;
        }

        private static ImageSource LoadAppIconBitmapSource()
        {
            try
            {
                using (var ico = CreateTrayIcon())
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
            }
            catch { return null; }
        }

        private static System.Drawing.Icon CreateTrayIcon()
        {
            try
            {
                var exePath = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    var extracted = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                    if (extracted != null) return extracted;
                }
            }
            catch { }

            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.Point(0, 0), new System.Drawing.Point(32, 32),
                    System.Drawing.Color.FromArgb(11, 87, 208), System.Drawing.Color.FromArgb(6, 182, 212)))
                {
                    g.FillEllipse(bg, 2, 2, 28, 28);
                }
                using (var pen = new System.Drawing.Pen(System.Drawing.Color.White, 2.6f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, 7, 7, 18, 18, -90, 270);
                }
                return System.Drawing.Icon.FromHandle(bmp.GetHicon());
            }
        }

        private void ToggleVisibility()
        {
            if (IsVisible) Hide();
            else { Show(); Activate(); }
        }

        private void ToggleTheme()
        {
            _settings.theme = _settings.theme == "light" ? "dark" : "light";
            SaveSettings();
            ApplyTheme();
            UpdateUI();
        }

        private void ToggleCompact()
        {
            _settings.compact = !_settings.compact;
            if (_trayCompactItem != null) _trayCompactItem.Checked = _settings.compact;
            SaveSettings();
            ApplyMode();
        }

        private void ApplyMode()
        {
            if (_settings.compact)
            {
                _fullPanel.Visibility = Visibility.Collapsed;
                _compactPanel.Visibility = Visibility.Visible;
                _outerBorder.CornerRadius = new CornerRadius(18);
                _outerBorder.Padding = new Thickness(12, 7, 10, 7);
            }
            else
            {
                _compactPanel.Visibility = Visibility.Collapsed;
                _fullPanel.Visibility = Visibility.Visible;
                _outerBorder.CornerRadius = new CornerRadius(20);
                _outerBorder.Padding = new Thickness(14);
            }
        }

        private ThemePalette Palette { get { return _settings.theme == "light" ? ThemePalette.Light : ThemePalette.Dark; } }

        private void ApplyTheme()
        {
            var p = Palette;
            bool isLight = _settings.theme == "light";

            _outerBorder.Background = p.Surface;
            _outerBorder.BorderBrush = p.OutlineVariant;

            _titleText.Foreground = p.OnSurface;
            _planPill.Background = p.SecondaryContainer;
            _planText.Foreground = p.OnSecondaryContainer;

            _themeBtn.Content = isLight ? "🌙" : "☀";
            _themeBtn.Background = p.SurfaceContainerHigh;
            _themeBtn.Foreground = p.OnSurfaceVariant;
            if (_trayThemeItem != null) _trayThemeItem.Text = isLight ? "Switch to Dark Theme" : "Switch to Light Theme";

            _compactBtn.Background = p.SurfaceContainerHigh;
            _compactBtn.Foreground = p.OnSurfaceVariant;

            _pinBtn.Background = _settings.topmost ? p.Primary : p.SurfaceContainerHigh;
            _pinBtn.Foreground = _settings.topmost ? p.OnPrimary : p.OnSurfaceVariant;

            _refreshBtn.Background = p.SurfaceContainerHigh;
            _refreshBtn.Foreground = p.OnSurfaceVariant;
            _closeBtn.Background = p.SurfaceContainerHigh;
            _closeBtn.Foreground = p.OnSurfaceVariant;

            _offlineBanner.Background = p.OfflineBg;
            _offlineText.Foreground = p.OfflineFg;

            _modelCard.Background = p.SurfaceContainer;
            _modelCard.BorderBrush = p.OutlineVariant;
            _modelNameText.Foreground = p.OnSurface;
            _contextChip.Background = p.SurfaceContainerHigh;
            _contextText.Foreground = p.OnSurfaceVariant;
            _modeChip.Background = p.SecondaryContainer;
            _modeText.Foreground = p.OnSecondaryContainer;

            _segTrack.Background = p.SurfaceContainerHigh;

            foreach (var card in new[] { _card5h, _cardWk })
            {
                card.Background = p.SurfaceContainer;
                card.BorderBrush = p.OutlineVariant;
            }
            _title5h.Foreground = p.OnSurfaceVariant;
            _titleWk.Foreground = p.OnSurfaceVariant;
            _track5h.Stroke = p.Track;
            _trackWk.Stroke = p.Track;
            _pct5h.Foreground = p.OnSurface;
            _pctWk.Foreground = p.OnSurface;
            _sub5h.Foreground = p.OnSurfaceVariant;
            _subWk.Foreground = p.OnSurfaceVariant;
            _resetPill5h.Background = p.SurfaceContainerHigh;
            _resetPillWk.Background = p.SurfaceContainerHigh;
            _reset5hText.Foreground = p.OnSurfaceVariant;
            _resetWkText.Foreground = p.OnSurfaceVariant;

            _compactModelText.Foreground = p.OnSurface;
            _compactExpandBtn.Background = p.SurfaceContainerHigh;
            _compactExpandBtn.Foreground = p.OnSurfaceVariant;
            _compactCloseBtn.Background = p.SurfaceContainerHigh;
            _compactCloseBtn.Foreground = p.OnSurfaceVariant;

            UpdateSegmentColors();
        }

        private void UpdateSegmentColors()
        {
            var p = Palette;
            bool isGem = _settings.groupIndex == 0;
            _tabGemini.Background = isGem ? p.SecondaryContainer : MediaBrushes.Transparent;
            _tabGemini.Foreground = isGem ? p.OnSecondaryContainer : p.OnSurfaceVariant;
            _tab3p.Background = !isGem ? p.SecondaryContainer : MediaBrushes.Transparent;
            _tab3p.Foreground = !isGem ? p.OnSecondaryContainer : p.OnSurfaceVariant;
        }

        private MediaBrush GetQuotaBrush(double fraction)
        {
            var p = Palette;
            if (fraction > 0.5) return p.Green;
            if (fraction > 0.2) return p.Amber;
            return p.Red;
        }

        private void UpdateRing(System.Windows.Shapes.Path arc, TextBlock pctText, double fraction)
        {
            double f = Math.Max(0.0, Math.Min(1.0, fraction));
            var brush = GetQuotaBrush(f);
            arc.Stroke = brush;
            pctText.Text = string.Format("{0:0.#}%", f * 100.0);

            if (f <= 0.001)
            {
                arc.Data = Geometry.Empty;
                return;
            }

            double sweepDeg = f >= 0.999 ? 359.99 : f * 360.0;
            double cx = 44.0, cy = 44.0, r = 40.0;
            double startRad = -Math.PI / 2.0;
            double endRad = (sweepDeg - 90.0) * Math.PI / 180.0;

            var start = new MediaPoint(cx + r * Math.Cos(startRad), cy + r * Math.Sin(startRad));
            var end = new MediaPoint(cx + r * Math.Cos(endRad), cy + r * Math.Sin(endRad));

            var fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(new ArcSegment(end, new MediaSize(r, r), 0, sweepDeg > 180.0, SweepDirection.Clockwise, true));
            var geom = new PathGeometry();
            geom.Figures.Add(fig);
            arc.Data = geom;

            // Low-quota subtle pulse
            if (f <= 0.2)
            {
                var anim = new DoubleAnimation(1.0, 0.45, TimeSpan.FromSeconds(0.9))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                arc.BeginAnimation(OpacityProperty, anim);
            }
            else
            {
                arc.BeginAnimation(OpacityProperty, null);
                arc.Opacity = 1.0;
            }
        }

        private void UpdateUI()
        {
            UpdateSegmentColors();
            if (_data == null) return;

            var p = Palette;
            var server = Dict(_data, "server");
            _isConnected = server != null && Bool(server, "connected");
            var dotBrush = _isConnected ? p.Green : p.Amber;
            _statusDot.Fill = dotBrush;
            _compactDot.Fill = dotBrush;
            _offlineBanner.Visibility = _isConnected ? Visibility.Collapsed : Visibility.Visible;

            var user = Dict(_data, "user");
            if (user != null)
            {
                var plan = Str(user, "planName");
                if (!string.IsNullOrEmpty(plan)) _planText.Text = plan;
            }

            var model = Dict(_data, "activeModel");
            if (model != null)
            {
                var name = Str(model, "displayName");
                if (string.IsNullOrEmpty(name)) name = Str(model, "id");
                _modelNameText.Text = name;
                _compactModelText.Text = name;

                long maxTokens = Long(model, "maxTokens");
                long k = (long)Math.Round(maxTokens / 1024.0);
                _contextText.Text = k > 0 ? string.Format("{0}K", k) : "32K";
                _modeText.Text = Bool(model, "supportsThinking") ? "Thinking" : "Standard";
            }

            var groupsObj = _data.ContainsKey("groups") ? _data["groups"] as object[] : null;
            if (groupsObj != null && groupsObj.Length > 0)
            {
                if (_settings.groupIndex >= groupsObj.Length) _settings.groupIndex = 0;
                var g = groupsObj[_settings.groupIndex] as Dictionary<string, object>;
                var buckets = g != null && g.ContainsKey("buckets") ? g["buckets"] as object[] : null;

                Dictionary<string, object> b5h = null, bWk = null;
                if (buckets != null)
                {
                    foreach (var item in buckets)
                    {
                        var b = item as Dictionary<string, object>;
                        if (b == null) continue;
                        var w = Str(b, "window");
                        var id = Str(b, "bucketId");
                        if (b5h == null && (w == "5h" || id.Contains("5h"))) b5h = b;
                        if (bWk == null && (w == "weekly" || id.Contains("weekly"))) bWk = b;
                    }
                }

                double f5h = b5h != null ? Double(b5h, "remainingFraction", 1.0) : 1.0;
                double fWk = bWk != null ? Double(bWk, "remainingFraction", 1.0) : 1.0;

                UpdateRing(_arc5h, _pct5h, f5h);
                UpdateRing(_arcWk, _pctWk, fWk);

                _compact5hText.Text = string.Format("5h {0:0.#}%", f5h * 100.0);
                _compact5hText.Foreground = GetQuotaBrush(f5h);
                _compactWkText.Text = string.Format("Wk {0:0.#}%", fWk * 100.0);
                _compactWkText.Foreground = GetQuotaBrush(fWk);

                _reset5hUtc = ParseUtc(b5h, "resetTime");
                _resetWeeklyUtc = ParseUtc(bWk, "resetTime");

                if (_trayIcon != null)
                {
                    var tip = string.Format("Antigravity • 5h: {0:0.#}% | Wk: {1:0.#}%", f5h * 100.0, fWk * 100.0);
                    _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
                }
            }

            UpdateCountdowns();
        }

        private void UpdateCountdowns()
        {
            _reset5hText.Text = FormatCountdown(_reset5hUtc);
            _resetWkText.Text = FormatCountdown(_resetWeeklyUtc);
        }

        private static string FormatCountdown(DateTime? utcTarget)
        {
            if (!utcTarget.HasValue) return "Full";
            var span = utcTarget.Value - DateTime.UtcNow;
            if (span.TotalSeconds <= 0) return "Refreshed";
            if (span.Days > 0) return string.Format("{0}d {1}h {2}m", span.Days, span.Hours, span.Minutes);
            if (span.Hours > 0) return string.Format("{0}h {1}m {2}s", span.Hours, span.Minutes, span.Seconds);
            if (span.Minutes > 0) return string.Format("{0}m {1}s", span.Minutes, span.Seconds);
            return string.Format("{0}s", span.Seconds);
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            UpdateCountdowns();
            _tickCount++;
            int interval = _isConnected ? 30 : 15;
            if (_tickCount >= interval)
            {
                _tickCount = 0;
                SyncDashboard(false);
            }
        }

        private void SyncDashboard(bool force)
        {
            if (_isFetching) return;
            _isFetching = true;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    using (var wc = new WebClient { Encoding = Encoding.UTF8 })
                    {
                        string raw = force
                            ? wc.UploadString(_endpoint + "/api/refresh", "POST", "")
                            : wc.DownloadString(_endpoint + "/api/dashboard");
                        var parsed = Json.DeserializeObject(raw) as Dictionary<string, object>;
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            _isFetching = false;
                            _data = parsed;
                            UpdateUI();
                        }));
                    }
                }
                catch
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        _isFetching = false;
                        _isConnected = false;
                        var p = Palette;
                        _statusDot.Fill = p.Red;
                        _compactDot.Fill = p.Red;
                        _offlineBanner.Visibility = Visibility.Visible;
                        if (_data == null)
                        {
                            _modelNameText.Text = "Antigravity offline";
                            _compactModelText.Text = "Offline";
                        }
                    }));
                }
            });
        }

        private void RestorePosition()
        {
            var wa = SystemParameters.WorkArea;
            if (_settings.hasPosition &&
                _settings.left >= SystemParameters.VirtualScreenLeft - 40 &&
                _settings.left <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 60 &&
                _settings.top >= SystemParameters.VirtualScreenTop - 20 &&
                _settings.top <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40)
            {
                Left = _settings.left;
                Top = _settings.top;
            }
            else
            {
                Left = wa.Right - 332;
                Top = wa.Bottom - 360;
            }
        }

        private static WidgetSettings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var s = Json.Deserialize<WidgetSettings>(File.ReadAllText(SettingsPath, Encoding.UTF8));
                    if (s != null) return s;
                }
            }
            catch { }
            return new WidgetSettings();
        }

        private void SaveSettings()
        {
            try
            {
                if (!Directory.Exists(SettingsDir)) Directory.CreateDirectory(SettingsDir);
                File.WriteAllText(SettingsPath, Json.Serialize(_settings), Encoding.UTF8);
            }
            catch { }
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                {
                    return key != null && key.GetValue(StartupValueName) != null;
                }
            }
            catch { return false; }
        }

        private void ToggleStartup()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                {
                    if (key == null) return;
                    if (IsStartupEnabled())
                    {
                        key.DeleteValue(StartupValueName, false);
                        _trayStartupItem.Checked = false;
                    }
                    else
                    {
                        string exe = Process.GetCurrentProcess().MainModule.FileName;
                        key.SetValue(StartupValueName, "\"" + exe + "\"");
                        _trayStartupItem.Checked = true;
                    }
                }
            }
            catch { }
        }

        private static Dictionary<string, object> Dict(Dictionary<string, object> d, string k)
        {
            return d != null && d.ContainsKey(k) ? d[k] as Dictionary<string, object> : null;
        }
        private static string Str(Dictionary<string, object> d, string k)
        {
            return d != null && d.ContainsKey(k) && d[k] != null ? Convert.ToString(d[k]) : "";
        }
        private static bool Bool(Dictionary<string, object> d, string k)
        {
            return d != null && d.ContainsKey(k) && d[k] != null && Convert.ToBoolean(d[k]);
        }
        private static long Long(Dictionary<string, object> d, string k)
        {
            return d != null && d.ContainsKey(k) && d[k] != null ? Convert.ToInt64(d[k]) : 0;
        }
        private static double Double(Dictionary<string, object> d, string k, double def)
        {
            return d != null && d.ContainsKey(k) && d[k] != null ? Convert.ToDouble(d[k]) : def;
        }
        private static DateTime? ParseUtc(Dictionary<string, object> d, string k)
        {
            var s = Str(d, k);
            DateTimeOffset dto;
            if (!string.IsNullOrEmpty(s) && DateTimeOffset.TryParse(s, out dto)) return dto.UtcDateTime;
            return null;
        }
    }
}
