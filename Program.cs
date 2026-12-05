// <copyright file="Program.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace CampaignHelperOverlay
{
    using System;
    using System.Drawing;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Windows.Forms;

    /// <summary>Entry point: starts the overlay, the tray icon and the global hotkeys.</summary>
    internal static class Program
    {
        private const int HotkeyToggle = 0xC0DE;
        private const int HotkeyQuit = 0xC0DF;
        private const int HotkeySettings = 0xC0E0;
        private const uint ModControl = 0x0002;
        private const uint ModAlt = 0x0001;
        private const uint VkH = 0x48;
        private const uint VkQ = 0x51;
        private const uint VkS = 0x53;

        /// <summary>Closes the application from any thread.</summary>
        public static void ExitApp()
        {
            try
            {
                Lifecycle.ExitRequested?.Invoke();
            }
            catch
            {
                // shutting down anyway
            }

            try
            {
                Lifecycle.BeforeExit?.Invoke();
            }
            catch
            {
            }

            // The render loop runs on its own thread, so end the process explicitly.
            Environment.Exit(0);
        }

        [STAThread]
        private static void Main(string[] args)
        {
            using var mutex = new Mutex(true, "CampaignHelperOverlay_SingleInstance", out var created);
            if (!created)
            {
                MessageBox.Show("CampaignHelperOverlay уже запущен.", "CampaignHelperOverlay");
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var configDir = Path.Join(AppContext.BaseDirectory, "config");
            Directory.CreateDirectory(configDir);
            var settingsPath = Path.Join(configDir, "settings.json");

            Directory.CreateDirectory(Path.Join(configDir, "logs"));
            File.AppendAllText(
                Path.Join(configDir, "logs", "campaignhelperoverlay.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [INFO] process start pid={Environment.ProcessId}{Environment.NewLine}");

            var selftestAt = -1;
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--selftest-exit" && int.TryParse(args[i + 1], out var seconds))
                {
                    selftestAt = seconds;
                }
            }

            if (selftestAt >= 0)
            {
                new Thread(() =>
                {
                    Thread.Sleep(TimeSpan.FromSeconds(selftestAt));
                    ExitApp();
                })
                {
                    IsBackground = true,
                }.Start();
            }
            var app = new OverlayApp(settingsPath);

            var renderThread = new Thread(() =>
            {
                try
                {
                    app.Start();
                }
                catch (Exception ex)
                {
                    File.AppendAllText(Path.Join(configDir, "crash.log"), $"{DateTime.Now:O} {ex}\n");
                }
            })
            {
                IsBackground = true,
                Name = "overlay-render",
            };

            renderThread.Start();

            using var tray = new TrayContext(app);
            Lifecycle.ExitRequested = tray.Close;
            Lifecycle.BeforeExit = app.Shutdown;

            try
            {
                Application.Run(tray);
            }
            finally
            {
                app.Shutdown();
            }
        }

        /// <summary>
        ///     Tray icon plus a message-only window that owns the global hotkeys.
        ///     No visible form is involved, so nothing can close the message loop by accident.
        /// </summary>
        private sealed class TrayContext : ApplicationContext
        {
            private readonly OverlayApp app;
            private readonly NotifyIcon tray;
            private readonly HotkeyWindow hotkeys;

            public TrayContext(OverlayApp app)
            {
                this.app = app;

                var menu = new ContextMenuStrip();
                menu.Items.Add("Показать / скрыть  (Ctrl+Alt+H)", null, (_, _) => this.Toggle());
                menu.Items.Add("Настройки  (Ctrl+Alt+S)", null, (_, _) => this.app.ToggleSettings());
                menu.Items.Add("Скопировать regex", null, (_, _) => this.app.RequestRegex());
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Выход  (Ctrl+Alt+Q)", null, (_, _) => Close());

                this.tray = new NotifyIcon
                {
                    Icon = SystemIcons.Application,
                    Text = "CampaignHelperOverlay",
                    Visible = true,
                    ContextMenuStrip = menu,
                };

                this.tray.DoubleClick += (_, _) => this.Toggle();
                this.tray.ShowBalloonTip(
                    5000,
                    "CampaignHelperOverlay",
                    "Ctrl+Alt+H — показать/скрыть, Ctrl+Alt+Q — закрыть, x в заголовке — тоже закрыть.",
                    ToolTipIcon.Info);

                this.hotkeys = new HotkeyWindow(this.Toggle, () => Close(), () => this.app.ToggleSettings());
            }

            /// <summary>Closes the message loop and with it the application.</summary>
            public void Close()
            {
                this.Dispose();
                this.ExitThread();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    this.tray.Visible = false;
                    this.tray.Dispose();
                    this.hotkeys.Destroy();
                }

                base.Dispose(disposing);
            }

            private void Toggle() => this.app.Visible = !this.app.Visible;
        }

        /// <summary>Message-only window used to receive WM_HOTKEY.</summary>
        private sealed class HotkeyWindow : NativeWindow
        {
            private const int WmHotkey = 0x0312;
            private readonly Action onToggle;
            private readonly Action onQuit;
            private readonly Action onSettings;

            public HotkeyWindow(Action onToggle, Action onQuit, Action onSettings)
            {
                this.onToggle = onToggle;
                this.onQuit = onQuit;
                this.onSettings = onSettings;

                this.CreateHandle(new CreateParams
                {
                    Caption = "CampaignHelperOverlayHotkeys",
                    Parent = new IntPtr(-3), // HWND_MESSAGE
                });

                RegisterHotKey(this.Handle, HotkeyToggle, ModControl | ModAlt, VkH);
                var ok = RegisterHotKey(this.Handle, HotkeyQuit, ModControl | ModAlt, VkQ);
                RegisterHotKey(this.Handle, HotkeySettings, ModControl | ModAlt, VkS);
                try
                {
                    var dir = Path.Join(AppContext.BaseDirectory, "config", "logs");
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Join(dir, "campaignhelperoverlay.log"),
                        $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [INFO] hotkey quit registered={ok} err={Marshal.GetLastWin32Error()}{Environment.NewLine}");
                }
                catch
                {
                }
            }

            public void Destroy()
            {
                if (this.Handle == IntPtr.Zero)
                {
                    return;
                }

                UnregisterHotKey(this.Handle, HotkeyToggle);
                UnregisterHotKey(this.Handle, HotkeyQuit);
                this.DestroyHandle();
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WmHotkey)
                {
                    switch (m.WParam.ToInt32())
                    {
                        case HotkeyToggle:
                            this.onToggle();
                            return;
                        case HotkeyQuit:
                            this.onQuit();
                            return;
                    }
                }

                base.WndProc(ref m);
            }

            [DllImport("user32.dll")]
            private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

            [DllImport("user32.dll")]
            private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        }
    }

    /// <summary>Holds the action that ends the application.</summary>
    internal static class Lifecycle
    {
        /// <summary>Gets or sets the callback that closes the message loop.</summary>
        public static Action? ExitRequested { get; set; }

        /// <summary>Gets or sets the callback that runs before the process ends.</summary>
        public static Action? BeforeExit { get; set; }
    }
}
