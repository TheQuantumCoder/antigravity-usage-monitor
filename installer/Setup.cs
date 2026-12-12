using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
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
    public sealed class SetupWindow : Window
    {
        private static readonly string AppInstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AntigravityUsageMonitor");

        private static readonly string PluginInstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            @".gemini\config\plugins\antigravity-usage-monitor");

        private const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AntigravityUsageMonitor";
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private CheckBox _chkPlugin;
        private CheckBox _chkWidget;
        private CheckBox _chkShortcuts;
        private CheckBox _chkStartup;
        private CheckBox _chkLaunch;
        private ProgressBar _progress;
        private TextBlock _statusText;
        private Button _installBtn;
        private Button _cancelBtn;
        private bool _done;

        [STAThread]
        public static void Main()
        {
            var app = new Application();
            app.Run(new SetupWindow());
        }

        public SetupWindow()
        {
            bool isLight = IsSystemLight();
            var bg = Brush(isLight ? "#F8F9FA" : "#111318");
            var cardBg = Brush(isLight ? "#FFFFFF" : "#1D2026");
            var border = Brush(isLight ? "#D3D7DD" : "#3E4149");
            var fg = Brush(isLight ? "#1A1C1E" : "#E3E2E6");
            var fgMuted = Brush(isLight ? "#44474E" : "#C4C6D0");
            var primary = Brush(isLight ? "#0B57D0" : "#A8C7FA");
            var onPrimary = Brush(isLight ? "#FFFFFF" : "#062E6F");
            var secBg = Brush(isLight ? "#EAEFF5" : "#282A31");

            Title = "Antigravity Usage Monitor — Setup";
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
            Width = 440;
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

            // Header
            root.Children.Add(new TextBlock
            {
                Text = "Antigravity Usage Monitor",
                FontFamily = new FontFamily("Segoe UI Variable, Segoe UI"),
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg
            });
            root.Children.Add(new TextBlock
            {
                Text = "Version 2.0 • Material 3 Widget & Sidecar Installer",
                FontSize = 12,
                Foreground = fgMuted,
                Margin = new Thickness(0, 3, 0, 16)
            });

            // Options Card
            var card = new Border
            {
                Background = cardBg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 16)
            };
            var opts = new StackPanel();
            _chkPlugin = MakeCheck("Install Antigravity Sidecar Plugin", true, fg);
            _chkWidget = MakeCheck("Install Desktop Widget (AntigravityWidget.exe)", true, fg);
            _chkShortcuts = MakeCheck("Create Desktop & Start Menu shortcuts", true, fg);
            _chkStartup = MakeCheck("Launch Desktop Widget on Windows Startup", false, fg);
            _chkLaunch = MakeCheck("Launch Desktop Widget after installation", true, fg);
            _chkLaunch.Margin = new Thickness(0);

            opts.Children.Add(_chkPlugin);
            opts.Children.Add(_chkWidget);
            opts.Children.Add(_chkShortcuts);
            opts.Children.Add(_chkStartup);
            opts.Children.Add(_chkLaunch);
            card.Child = opts;
            root.Children.Add(card);

            _statusText = new TextBlock
            {
                Text = "Ready to install.",
                FontSize = 11.5,
                Foreground = fgMuted,
                Margin = new Thickness(2, 0, 2, 6)
            };
            root.Children.Add(_statusText);

            _progress = new ProgressBar
            {
                Height = 6,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Foreground = primary,
                Background = secBg,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 18)
            };
            root.Children.Add(_progress);

            // Buttons
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _cancelBtn = MakePillButton("Close", secBg, fg);
            _cancelBtn.Margin = new Thickness(0, 0, 10, 0);
            _cancelBtn.Click += (s, e) => Close();

            _installBtn = MakePillButton("Install", primary, onPrimary);
            _installBtn.Click += (s, e) =>
            {
                if (_done) { Close(); return; }
                RunInstall();
            };

            btnRow.Children.Add(_cancelBtn);
            btnRow.Children.Add(_installBtn);
            root.Children.Add(btnRow);

            Content = outer;
        }

        private void RunInstall()
        {
            _installBtn.IsEnabled = false;
            _cancelBtn.IsEnabled = false;

            try
            {
                _statusText.Text = "Stopping running widget instances...";
                _progress.Value = 15;
                KillRunningWidget();

                var asm = Assembly.GetExecutingAssembly();
                string tempZip = Path.Combine(Path.GetTempPath(), "ag_monitor_payload_" + Guid.NewGuid().ToString("N") + ".zip");
                string tempExtract = Path.Combine(Path.GetTempPath(), "ag_monitor_extract_" + Guid.NewGuid().ToString("N"));

                using (var stream = asm.GetManifestResourceStream("payload.zip"))
                {
                    if (stream == null) throw new Exception("Embedded payload.zip not found.");
                    using (var fs = File.Create(tempZip)) stream.CopyTo(fs);
                }

                _statusText.Text = "Extracting files...";
                _progress.Value = 40;
                ZipFile.ExtractToDirectory(tempZip, tempExtract);

                if (_chkPlugin.IsChecked == true)
                {
                    _statusText.Text = "Installing Antigravity sidecar plugin...";
                    _progress.Value = 60;
                    if (Directory.Exists(PluginInstallDir)) Directory.Delete(PluginInstallDir, true);
                    CopyDirectory(Path.Combine(tempExtract, "plugin"), PluginInstallDir);
                }

                string widgetExePath = Path.Combine(AppInstallDir, "AntigravityWidget.exe");
                string uninstallExePath = Path.Combine(AppInstallDir, "Uninstall.exe");

                if (_chkWidget.IsChecked == true)
                {
                    _statusText.Text = "Installing Desktop Widget & Uninstaller...";
                    _progress.Value = 75;
                    Directory.CreateDirectory(AppInstallDir);
                    File.Copy(Path.Combine(tempExtract, "widget", "AntigravityWidget.exe"), widgetExePath, true);

                    using (var uStream = asm.GetManifestResourceStream("Uninstall.exe"))
                    {
                        if (uStream != null)
                        {
                            using (var fs = File.Create(uninstallExePath)) uStream.CopyTo(fs);
                        }
                    }

                    if (_chkShortcuts.IsChecked == true)
                    {
                        string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Antigravity Usage Monitor.lnk");
                        string startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "Antigravity Usage Monitor");
                        Directory.CreateDirectory(startDir);
                        CreateShortcut(desktopLnk, widgetExePath, AppInstallDir, "Antigravity Usage & Model Monitor");
                        CreateShortcut(Path.Combine(startDir, "Antigravity Usage Monitor.lnk"), widgetExePath, AppInstallDir, "Antigravity Usage & Model Monitor");
                        CreateShortcut(Path.Combine(startDir, "Uninstall.lnk"), uninstallExePath, AppInstallDir, "Uninstall Antigravity Usage Monitor");
                    }

                    if (_chkStartup.IsChecked == true)
                    {
                        using (var key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                        {
                            if (key != null) key.SetValue("AntigravityUsageMonitor", "\"" + widgetExePath + "\"");
                        }
                    }

                    RegisterUninstaller(uninstallExePath, widgetExePath);
                }

                try { File.Delete(tempZip); Directory.Delete(tempExtract, true); } catch { }

                _progress.Value = 100;
                _statusText.Text = "Installation completed successfully!";
                _done = true;
                _installBtn.Content = "Finish";
                _installBtn.IsEnabled = true;

                if (_chkWidget.IsChecked == true && _chkLaunch.IsChecked == true && File.Exists(widgetExePath))
                {
                    Process.Start(new ProcessStartInfo(widgetExePath) { WorkingDirectory = AppInstallDir, UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                _statusText.Text = "Error: " + ex.Message;
                _installBtn.IsEnabled = true;
                _cancelBtn.IsEnabled = true;
            }
        }

        private static void RegisterUninstaller(string uninstallExe, string iconExe)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(UninstallRegKey))
            {
                key.SetValue("DisplayName", "Antigravity Usage & Model Monitor");
                key.SetValue("DisplayVersion", "2.0.0");
                key.SetValue("Publisher", "Shivam Tiwari");
                key.SetValue("InstallLocation", AppInstallDir);
                key.SetValue("UninstallString", "\"" + uninstallExe + "\"");
                key.SetValue("DisplayIcon", iconExe);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        private static void KillRunningWidget()
        {
            foreach (var p in Process.GetProcessesByName("AntigravityWidget"))
            {
                try { p.Kill(); p.WaitForExit(2000); } catch { }
            }
        }

        private static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var file in Directory.GetFiles(src))
            {
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            }
            foreach (var dir in Directory.GetDirectories(src))
            {
                CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)));
            }
        }

        private static void CreateShortcut(string lnkPath, string targetPath, string workDir, string desc)
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(shellType);
            dynamic shortcut = shell.CreateShortcut(lnkPath);
            shortcut.TargetPath = targetPath;
            shortcut.WorkingDirectory = workDir;
            shortcut.Description = desc;
            shortcut.IconLocation = targetPath + ",0";
            shortcut.Save();
        }

        private static CheckBox MakeCheck(string text, bool isChecked, Brush fg)
        {
            return new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Foreground = fg,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 9),
                Cursor = Cursors.Hand
            };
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
