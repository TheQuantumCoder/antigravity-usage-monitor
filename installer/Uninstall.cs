using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace AntigravitySetup
{
    public sealed class UninstallWindow : Window
    {
        private static readonly string AppInstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AntigravityUsageMonitor");

        private static readonly string PluginInstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            @".gemini\config\plugins\antigravity-usage-monitor");

        private const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AntigravityUsageMonitor";
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private TextBlock _statusText;
        private Button _uninstallBtn;
        private Button _cancelBtn;

        [STAThread]
        public static void Main()
        {
            var app = new Application();
            app.Run(new UninstallWindow());
        }

        public UninstallWindow()
        {
            bool isLight = IsSystemLight();
            var bg = Brush(isLight ? "#F8F9FA" : "#111318");
            var border = Brush(isLight ? "#D3D7DD" : "#3E4149");
            var fg = Brush(isLight ? "#1A1C1E" : "#E3E2E6");
            var fgMuted = Brush(isLight ? "#44474E" : "#C4C6D0");
            var danger = Brush(isLight ? "#D93025" : "#F87171");
            var onDanger = Brush(isLight ? "#FFFFFF" : "#690005");
            var secBg = Brush(isLight ? "#EAEFF5" : "#282A31");

            Title = "Uninstall Antigravity Usage Monitor";
            try
            {
                var exePath = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    using (var ico = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ico != null)
                        {
                            var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            src.Freeze();
                            Icon = src;
                        }
                    }
                }
            }
            catch { }
            Width = 400;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;

            var outer = new Border
            {
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(22),
                Padding = new Thickness(24),
                Margin = new Thickness(12),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 4, Opacity = 0.3 }
            };
            outer.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };

            var root = new StackPanel();
            outer.Child = root;

            root.Children.Add(new TextBlock
            {
                Text = "Uninstall Usage Monitor?",
                FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"),
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg,
                Margin = new Thickness(0, 0, 0, 8)
            });

            _statusText = new TextBlock
            {
                Text = "This will remove the Desktop Widget, Antigravity Sidecar Plugin, shortcuts, and Windows startup entry.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = fgMuted,
                Margin = new Thickness(0, 0, 0, 18)
            };
            root.Children.Add(_statusText);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _cancelBtn = MakePillButton("Cancel", secBg, fg);
            _cancelBtn.Margin = new Thickness(0, 0, 10, 0);
            _cancelBtn.Click += (s, e) => Close();

            _uninstallBtn = MakePillButton("Uninstall", danger, onDanger);
            _uninstallBtn.Click += (s, e) => RunUninstall();

            btnRow.Children.Add(_cancelBtn);
            btnRow.Children.Add(_uninstallBtn);
            root.Children.Add(btnRow);

            Content = outer;
        }

        private void RunUninstall()
        {
            _uninstallBtn.IsEnabled = false;
            _cancelBtn.IsEnabled = false;

            try
            {
                foreach (var p in Process.GetProcessesByName("AntigravityWidget"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }

                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                    {
                        if (key != null) key.DeleteValue("AntigravityUsageMonitor", false);
                    }
                }
                catch { }

                try { Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, false); } catch { }

                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Antigravity Usage Monitor.lnk");
                if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

                string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "Antigravity Usage Monitor");
                if (Directory.Exists(startDir)) Directory.Delete(startDir, true);

                if (Directory.Exists(PluginInstallDir)) Directory.Delete(PluginInstallDir, true);

                // Schedule delayed self-delete of AppInstallDir after Uninstall.exe exits
                if (Directory.Exists(AppInstallDir))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = string.Format("/c ping 127.0.0.1 -n 3 > nul & rd /s /q \"{0}\"", AppInstallDir),
                        WindowStyle = ProcessWindowStyle.Hidden,
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }

                MessageBox.Show("Antigravity Usage & Model Monitor has been uninstalled.", "Uninstall Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                Close();
            }
            catch (Exception ex)
            {
                _statusText.Text = "Uninstall error: " + ex.Message;
                _uninstallBtn.IsEnabled = true;
                _cancelBtn.IsEnabled = true;
            }
        }

        private static Button MakePillButton(string text, Brush bg, Brush fg)
        {
            var tpl = new ControlTemplate(typeof(Button));
            var b = new FrameworkElementFactory(typeof(Border));
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(18));
            b.SetValue(Border.PaddingProperty, new Thickness(20, 8, 20, 8));
            b.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            b.AppendChild(cp);
            tpl.VisualTree = b;

            return new Button
            {
                Content = text,
                Background = bg,
                Foreground = fg,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Template = tpl
            };
        }

        private static Brush Brush(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        private static bool IsSystemLight()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null && key.GetValue("AppsUseLightTheme") != null)
                        return Convert.ToInt32(key.GetValue("AppsUseLightTheme")) == 1;
                }
            }
            catch { }
            return false;
        }
    }
}
