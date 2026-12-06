// <copyright file="OverlayApp.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace CampaignHelperOverlay
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Numerics;
    using System.Threading;
    using ClickableTransparentOverlay;
    using ImGuiNET;

    /// <summary>
    ///     Standalone overlay: campaign bonuses of Acts 1-4 and the vendor regex button.
    ///     Everything is derived from Client.txt; the game memory is never touched.
    /// </summary>
    public sealed partial class OverlayApp : Overlay
    {
        private static readonly Vector4 Gold = new(0.95f, 0.92f, 0.75f, 1f);
        private static readonly Vector4 Grey = new(0.55f, 0.55f, 0.60f, 1f);
        private static readonly Vector4 White = new(0.92f, 0.92f, 0.92f, 1f);
        private static readonly Vector4 Green = new(0.55f, 0.95f, 0.55f, 1f);
        private static readonly Vector4 Orange = new(1f, 0.65f, 0.20f, 1f);
        private static readonly Vector4 Red = new(1f, 0.42f, 0.38f, 1f);

        private const float MainWidth = 320f;
        private const float IslandsWidth = 190f;

        private static readonly string[] GameProcessNames =
        {
            "PathOfExileSteam", "PathOfExile2", "PathOfExile_x64", "PathOfExile",
        };

        private readonly Settings settings;
        private readonly string settingsPath;
        private readonly DiagnosticLog log;
        private readonly LogState state;
        private ClientLogTail? tail;
        private double saveAt;
        private double pasteAt;
        private int pasteStage;
        private string pasteText = string.Empty;
        private string lastRegex = string.Empty;
        private List<string> dropped = new();
        private Vector2 mainSize = new(MainWidth, 200f);
        private bool fontApplied;
        private double lastFrameAt;
        private double nextLogProbeAt;
        private double chatAt;
        private string chatCommand = string.Empty;
        private bool loggedNoLog;
        private bool trackStarted;
        private readonly object pumpLock = new();

        /// <summary>Initializes a new instance of the <see cref="OverlayApp"/> class.</summary>
        /// <param name="settingsPath">Path to settings.json.</param>
        public OverlayApp(string settingsPath)
        {
            this.settingsPath = settingsPath;
            this.settings = Settings.Load(settingsPath);
            // DiagnosticLog adds its own "config/logs" below the directory it is given.
            this.log = new DiagnosticLog(AppContext.BaseDirectory) { Enabled = true };
            this.state = new LogState(this.settings);
            this.state.ForceCharacter(this.settings.CharacterOverride);
            this.state.LoadSuggestedFromConfig(Path.Join(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "My Games",
                "Path of Exile 2",
                "poe2_production_Config.ini"));
            this.lastRegex = RegexBuilder.Build(this.settings.Vendor);

            // Size can only be set after the render window exists, so leave the library default.
            try
            {
                this.VSync = true;
            }
            catch (Exception ex)
            {
                this.log.Info($"vsync: {ex.Message}");
            }


            this.log.Info($"start: settings '{settingsPath}'");
        }

        /// <summary>Gets or sets a value indicating whether the windows are drawn.</summary>
        public bool Visible
        {
            get => this.settings.Visible;
            set
            {
                this.settings.Visible = value;
                this.SaveSettings();
            }
        }

        /// <summary>Starts reading the client log.</summary>
        public void StartTracking()
        {
            if (this.trackStarted)
            {
                return;
            }

            var path = this.ResolveLogPath();
            if (string.IsNullOrEmpty(path))
            {
                if (!this.loggedNoLog)
                {
                    this.loggedNoLog = true;
                    this.log.Info("log not found yet, will keep probing every 2s");
                }

                return;
            }

            this.loggedNoLog = false;

            this.state.PrimeFromHistory(path);
            this.tail = new ClientLogTail(path);
            this.tail.Start();
            this.trackStarted = true;
            this.log.Info($"tracking '{path}' running={this.tail.Running} character='{this.state.Character}' " +
                          $"level={this.state.CharacterLevel} deaths={this.state.Deaths} thread={Environment.CurrentManagedThreadId}");
        }

        /// <inheritdoc/>
        protected override void Render()
        {
            if (!this.fontApplied)
            {
                this.fontApplied = true;
                try
                {
                    var font = File.Exists(@"C:\Windows\Fonts\segoeui.ttf")
                        ? @"C:\Windows\Fonts\segoeui.ttf"
                        : @"C:\Windows\Fonts\arial.ttf";
                    this.ReplaceFont(font, 16, new ushort[] { 0x0020, 0x00FF, 0x0400, 0x04FF, 0 });
                    this.log.Info($"font applied: {font}");
                }
                catch (Exception ex)
                {
                    this.log.Info($"font: {ex.Message}");
                }
            }

            this.PumpLog();

            if (!this.settings.Visible)
            {
                return;
            }

            this.TickPaste();
            this.TickChat();
            this.DrawMainWindow();

            if (this.state.Act == 4 && !this.state.InInterlude)
            {
                this.DrawIslandsWindow();
            }

            if (this.showSettings)
            {
                this.DrawSettingsWindow();
            }

            this.SaveIfPending();
            this.LimitFrameRate();
        }

        /// <summary>Caps the render loop at ~60 fps instead of letting it spin as fast as possible.</summary>
        private void LimitFrameRate()
        {
            var fps = Math.Clamp(this.settings.Fps, 10, 144);
            var frameMs = 1000.0 / fps;
            var now = Now();
            var elapsed = (now - this.lastFrameAt) * 1000.0;
            this.lastFrameAt = now;

            if (elapsed > 0 && elapsed < frameMs)
            {
                Thread.Sleep((int)Math.Max(1, frameMs - elapsed));
            }
        }
        /// <summary>Stops the log reader and saves the settings.</summary>
        public void Shutdown()
        {
            this.tail?.Dispose();
            this.tail = null;
            this.SaveSettings();
        }

        /// <summary>Triggers the regex button programmatically (used by the tray menu).</summary>
        public void RequestRegex()
        {
            var built = RegexBuilder.BuildDetailed(this.settings.Vendor);
            this.lastRegex = built.Regex;
            this.dropped = built.Dropped;
            ImGui.SetClipboardText(this.lastRegex);
            this.pasteText = this.lastRegex;
            this.pasteStage = 1;
            this.pasteAt = Now() + 0.10d;
            this.log.Info($"regex requested: '{this.lastRegex}'");
        }

        private void PumpLog()
        {
            lock (this.pumpLock)
            {
            if (this.tail == null)
            {
                if (Now() >= this.nextLogProbeAt)
                {
                    this.nextLogProbeAt = Now() + 2.0d;
                    this.StartTracking();
                }

                if (this.tail == null)
                {
                    return;
                }
            }

            var guard = 0;
            while (this.tail.TryDequeue(out var line) && guard++ < 500)
            {
                this.state.Process(line);
            }

            if (this.state.Dirty)
            {
                this.saveAt = Now() + 0.5d;
            }
            }
        }

        private void DrawMainWindow()
        {
            var act = this.state.Act;
            var entries = BonusTable.ForAct(act);
            this.state.EnsureOwner();
            var done = this.state.CurrentBonuses;
            var scale = Math.Clamp(this.settings.FontScale, 0.6f, 1.2f);

            if (!this.settings.Placed)
            {
                var display = ImGui.GetIO().DisplaySize;
                this.settings.Position = new Vector2(display.X * 0.015f, display.Y * 0.45f);
                this.settings.Placed = true;
            }

            ImGui.SetNextWindowPos(this.settings.Position, ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSizeConstraints(new Vector2(MainWidth, 0f), new Vector2(MainWidth, 1500f));
            ImGui.SetNextWindowBgAlpha(0.92f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8f, 6f));
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(6f, 3f));

            var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize;
            if (this.settings.Pinned)
            {
                flags |= ImGuiWindowFlags.NoMove;
            }

            var title = this.state.InInterlude ? "Бонусы - Интерлюдия" : $"Бонусы - {BonusTable.ActName(act)}";
            if (!ImGui.Begin($"{title}###campaignhelperoverlay_main", flags))
            {
                ImGui.End();
                ImGui.PopStyleVar(2);
                return;
            }

            this.DrawHeader(act);
            ImGui.SetWindowFontScale(scale);

            if (this.settings.MainCollapsed)
            {
                this.FinishMainWindow();
                return;
            }

            var doneInAct = entries.Count(e => done.Contains(e.Id));
            var totalDone = BonusTable.All.Count(e => done.Contains(e.Id));

            ImGui.TextColored(Gold, $"{doneInAct}/{entries.Count}");
            ImGui.SameLine();
            var shown = this.state.CharacterVerified
                ? this.state.Character
                : (string.IsNullOrEmpty(this.state.SuggestedCharacter) ? this.state.Character : this.state.SuggestedCharacter + "?");
            ImGui.TextDisabled($"чар: {(string.IsNullOrEmpty(shown) ? "?" : shown)}");
            ImGui.SameLine();
            ImGui.TextDisabled($"всего {totalDone}/{BonusTable.All.Count}");

            this.DrawLevelRow();
            this.DrawStatsRow();

            ImGui.Separator();

            if (this.settings.Pinned)
            {
                ImGui.BeginDisabled();
            }

            if (this.state.InInterlude)
            {
                ImGui.TextDisabled("(В 1.0 интерлюдии не будет)");
            }
            else
            {
                foreach (var entry in entries)
                {
                    var isDone = done.Contains(entry.Id);
                    if (ImGui.Checkbox($"##{entry.Id}", ref isDone))
                    {
                        if (isDone)
                        {
                            if (!done.Contains(entry.Id))
                            {
                                done.Add(entry.Id);
                            }
                        }
                        else
                        {
                            done.Remove(entry.Id);
                        }

                        this.saveAt = Now() + 0.5d;
                    }

                    if (ImGui.IsItemHovered())
                    {
                        ImGui.SetTooltip($"{entry.Zone} / {entry.Source}");
                    }

                    if (this.settings.ShowBonusText)
                    {
                        ImGui.SameLine();
                        ImGui.PushStyleColor(ImGuiCol.Text, isDone ? Grey : White);
                        ImGui.TextUnformatted(entry.Bonus);
                        ImGui.PopStyleColor();

                        if (ImGui.IsItemHovered())
                        {
                            ImGui.SetTooltip($"{entry.Zone} / {entry.Source}");
                        }
                    }

                    if (this.settings.ShowZone)
                    {
                        ImGui.SameLine();
                        ImGui.PushStyleColor(ImGuiCol.Text, isDone ? Grey : new Vector4(0.62f, 0.66f, 0.74f, 1f));
                        ImGui.TextUnformatted(entry.Zone);
                        ImGui.PopStyleColor();
                    }

                    if (this.settings.ShowBoss)
                    {
                        ImGui.SameLine();
                        ImGui.PushStyleColor(ImGuiCol.Text, isDone ? Grey : new Vector4(0.58f, 0.58f, 0.62f, 1f));
                        ImGui.TextUnformatted(entry.Source);
                        ImGui.PopStyleColor();
                    }
                }

                if (ImGui.SmallButton("сброс акта"))
                {
                    done.RemoveAll(id => entries.Any(e => e.Id == id));
                    this.saveAt = Now() + 0.5d;
                }
            }

            if (this.settings.Pinned)
            {
                ImGui.EndDisabled();
            }

            this.FinishMainWindow();
        }

        private void FinishMainWindow()
        {
            this.settings.Position = ImGui.GetWindowPos();
            this.mainSize = ImGui.GetWindowSize();
            ImGui.SetWindowFontScale(1f);
            ImGui.End();
            ImGui.PopStyleVar(2);
        }

        private void DrawHeader(int act)
        {
            var style = ImGui.GetStyle();
            const float size = 16f;
            var button = new Vector2(size + 6f, size + 2f);
            var headerTop = ImGui.GetCursorScreenPos();
            var headerHeight = Math.Max(button.Y, ImGui.GetFontSize() + 4f);

            ImGui.TextUnformatted(this.state.InInterlude ? "Интерлюдия" : BonusTable.ActName(act));

            var rightEdge = ImGui.GetWindowWidth() - style.WindowPadding.X;
            var collapse = new Vector2(16f, button.Y);
            var close = new Vector2(16f, button.Y);
            ImGui.SameLine(Math.Max(rightEdge - button.X - collapse.X - close.X - 8f, ImGui.GetCursorPosX() + 8f));

            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.30f, 0.12f, 0.14f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.52f, 0.16f, 0.18f, 1f));
            if (ImGui.Button("x##close", close))
            {
                Program.ExitApp();
            }

            ImGui.PopStyleColor(2);

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("закрыть оверлей (или Ctrl+Alt+Q)");
            }

            ImGui.SameLine();

            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.14f, 0.16f, 0.22f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.26f, 0.32f, 0.46f, 1f));
            if (ImGui.Button(this.settings.MainCollapsed ? "+##expand" : "_##collapse", collapse))
            {
                this.settings.MainCollapsed = !this.settings.MainCollapsed;
                this.SaveSettings();
            }

            ImGui.PopStyleColor(2);
            ImGui.SameLine();

            var pinned = this.settings.Pinned;
            ImGui.PushStyleColor(ImGuiCol.Button, pinned ? new Vector4(0.30f, 0.38f, 0.55f, 1f) : new Vector4(0.14f, 0.16f, 0.22f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.26f, 0.32f, 0.46f, 1f));
            var clicked = ImGui.Button("##pin", button);
            ImGui.PopStyleColor(2);

            var min = ImGui.GetItemRectMin();
            var max = ImGui.GetItemRectMax();
            var center = new Vector2((min.X + max.X) * 0.5f, min.Y + ((max.Y - min.Y) * 0.42f));
            var drawList = ImGui.GetWindowDrawList();
            var color = ImGui.GetColorU32(pinned ? new Vector4(1f, 0.86f, 0.45f, 1f) : Gold);
            drawList.AddCircleFilled(center, 3.2f, color);
            drawList.AddLine(center + new Vector2(0f, 3.2f), center + new Vector2(0f, 8.5f), color, 1.6f);
            drawList.AddLine(center + new Vector2(-2.4f, 5.8f), center + new Vector2(2.4f, 5.8f), color, 1.4f);

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(pinned ? "открепить окно" : "закрепить: активны только прищепка и regex");
            }

            if (clicked)
            {
                this.settings.Pinned = !this.settings.Pinned;
                this.SaveSettings();
            }

            if (!pinned)
            {
                var hovered = ImGui.IsMouseHoveringRect(
                    headerTop,
                    new Vector2(headerTop.X + ImGui.GetWindowWidth(), headerTop.Y + headerHeight)) &&
                    !ImGui.IsItemHovered();

                if (hovered && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
                {
                    ImGui.SetWindowPos(ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta);
                }
            }

            ImGui.Separator();
        }

        private void DrawLevelRow()
        {
            var rightEdge = ImGui.GetWindowWidth() - ImGui.GetStyle().WindowPadding.X;
            var hasLevels = this.state.CharacterLevel > 0 && this.state.AreaLevel > 0;
            var delta = this.state.CharacterLevel - this.state.AreaLevel;
            var prefix = hasLevels ? $"Уровень: {this.state.CharacterLevel} " : "Уровень: ? ";
            var bracket = hasLevels ? $"({delta:+0;-0;0})" : string.Empty;
            var color = delta >= -3 ? Green : delta == -4 ? Orange : Red;
            var width = ImGui.CalcTextSize(prefix).X + (bracket.Length > 0 ? ImGui.CalcTextSize(bracket).X : 0f);

            ImGui.SetCursorPosX(Math.Max(rightEdge - width, ImGui.GetStyle().WindowPadding.X));
            ImGui.TextUnformatted(prefix);

            if (bracket.Length > 0)
            {
                ImGui.SameLine(0f, 0f);
                ImGui.PushStyleColor(ImGuiCol.Text, color);
                ImGui.TextUnformatted(bracket);
                ImGui.PopStyleColor();
            }
        }

        private void DrawStatsRow()
        {
            if (!this.settings.ShowButton)
            {
                return;
            }

            var style = ImGui.GetStyle();
            var deaths = $"смерти: {this.state.Deaths}";
            var deathsWidth = ImGui.CalcTextSize(deaths).X;
            var buttonWidth = ImGui.CalcTextSize("regex").X + (style.FramePadding.X * 2f);
            var startX = ImGui.GetWindowWidth() - style.WindowPadding.X - buttonWidth - 12f - deathsWidth;

            ImGui.SetCursorPosX(Math.Max(startX, style.WindowPadding.X));

            ImGui.PushStyleColor(ImGuiCol.Text, Gold);
            ImGui.TextUnformatted(deaths);
            ImGui.PopStyleColor();
            ImGui.SameLine();

            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.16f, 0.20f, 0.30f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.24f, 0.30f, 0.44f, 1f));
            ImGui.PushStyleColor(ImGuiCol.Text, Gold);
            var clicked = ImGui.Button("regex");
            ImGui.PopStyleColor(3);

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip(this.lastRegex.Length > 0 ? this.lastRegex : "пусто: проверь настройки");
            }

            if (clicked)
            {
                this.RequestRegex();
            }
        }

        private void DrawIslandsWindow()
        {
            this.state.EnsureOwner();
            var visited = this.state.CurrentIslands;
            var position = new Vector2(this.settings.Position.X + this.mainSize.X + 6f, this.settings.Position.Y);

            ImGui.SetNextWindowPos(position, ImGuiCond.Always);
            ImGui.SetNextWindowSizeConstraints(new Vector2(IslandsWidth, 0f), new Vector2(IslandsWidth, 1500f));
            ImGui.SetNextWindowBgAlpha(0.92f);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(8f, 6f));
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(6f, 3f));

            var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize |
                        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize |
                        ImGuiWindowFlags.NoSavedSettings;

            if (!ImGui.Begin("###campaignhelperoverlay_islands", flags))
            {
                ImGui.End();
                ImGui.PopStyleVar(2);
                return;
            }

            ImGui.SetWindowFontScale(Math.Clamp(this.settings.FontScale, 0.6f, 1.2f));

            var done = IslandTable.All.Count(i => visited.Contains(i.Id));
            ImGui.TextColored(Gold, $"Острова {done}/{IslandTable.All.Count}");

            ImGui.SameLine(Math.Max(ImGui.GetWindowWidth() - ImGui.GetStyle().WindowPadding.X - 16f, 100f));
            if (ImGui.Button(this.settings.IslandsCollapsed ? "+##islands_expand" : "_##islands_collapse", new Vector2(16f, 0f)))
            {
                this.settings.IslandsCollapsed = !this.settings.IslandsCollapsed;
                this.SaveSettings();
            }

            if (!this.settings.IslandsCollapsed)
            {
                ImGui.Separator();

                if (this.settings.Pinned)
                {
                    ImGui.BeginDisabled();
                }

                for (var index = 0; index < IslandTable.All.Count; index++)
                {
                    var island = IslandTable.All[index];
                    ImGui.PushStyleColor(ImGuiCol.Text, Grey);
                    ImGui.TextUnformatted($"{index + 1}.");
                    ImGui.PopStyleColor();
                    ImGui.SameLine();

                    var isDone = visited.Contains(island.Id);
                    if (ImGui.Checkbox($"##{island.Id}", ref isDone))
                    {
                        if (isDone)
                        {
                            if (!visited.Contains(island.Id))
                            {
                                visited.Add(island.Id);
                            }
                        }
                        else
                        {
                            visited.Remove(island.Id);
                        }

                        this.saveAt = Now() + 0.5d;
                    }

                    ImGui.SameLine();
                    ImGui.PushStyleColor(ImGuiCol.Text, isDone ? Grey : White);
                    ImGui.TextUnformatted(island.Name);
                    ImGui.PopStyleColor();
                }

                if (this.settings.Pinned)
                {
                    ImGui.EndDisabled();
                }
            }

            ImGui.SetWindowFontScale(1f);
            ImGui.End();
            ImGui.PopStyleVar(2);
        }

        private void TickPaste()
        {
            if (this.pasteAt <= 0d || string.IsNullOrEmpty(this.pasteText) || Now() < this.pasteAt)
            {
                return;
            }

            if (this.pasteStage == 1)
            {
                var handle = FindGameWindow();
                var focused = KeyboardInput.FocusWindow(handle);
                var sent = KeyboardInput.SendCtrlF();
                this.log.Info($"ctrl+f: hwnd=0x{handle.ToInt64():X} focused={focused} sent={sent}");
                this.pasteStage = 2;
                this.pasteAt = Now() + 0.30d;
                return;
            }

            var typed = KeyboardInput.TypeText(this.pasteText);
            this.log.Info($"paste: typed={typed} chars={this.pasteText.Length}");
            this.pasteAt = 0d;
            this.pasteText = string.Empty;
            this.pasteStage = 0;
        }

        private static IntPtr FindGameWindow()
        {
            foreach (var name in GameProcessNames)
            {
                try
                {
                    foreach (var process in Process.GetProcessesByName(name))
                    {
                        if (process.MainWindowHandle != IntPtr.Zero)
                        {
                            return process.MainWindowHandle;
                        }
                    }
                }
                catch
                {
                    // ignore
                }
            }

            return IntPtr.Zero;
        }

        private string ResolveLogPath()
        {
            if (!string.IsNullOrWhiteSpace(this.settings.LogPath) && File.Exists(this.settings.LogPath))
            {
                return this.settings.LogPath;
            }

            foreach (var name in GameProcessNames)
            {
                try
                {
                    foreach (var process in Process.GetProcessesByName(name))
                    {
                        var exe = process.MainModule?.FileName;
                        if (string.IsNullOrEmpty(exe))
                        {
                            continue;
                        }

                        var candidate = Path.Join(Path.GetDirectoryName(exe), "logs", "Client.txt");
                        if (File.Exists(candidate))
                        {
                            return candidate;
                        }
                    }
                }
                catch
                {
                    // ignore access errors
                }
            }

            var roots = new[]
            {
                @"C:\Program Files (x86)\Steam\steamapps\common",
                @"C:\Program Files\Steam\steamapps\common",
                @"D:\SteamLibrary\steamapps\common",
                @"E:\SteamLibrary\steamapps\common",
                @"F:\SteamLibrary\steamapps\common",
            };

            foreach (var root in roots)
            {
                var candidate = Path.Join(root, "Path of Exile 2", "logs", "Client.txt");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private void SaveSettings()
        {
            this.settings.Save(this.settingsPath);
        }

        private void SaveIfPending()
        {
            if (this.saveAt > 0d && Now() >= this.saveAt)
            {
                this.saveAt = 0d;
                this.SaveSettings();
            }
        }

        private static double Now() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    }
}
