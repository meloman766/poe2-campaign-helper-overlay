// <copyright file="OverlayApp.Settings.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace CampaignHelperOverlay
{
    using System;
    using System.Numerics;
    using ImGuiNET;

    /// <summary>Settings window and the chat-command helper.</summary>
    public sealed partial class OverlayApp
    {
        private bool showSettings;

        /// <summary>Opens or closes the settings window (tray menu / Ctrl+Alt+S).</summary>
        public void ToggleSettings() => this.showSettings = !this.showSettings;

        /// <summary>Asks the game for the death total: opens the chat and sends /deaths.</summary>
        public void RequestDeaths()
        {
            this.chatCommand = "/deaths";
            this.chatAt = Now() + 1.0d;
            this.log.Info("deaths: /deaths requested");
        }

        private void TickChat()
        {
            if (this.chatAt <= 0d || string.IsNullOrEmpty(this.chatCommand) || Now() < this.chatAt)
            {
                return;
            }

            var command = this.chatCommand;
            this.chatAt = 0d;
            this.chatCommand = string.Empty;

            KeyboardInput.FocusWindow(FindGameWindow());
            KeyboardInput.SendEnter();
            KeyboardInput.TypeText(command);
            KeyboardInput.SendEnter();
            this.log.Info($"chat: sent '{command}'");
        }

        private void DrawSettingsWindow()
        {
            var v = this.settings.Vendor;
            var style = ImGui.GetStyle();
            var display = ImGui.GetIO().DisplaySize;

            ImGui.SetNextWindowPos(new Vector2(display.X * 0.5f - 220f, display.Y * 0.2f), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSize(new Vector2(440f, 560f), ImGuiCond.FirstUseEver);

            if (!ImGui.Begin("Настройки###campaignhelperoverlay_settings", ref this.showSettings))
            {
                ImGui.End();
                return;
            }

            var built = RegexBuilder.BuildDetailed(v);
            var limit = RegexBuilder.LimitFor(v);

            ImGui.TextDisabled("Строка поиска собирается из галочек ниже.");
            ImGui.Text($"Результат ({built.Regex.Length}/{limit}, {(v.OrMode ? "ИЛИ" : "И")}):");
            ImGui.SameLine();
            ImGui.PushStyleColor(ImGuiCol.Text, built.Regex.Length == 0 ? new Vector4(1f, 0.42f, 0.38f, 1f) : new Vector4(0.55f, 0.95f, 0.55f, 1f));
            ImGui.TextWrapped(built.Regex.Length == 0 ? "(пусто)" : built.Regex);
            ImGui.PopStyleColor();

            if (built.Dropped.Count > 0)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.42f, 0.38f, 1f));
                ImGui.TextWrapped($"не влезло в {limit}: {string.Join(", ", built.Dropped)}");
                ImGui.PopStyleColor();
            }

            if (ImGui.Button("Обновить смерти (/deaths)"))
            {
                this.RequestDeaths();
            }

            ImGui.SameLine();
            ImGui.TextDisabled($"чар: {(string.IsNullOrEmpty(this.state.Character) ? "?" : this.state.Character)}");

            ImGui.Separator();

            ImGui.Checkbox("Показывать кнопку regex", ref this.settings.ShowButton);
            ImGui.SameLine();
            ImGui.Checkbox("в строке: бонус", ref this.settings.ShowBonusText);
            ImGui.SameLine();
            ImGui.Checkbox("локация", ref this.settings.ShowZone);
            ImGui.SameLine();
            ImGui.Checkbox("босс", ref this.settings.ShowBoss);

            ImGui.SetNextItemWidth(120f);
            ImGui.SliderFloat("Шрифт", ref this.settings.FontScale, 0.6f, 1.2f, "%.2f");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(120f);
            ImGui.DragInt("FPS", ref this.settings.Fps, 2f, 10, 144);

            ImGui.SetNextItemWidth(300f);
            ImGui.InputText("Client.txt (пусто = авто)", ref this.settings.LogPath, 260);
            ImGui.InputText("Имя персонажа (пусто = из лога)", ref this.settings.CharacterOverride, 64);
            if (ImGui.IsItemDeactivatedAfterEdit())
            {
                this.state.ForceCharacter(this.settings.CharacterOverride);
            }

            ImGui.Checkbox("ИЛИ вместо И", ref v.OrMode);
            ImGui.SameLine();
            ImGui.TextDisabled(v.OrMode ? "(любой из терминов)" : "(все термины сразу)");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(120f);
            ImGui.DragInt("Лимит символов", ref v.MaxLength, 5f, RegexBuilder.LegacyMaxLength, RegexBuilder.DefaultMaxLength);

            ImGui.Separator();

            if (ImGui.CollapsingHeader("Редкость, качество, сокеты"))
            {
                ImGui.Checkbox("Rare", ref v.Rare);
                ImGui.SameLine();
                ImGui.Checkbox("Magic", ref v.Magic);
                ImGui.SameLine();
                ImGui.Checkbox("Normal", ref v.Normal);
                ImGui.Checkbox("Quality (y: +)", ref v.Quality);
                ImGui.SameLine();
                ImGui.Checkbox("Sockets (ts: S)", ref v.Sockets);
            }

            if (ImGui.CollapsingHeader("Классы предметов"))
            {
                ImGui.Checkbox("Sceptres", ref v.ClassSceptres);
                ImGui.SameLine();
                ImGui.Checkbox("Foci", ref v.ClassFoci);
                ImGui.SameLine();
                ImGui.Checkbox("Helmets", ref v.ClassHelmets);
                ImGui.SameLine();
                ImGui.Checkbox("Body", ref v.ClassBodyArmours);
                ImGui.Checkbox("Gloves", ref v.ClassGloves);
                ImGui.SameLine();
                ImGui.Checkbox("Boots", ref v.ClassBoots);
                ImGui.SameLine();
                ImGui.Checkbox("Shields", ref v.ClassShields);
                ImGui.SameLine();
                ImGui.Checkbox("Bucklers", ref v.ClassBucklers);
                ImGui.Checkbox("Amulets", ref v.ClassAmulets);
                ImGui.SameLine();
                ImGui.Checkbox("Rings", ref v.ClassRings);
                ImGui.SameLine();
                ImGui.Checkbox("Belts", ref v.ClassBelts);
                ImGui.SameLine();
                ImGui.Checkbox("Quivers", ref v.ClassQuivers);
                ImGui.Checkbox("Wands", ref v.ClassWands);
                ImGui.SameLine();
                ImGui.Checkbox("Daggers", ref v.ClassDaggers);
                ImGui.SameLine();
                ImGui.Checkbox("1H Maces", ref v.ClassOneHandMaces);
                ImGui.SameLine();
                ImGui.Checkbox("2H Maces", ref v.ClassTwoHandMaces);
                ImGui.Checkbox("Bows", ref v.ClassBows);
                ImGui.SameLine();
                ImGui.Checkbox("Staves", ref v.ClassStaves);
                ImGui.SameLine();
                ImGui.Checkbox("Quarterstaves", ref v.ClassQuarterstaves);
                ImGui.SameLine();
                ImGui.Checkbox("Spears", ref v.ClassSpears);
                ImGui.Checkbox("Crossbows", ref v.ClassCrossbows);
                ImGui.SameLine();
                ImGui.Checkbox("Talismans", ref v.ClassTalismans);
            }

            if (ImGui.CollapsingHeader("Модификаторы"))
            {
                ImGui.Checkbox("+ ко всем скиллам", ref v.SkillLevel);
                ImGui.Checkbox("+ minion skills", ref v.SkillLevelMinion);
                ImGui.SameLine();
                ImGui.Checkbox("+ spell skills", ref v.SkillLevelSpell);
                ImGui.Checkbox("+ melee skills", ref v.SkillLevelMelee);
                ImGui.SameLine();
                ImGui.Checkbox("+ projectile skills", ref v.SkillLevelProjectile);
                ImGui.Checkbox("+ fire spell", ref v.SkillLevelFire);
                ImGui.SameLine();
                ImGui.Checkbox("+ cold spell", ref v.SkillLevelCold);
                ImGui.SameLine();
                ImGui.Checkbox("+ lightning spell", ref v.SkillLevelLightning);
                ImGui.SameLine();
                ImGui.Checkbox("+ physical spell", ref v.SkillLevelPhysical);
                ImGui.Checkbox("+ chaos spell", ref v.SkillLevelChaos);

                ImGui.Separator();
                ImGui.Checkbox("Spirit (любой)", ref v.SpiritAny);
                ImGui.SameLine();
                ImGui.SetNextItemWidth(140f);
                ImGui.DragInt("Spirit min (0 = выкл)", ref v.SpiritMin, 10f, 0, 500);
                ImGui.Checkbox("Item rarity", ref v.Rarity);
                ImGui.SameLine();
                ImGui.Checkbox("Max life", ref v.MaxLife);
                ImGui.SameLine();
                ImGui.Checkbox("Max mana", ref v.MaxMana);
                ImGui.Checkbox("Attack speed", ref v.AttackSpeed);
                ImGui.SameLine();
                ImGui.Checkbox("Cast speed", ref v.CastSpeed);

                ImGui.Separator();
                ImGui.Checkbox("Physical damage", ref v.PhysicalDamage);
                ImGui.SameLine();
                ImGui.Checkbox("Spell damage", ref v.SpellDamage);
                ImGui.Checkbox("Elemental damage (any)", ref v.ElementalDamage);
                ImGui.SameLine();
                ImGui.Checkbox("Fire dmg", ref v.FireDamage);
                ImGui.SameLine();
                ImGui.Checkbox("Cold dmg", ref v.ColdDamage);
                ImGui.SameLine();
                ImGui.Checkbox("Lightning dmg", ref v.LightningDamage);
                ImGui.SameLine();
                ImGui.Checkbox("Chaos dmg", ref v.ChaosDamage);

                ImGui.Separator();
                ImGui.Checkbox("Сила", ref v.Strength);
                ImGui.SameLine();
                ImGui.Checkbox("Ловкость", ref v.Dexterity);
                ImGui.SameLine();
                ImGui.Checkbox("Интеллект", ref v.Intelligence);
            }

            if (ImGui.CollapsingHeader("Резисты и скорость бега"))
            {
                ImGui.Checkbox("Fire res", ref v.ResFire);
                ImGui.SameLine();
                ImGui.Checkbox("Cold res", ref v.ResCold);
                ImGui.SameLine();
                ImGui.Checkbox("Lightning res", ref v.ResLightning);
                ImGui.SameLine();
                ImGui.Checkbox("Chaos res", ref v.ResChaos);

                ImGui.Separator();
                ImGui.Checkbox("MS 30", ref v.Move30);
                ImGui.SameLine();
                ImGui.Checkbox("MS 25", ref v.Move25);
                ImGui.SameLine();
                ImGui.Checkbox("MS 20", ref v.Move20);
                ImGui.SameLine();
                ImGui.Checkbox("MS 15", ref v.Move15);
                ImGui.SameLine();
                ImGui.Checkbox("MS 10", ref v.Move10);
            }

            if (ImGui.CollapsingHeader("Уровни"))
            {
                ImGui.SetNextItemWidth(100f);
                ImGui.DragInt("Item level min", ref v.ItemLevelMin, 1f, 0, 99);
                ImGui.SameLine();
                ImGui.SetNextItemWidth(80f);
                ImGui.DragInt("max", ref v.ItemLevelMax, 1f, 0, 99);
                ImGui.SetNextItemWidth(100f);
                ImGui.DragInt("Required level min", ref v.CharacterLevelMin, 1f, 0, 99);
                ImGui.SameLine();
                ImGui.SetNextItemWidth(80f);
                ImGui.DragInt("max##clvl", ref v.CharacterLevelMax, 1f, 0, 99);
            }

            if (ImGui.CollapsingHeader("Прочее"))
            {
                ImGui.InputText("Свой текст", ref v.CustomText, 120);
            }

            ImGui.Separator();
            if (ImGui.Button("Сохранить"))
            {
                this.SaveSettings();
            }

            ImGui.SameLine();
            if (ImGui.Button("Закрыть"))
            {
                this.showSettings = false;
            }

            ImGui.SameLine();
            ImGui.TextDisabled(style.WindowPadding.Y > 0 ? "изменения применяются сразу" : string.Empty);

            ImGui.End();
        }
    }
}
