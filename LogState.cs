// <copyright file="LogState.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace CampaignHelperOverlay
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    ///     Game state derived purely from the client log — no game memory is touched.
    ///     <para>
    ///     Area and its level come from "Generating level N area \"G4_2_1\"", the character level from
    ///     "&lt;name&gt; (Ascendancy) is now level N", deaths from "&lt;name&gt; has been slain" and
    ///     bonuses from the "has received ..." reward lines.
    ///     </para>
    /// </summary>
    public sealed class LogState
    {
        private static readonly Regex LevelUpRegex = new(
            "\\] : (?<name>.+?) \\(.+?\\) is now level (?<level>\\d+)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex AreaLevelRegex = new(
            "Generating level (?<level>\\d+) area \"(?<id>[^\"]+)\"",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly Settings settings;
        private string progressOwner = string.Empty;

        /// <summary>Gets a value indicating whether the character name was seen in this session.</summary>
        public bool CharacterVerified { get; private set; }

        /// <summary>Gets a hint name from the game config (not trusted for progress).</summary>
        public string SuggestedCharacter { get; private set; } = string.Empty;

        /// <summary>Initializes a new instance of the <see cref="LogState"/> class.</summary>
        /// <param name="settings">Settings that receive the progress.</param>
        public LogState(Settings settings) => this.settings = settings;

        /// <summary>Gets the current area id.</summary>
        public string AreaId { get; private set; } = string.Empty;

        /// <summary>Gets the current area level.</summary>
        public int AreaLevel { get; private set; }

        /// <summary>Gets the character name.</summary>
        public string Character { get; private set; } = string.Empty;

        /// <summary>Gets the character level.</summary>
        public int CharacterLevel { get; private set; }

        /// <summary>Gets the act derived from the area id.</summary>
        public int Act { get; private set; } = 1;

        /// <summary>Gets a value indicating whether the player is in an interlude area.</summary>
        public bool InInterlude { get; private set; }

        /// <summary>Gets a value indicating whether anything changed that should be saved.</summary>
        public bool Dirty { get; private set; }

        /// <summary>Gets the collected bonus ids of the current character.</summary>
        public List<string> CurrentBonuses { get; private set; } = new();

        /// <summary>Gets the visited island ids of the current character.</summary>
        public List<string> CurrentIslands { get; private set; } = new();

        /// <summary>Gets the death count of the current character.</summary>
        public int Deaths => this.settings.Deaths.TryGetValue(this.Character ?? string.Empty, out var value) ? value : 0;

        /// <summary>
        ///     Binds progress to the character name. The old build kept one global list, so it is moved
        ///     into the bucket of whoever is active now.
        /// </summary>
        public void EnsureOwner()
        {
            var key = this.CharacterVerified && !string.IsNullOrEmpty(this.Character) ? this.Character : "unknown";
            if (key == this.progressOwner)
            {
                return;
            }

            var bonuses = this.settings.BonusByCharacter;
            var islands = this.settings.IslandsByCharacter;

            if (!bonuses.TryGetValue(key, out var bonusList))
            {
                bonusList = new List<string>();
                bonuses[key] = bonusList;
            }

            if (!islands.TryGetValue(key, out var islandList))
            {
                islandList = new List<string>();
                islands[key] = islandList;
            }

            // The old global lists are parked under "legacy" so they cannot leak into a new character.
            if (this.settings.DoneBonuses is { Count: > 0 } legacyBonuses)
            {
                var legacyKey = "legacy";
                if (!bonuses.TryGetValue(legacyKey, out var legacyBucket))
                {
                    legacyBucket = new List<string>();
                    bonuses[legacyKey] = legacyBucket;
                }

                foreach (var id in legacyBonuses)
                {
                    if (!legacyBucket.Contains(id))
                    {
                        legacyBucket.Add(id);
                    }
                }

                this.settings.DoneBonuses = new List<string>();
            }

            if (this.settings.DoneIslands is { Count: > 0 } legacyIslands)
            {
                var legacyKey = "legacy";
                if (!islands.TryGetValue(legacyKey, out var legacyBucket))
                {
                    legacyBucket = new List<string>();
                    islands[legacyKey] = legacyBucket;
                }

                foreach (var id in legacyIslands)
                {
                    if (!legacyBucket.Contains(id))
                    {
                        legacyBucket.Add(id);
                    }
                }

                this.settings.DoneIslands = new List<string>();
            }

            if (this.progressOwner == "unknown" && key != "unknown")
            {
                this.MergeInto("unknown", key);
            }

            this.CurrentBonuses = bonusList;
            this.CurrentIslands = islandList;
            this.progressOwner = key;
        }
        /// <summary>Moves one bucket into another; used when the character name becomes known.</summary>
        private void MergeInto(string from, string to)
        {
            if (this.settings.BonusByCharacter.Remove(from, out var oldBonuses) &&
                this.settings.BonusByCharacter.TryGetValue(to, out var newBonuses))
            {
                foreach (var id in oldBonuses)
                {
                    if (!newBonuses.Contains(id))
                    {
                        newBonuses.Add(id);
                    }
                }
            }

            if (this.settings.IslandsByCharacter.Remove(from, out var oldIslands) &&
                this.settings.IslandsByCharacter.TryGetValue(to, out var newIslands))
            {
                foreach (var id in oldIslands)
                {
                    if (!newIslands.Contains(id))
                    {
                        newIslands.Add(id);
                    }
                }
            }
        }
        /// <summary>
        ///     Reads the last character mentioned in poe2_production_Config.ini (active_builds).
        ///     Only a display hint: the file is not guaranteed to match the current character.
        /// </summary>
        public void LoadSuggestedFromConfig(string configPath)
        {
            try
            {
                if (!File.Exists(configPath))
                {
                    return;
                }

                var text = File.ReadAllText(configPath);
                var matches = System.Text.RegularExpressions.Regex.Matches(text, "\"character\":\"(?<name>[^\"]+)\"");
                if (matches.Count > 0)
                {
                    this.SuggestedCharacter = matches[matches.Count - 1].Groups["name"].Value.Trim();
                }
            }
            catch
            {
                // a hint is optional
            }
        }
        /// <summary>Forces the character name (settings override) and marks it verified.</summary>
        public void ForceCharacter(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }

            this.Character = name.Trim();
            this.CharacterVerified = true;
            this.EnsureOwner();
        }
        /// <summary>Consumes one log line.</summary>
        public void Process(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }

            var area = AreaLevelRegex.Match(line);
            if (area.Success)
            {
                this.OnArea(area.Groups["id"].Value, int.Parse(area.Groups["level"].Value));
                return;
            }

            var levelUp = LevelUpRegex.Match(line);
            if (levelUp.Success)
            {
                this.Character = levelUp.Groups["name"].Value.Trim();
                this.CharacterLevel = int.Parse(levelUp.Groups["level"].Value);
                this.EnsureOwner();
                return;
            }

            if (BonusAutoRules.TryParseCharacterHint(line, out var hintOwner))
            {
                this.Character = hintOwner;
                this.CharacterVerified = true;
                this.EnsureOwner();
            }

            if (DeathTracker.TryParseSlain(line, out var slain))
            {
                this.Character = slain;
                this.settings.Deaths.TryGetValue(slain, out var current);
                this.settings.Deaths[slain] = current + 1;
                this.Dirty = true;
                this.EnsureOwner();
                return;
            }

            if (DeathTracker.TryParseDeathsReply(line, out var reported) && reported > 0 && !string.IsNullOrEmpty(this.Character))
            {
                this.settings.Deaths[this.Character] = reported;
                this.Dirty = true;
                this.EnsureOwner();
                return;
            }

            if (BonusAutoRules.TryParseCharacter(line, out var rewardOwner))
            {
                this.Character = rewardOwner;
                this.EnsureOwner();
            }

            var bonusId = BonusAutoRules.Match(line, this.AreaId);
            this.EnsureOwner();
            if (bonusId != null && !this.CurrentBonuses.Contains(bonusId))
            {
                this.CurrentBonuses.Add(bonusId);
                this.Dirty = true;
            }
        }

        /// <summary>
        ///     Reads the tail of an existing log once: character, level, area and death totals.
        /// </summary>
        public void PrimeFromHistory(string path)
        {
            try
            {
                var ring = new Queue<string>(200000);
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var from = Math.Max(0L, stream.Length - (32L * 1024 * 1024));
                    stream.Seek(from, SeekOrigin.Begin);
                    using var reader = new StreamReader(stream);
                    if (from > 0)
                    {
                        reader.ReadLine();
                    }

                    while (reader.ReadLine() is { } line)
                    {
                        ring.Enqueue(line);
                        if (ring.Count > 200000)
                        {
                            ring.Dequeue();
                        }
                    }
                }

                var deaths = new Dictionary<string, int>(StringComparer.Ordinal);
                var areaId = this.AreaId;
                var areaLevel = this.AreaLevel;
                var character = this.Character;
                var level = this.CharacterLevel;

                foreach (var line in ring)
                {
                    var area = AreaLevelRegex.Match(line);
                    if (area.Success)
                    {
                        areaId = area.Groups["id"].Value;
                        areaLevel = int.Parse(area.Groups["level"].Value);
                        continue;
                    }

                    var levelUp = LevelUpRegex.Match(line);
                    if (levelUp.Success)
                    {
                        character = levelUp.Groups["name"].Value.Trim();
                        level = int.Parse(levelUp.Groups["level"].Value);
                        continue;
                    }

                    if (DeathTracker.TryParseSlain(line, out var slain))
                    {
                        deaths.TryGetValue(slain, out var count);
                        deaths[slain] = count + 1;
                        character = slain;
                        continue;
                    }

                    if (BonusAutoRules.TryParseCharacterHint(line, out var hint))
                    {
                        character = hint;
                    }
                }

                foreach (var pair in deaths)
                {
                    if (!this.settings.Deaths.TryGetValue(pair.Key, out var saved) || pair.Value > saved)
                    {
                        this.settings.Deaths[pair.Key] = pair.Value;
                    }
                }

                if (!string.IsNullOrEmpty(character))
                {
                    // History only suggests the name; the session has to confirm it.
                    this.Character = character;
                    this.CharacterLevel = level;
                }

                this.AreaId = areaId;
                this.AreaLevel = areaLevel;
                this.ApplyArea(areaId);
                this.EnsureOwner();
            }
            catch
            {
                // history is a convenience; keep defaults on failure
            }
        }

        private void OnArea(string areaId, int areaLevel)
        {
            this.AreaId = areaId;
            this.AreaLevel = areaLevel;
            this.ApplyArea(areaId);
        }

        private void ApplyArea(string areaId)
        {
            if (string.IsNullOrEmpty(areaId))
            {
                return;
            }

            this.InInterlude = areaId.StartsWith("P", StringComparison.Ordinal);

            if (areaId.StartsWith("G1", StringComparison.Ordinal))
            {
                this.Act = 1;
            }
            else if (areaId.StartsWith("G2", StringComparison.Ordinal))
            {
                this.Act = 2;
            }
            else if (areaId.StartsWith("G3", StringComparison.Ordinal))
            {
                this.Act = 3;
            }
            else if (areaId.StartsWith("G4", StringComparison.Ordinal))
            {
                this.Act = 4;
            }

            var island = IslandTable.Match(areaId);
            this.EnsureOwner();
            if (island != null && !this.CurrentIslands.Contains(island.Id))
            {
                this.CurrentIslands.Add(island.Id);
                this.Dirty = true;
            }
        }
    }
}
