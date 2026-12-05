// <copyright file="Program.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace CampaignHelperOverlay
{
    using System;
    using System.Drawing;
    using System.IO;
    using System.Threading;
    using System.Windows.Forms;

    /// <summary>Entry point: starts the overlay, the tray icon and the global hotkey.</summary>
    internal static class Program
    {
        private const int HotkeyId = 0xC0DE;
        private const int HotkeyQuitId = 0xC0DF;
        private const uint ModControl = 0x0002;
        private const uint ModAlt = 0x0001;
        private const uint VkH = 0x48;
        private const uint VkQ = 0x51;

        /// <summary>Closes the application from the overlay thread.</summary>
        public static void ExitApp() => Application.Exit();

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

            using var form = new TrayForm(app);
            Application.Run(form);

            app.Shutdown();
        }

        /// <summary>Hidden window that owns the tray icon and the global hotkey.</summary>
        private sealed class TrayForm : Form
        {
            private readonly OverlayApp app;
            private readonly NotifyIcon tray;

            public TrayForm(OverlayApp app)
            {
                this.app = app;

                this.FormBorderStyle = FormBorderStyle.None;
                this.ShowInTaskbar = false;
                this.WindowState = FormWindowState.Minimized;
                this.Opacity = 0;
                this.Size = new Size(1, 1);

                var menu = new ContextMenuStrip();
                menu.Items.Add("Показать / скрыть  (Ctrl+Alt+H)", null, (_, _) => this.Toggle());
                menu.Items.Add("Скопировать regex", null, (_, _) => this.app.RequestRegex());
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Выход  (Ctrl+Alt+Q)", null, (_, _) => ExitApp());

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
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                RegisterHotKey(this.Handle, HotkeyId, ModControl | ModAlt, VkH);
                RegisterHotKey(this.Handle, HotkeyQuitId, ModControl | ModAlt, VkQ);
            }

            protected override void WndProc(ref Message m)
            {
                const int WmHotkey = 0x0312;
                if (m.Msg == WmHotkey)
                {
                    switch (m.WParam.ToInt32())
                    {
                        case HotkeyId:
                            this.Toggle();
                            return;
                        case HotkeyQuitId:
                            ExitApp();
                            return;
                    }
                }

                base.WndProc(ref m);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    this.tray.Visible = false;
                    this.tray.Dispose();
                    UnregisterHotKey(this.Handle, HotkeyId);
                    UnregisterHotKey(this.Handle, HotkeyQuitId);
                }

                base.Dispose(disposing);
            }

            private void Toggle()
            {
                this.app.Visible = !this.app.Visible;
            }

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        }
    }
}
