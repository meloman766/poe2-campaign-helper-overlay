// <copyright file="Settings.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace CampaignHelperOverlay
{
    using System.Collections.Generic;
    using System.IO;
    using System.Numerics;
    using Newtonsoft.Json;

    /// <summary>Everything the overlay remembers between runs.</summary>
    public sealed class Settings
    {
        /// <summary>Gets or sets the main window position.</summary>
        public Vector2 Position = new(60f, 300f);

        /// <summary>Gets or sets a value indicating whether the position was stored already.</summary>
        public bool Placed;

        /// <summary>Gets or sets a value indicating whether the regex button is shown.</summary>
        public bool ShowButton = true;

        /// <summary>Gets or sets a value indicating whether the bonus text is shown in a row.</summary>
        public bool ShowBonusText = true;

        /// <summary>Gets or sets a value indicating whether the zone is shown in a row.</summary>
        public bool ShowZone;

        /// <summary>Gets or sets a value indicating whether the boss is shown in a row.</summary>
        public bool ShowBoss;

        /// <summary>Gets or sets the render frame rate cap (30 is plenty for a checklist).</summary>
        public int Fps = 30;

        /// <summary>Gets or sets the font scale of the windows.</summary>
        public float FontScale = 0.85f;

        /// <summary>Gets or sets a value indicating whether only the pin and regex stay usable.</summary>
        public bool Pinned;

        /// <summary>Gets or sets a value indicating whether the main window is collapsed.</summary>
        public bool MainCollapsed;

        /// <summary>Gets or sets a value indicating whether the islands panel is collapsed.</summary>
        public bool IslandsCollapsed;

        /// <summary>Gets or sets a value indicating whether the windows are visible at all.</summary>
        public bool Visible = true;

        /// <summary>Gets or sets the explicit Client.txt path (empty = auto-detect).</summary>
        public string LogPath = string.Empty;

        /// <summary>Gets or sets a forced character name (empty = detect from the log).</summary>
        public string CharacterOverride = string.Empty;

        /// <summary>Gets the ids of collected bonuses.</summary>
        public List<string> DoneBonuses = new();

        /// <summary>Gets the collected bonus ids per character.</summary>
        public Dictionary<string, List<string>> BonusByCharacter = new();

        /// <summary>Gets the visited island ids per character.</summary>
        public Dictionary<string, List<string>> IslandsByCharacter = new();

        /// <summary>Gets the ids of visited Act 4 islands.</summary>
        public List<string> DoneIslands = new();

        /// <summary>Gets the death counter per character name.</summary>
        public Dictionary<string, int> Deaths = new();

        /// <summary>Gets or sets the vendor regex configuration.</summary>
        public VendorSettings Vendor = new();

        /// <summary>Loads settings from disk, or returns defaults.</summary>
        public static Settings Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var loaded = JsonConvert.DeserializeObject<Settings>(File.ReadAllText(path));
                    if (loaded != null)
                    {
                        loaded.Vendor ??= new VendorSettings();
                        loaded.DoneBonuses ??= new List<string>();
                        loaded.BonusByCharacter ??= new Dictionary<string, List<string>>();
                        loaded.IslandsByCharacter ??= new Dictionary<string, List<string>>();
                        loaded.DoneIslands ??= new List<string>();
                        loaded.Deaths ??= new Dictionary<string, int>();
                        return loaded;
                    }
                }
            }
            catch
            {
                // fall through to defaults
            }

            return new Settings();
        }

        /// <summary>Saves settings to disk.</summary>
        public void Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch
            {
                // ignore write errors, the overlay must keep running
            }
        }
    }
}
