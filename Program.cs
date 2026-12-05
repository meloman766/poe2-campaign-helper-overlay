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
        private const uint ModControl = 0x0002;
        private const uint ModAlt = 0x0001;
        private const uint VkH = 0x48;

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
                menu.Items.Add("Выход", null, (_, _) => this.Close());

                this.tray = new NotifyIcon
                {
                    Icon = SystemIcons.Application,
                    Text = "CampaignHelperOverlay",
                    Visible = true,
                    ContextMenuStrip = menu,
                };

                this.tray.DoubleClick += (_, _) => this.Toggle();
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                RegisterHotKey(this.Handle, HotkeyId, ModControl | ModAlt, VkH);
            }

            protected override void WndProc(ref Message m)
            {
                const int WmHotkey = 0x0312;
                if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId)
                {
                    this.Toggle();
                    return;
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
