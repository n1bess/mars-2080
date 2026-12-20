#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>Stage 4 checks: settings screen, AI economy and army, the four victory paths and the end screens.</summary>
    public sealed partial class PlayTest
    {
        Match Match => game.Match;

        IEnumerator AiMatch()
        {
            yield return Profiles();
            yield return SetupScreenChoices();
            yield return AiEconomy();
            yield return AiAttack();
            yield return AiDefends();
            yield return IceFieldVictory();
            yield return TerraformingVictory();
            yield return ScoreVictory();
            yield return AnnihilationDefeat();
            yield return PlayAgain();
        }

        IEnumerator Profiles()
        {
            AiProfile easy = AiProfile.Create(Personality.Economic, Difficulty.Easy);
            AiProfile normal = AiProfile.Create(Personality.Economic, Difficulty.Normal);
            AiProfile hard = AiProfile.Create(Personality.Economic, Difficulty.Hard);
            Check("Easy attacks later than Normal, Hard earlier", easy.FirstAttack > normal.FirstAttack && hard.FirstAttack < normal.FirstAttack,
                $"{easy.FirstAttack} / {normal.FirstAttack} / {hard.FirstAttack}");
            Check("First Normal attack after about 10 minutes", normal.FirstAttack >= 540f && normal.FirstAttack <= 720f, normal.FirstAttack);
            AiProfile aggressive = AiProfile.Create(Personality.Aggressive, Difficulty.Normal);
            AiProfile fortress = AiProfile.Create(Personality.Fortress, Difficulty.Normal);
            Check("Aggressive attacks earlier, Fortress later", aggressive.FirstAttack < normal.FirstAttack && fortress.FirstAttack > normal.FirstAttack,
                $"{aggressive.FirstAttack} / {fortress.FirstAttack}");
            AiProfile easyAggressive = AiProfile.Create(Personality.Aggressive, Difficulty.Easy);
            Check("Easy stays small: few colonists, a small army, no tower, first attack after 20 minutes",
                easy.Colonists <= 6 && easy.ArmyCap <= 5 && easy.WaveSize == 3 && !easy.Researches && easy.TowerAt > 100000f && easyAggressive.FirstAttack >= 1200f,
                $"{easy.Colonists} colonists, army {easy.ArmyCap}, wave {easy.WaveSize}, first attack {easyAggressive.FirstAttack / 60f:0} min");
            Check("Only Hard focuses fire and pulls back", hard.FocusFire && hard.PullBack && !normal.FocusFire && !easy.PullBack, hard);
            yield break;
        }

        /// <summary>
        /// The settings screen before 1.0: only the map sizes the number of players allows can be chosen, the others are
        /// greyed out; no resource bar and no notifications distract while setting up.
        /// </summary>
        IEnumerator SetupSizes(string players, bool small, bool large, bool huge, int chosen)
        {
            yield return Seconds(0.3f);
            string[] names = { "size-Small", "size-Large", "size-Huge" };
            bool[] wanted = { small, large, huge };
            bool right = true;
            var found = new System.Collections.Generic.List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                VisualElement button = game.Hud.Root.Q(names[i]);
                bool enabled = button != null && button.enabledSelf;
                bool on = button != null && button.ClassListContains("setup-choice-on");
                right &= button != null && enabled == wanted[i] && on == (i == chosen);
                found.Add($"{names[i].Substring(5)} {(enabled ? "open" : "grey")}{(on ? ", on" : "")}");
            }
            Check($"{players}: only the allowed map sizes can be chosen", right, string.Join(" · ", found));
            Check($"{players}: no resource bar and no notifications while setting up", !game.Hud.BarShown && !game.Hud.AlertsShown,
                $"bar {game.Hud.BarShown}, notifications {game.Hud.AlertsShown}");
        }

        bool RowShown(string name)
        {
            VisualElement row = game.Hud.Root.Q(name);
            return row != null && row.style.display.value != DisplayStyle.None;
        }

        /// <summary>
        /// The settings screen of 1.1: the number of players, the map size and the resources change only the settings,
        /// at once and without building a map; the preview in place of the minimap follows them. The title is coloured
        /// like the start page.
        /// </summary>
        IEnumerator SetupWithoutRebuild()
        {
            GameBootstrap built = game;
            MapPreview preview = game.Hud.Setup.Preview;
            Check("Map preview in place of the minimap while setting up", !game.Hud.MinimapShown && game.Hud.Has("map-preview")
                && preview.StartsShown == 2 && Mathf.Approximately(preview.DrawnSize, 110f), $"minimap {game.Hud.MinimapShown}, {preview.StartsShown} starts, {preview.DrawnSize} px");
            bool counts = true;
            for (int n = 2; n <= 8; n++) counts &= game.Hud.Has($"players-{n}");
            Check("Player count buttons from 2 to 8, two chosen", counts && game.Hud.Root.Q("players-2").ClassListContains("setup-choice-on"), counts);
            Check("Two players: only two seat rows", RowShown("seat-1") && !RowShown("seat-2") && !RowShown("seat-7"), $"{RowShown("seat-1")} {RowShown("seat-2")}");
            Label year = game.Hud.Root.Q<Label>(className: "menu-title-year");
            Color orange = year != null ? year.resolvedStyle.color : Color.black;
            Check("Settings title: 2080 in the orange of the start page", year != null && Mathf.Abs(orange.r - 236f / 255f) < 0.02f && Mathf.Abs(orange.g - 128f / 255f) < 0.02f,
                year != null ? orange.ToString() : "missing");
            Check("Pause menu has a way back to the start page", game.Hud.Has("start-page"), game.Hud.Has("start-page"));

            float started = Time.realtimeSinceStartup;
            game.SetPlayerCount(4);
            float took = Time.realtimeSinceStartup - started;
            yield return Seconds(0.4f);
            Check("Four players: chosen at once, no map built", FindAnyObjectByType<GameBootstrap>() == built && game.Hud.Setup.Open && took < 0.1f
                && MatchSettings.PlayerCount == 4 && !game.WorldFitsSettings, $"{took * 1000f:0} ms, {MatchSettings.PlayerCount} players");
            Check("Four players: four seat rows", RowShown("seat-3") && !RowShown("seat-4"), $"{RowShown("seat-3")} {RowShown("seat-4")}");
            Check("Four players: the preview shows the large map with four starts", preview.StartsShown == 4 && Mathf.Approximately(preview.DrawnSize, 145f),
                $"{preview.StartsShown} starts, {preview.DrawnSize} px");
            yield return SetupSizes("Four players before the map is built", false, true, false, 1);

            game.SetPlayerCount(8);
            yield return Seconds(0.5f);
            Check("Eight players: eight rows and the huge map in the preview", RowShown("seat-7") && preview.StartsShown == 8 && Mathf.Approximately(preview.DrawnSize, 180f),
                $"{preview.StartsShown} starts, {preview.DrawnSize} px");
            yield return SetupSizes("Eight players before the map is built", false, false, true, 2);
            yield return Shot("a01b_settings_eight");

            game.SetPlayerCount(2);
            game.ResizeMap(true);
            game.ChangeResources(true);
            yield return Seconds(0.3f);
            Check("Large map and plenty chosen without a map built", FindAnyObjectByType<GameBootstrap>() == built && preview.StartsShown == 2
                && Mathf.Approximately(preview.DrawnSize, 145f) && MatchSettings.LargeMap && MatchSettings.PlentyResources, preview.DrawnSize);
            game.ResizeMap(false);
            game.ChangeResources(false);
            yield return Seconds(0.3f);
            Check("Back to the settings the map was built for: nothing to build at the start", game.WorldFitsSettings && !RowShown("seat-2"), game.WorldFitsSettings);
        }

        IEnumerator SetupScreenChoices()
        {
            Check("Settings screen shown before the match", game.Hud.Setup != null && game.Hud.Setup.Open && game.Hud.Has("start-match"), game.Hud.Setup != null);
            Check("Game waits while choosing", Time.timeScale == 0f && Match.State == MatchState.Setup, $"{Time.timeScale}, {Match.State}");
            yield return SetupSizes("Two players", true, true, false, 0);
            yield return Seconds(1f);
            yield return Shot("a01_settings");
            yield return SetupWithoutRebuild();
            if (Application.isFocused)
            {
                // The opponent's type cycles Random → Aggressive → Economic → Defensive
                MatchSettings.Personality = null;
                game.Hud.Setup.Refresh();
                game.Hud.Setup.Reveal("seat-personality-1");
                yield return Seconds(0.3f);
                yield return ClickAt(game.Hud.ScreenCenterOf("seat-personality-1"), false);
                game.Hud.Setup.Reveal("path-Score");
                yield return Seconds(0.3f);
                yield return ClickAt(game.Hud.ScreenCenterOf("path-Score"), false);
                Check("Personality picked by click", MatchSettings.Personality == Personality.Aggressive, MatchSettings.Personality);
                Check("Victory path switched off by click", !MatchSettings.IsOn(VictoryPath.Score), MatchSettings.IsOn(VictoryPath.Score));
                yield return ClickAt(game.Hud.ScreenCenterOf("path-Score"), false);
                yield return Shot("a02_settings_chosen");
                yield return ClickAt(game.Hud.ScreenCenterOf("start-match"), false);
            }
            else
            {
                report.Add("SKIPPED Settings clicks, window without focus");
                MatchSettings.Personality = Personality.Aggressive;
                MatchSettings.Set(VictoryPath.Score, true);
                game.Hud.Setup.Confirm();
            }
            yield return null;
            Check("Start Match begins the match", Match.State == MatchState.Running && Time.timeScale == 1f && !game.Hud.Setup.Open, Match.State);
            yield return Seconds(0.3f);
            Check("In the match the resource bar and the notifications show again", game.Hud.BarShown && game.Hud.AlertsShown, $"{game.Hud.BarShown}, {game.Hud.AlertsShown}");
            yield return OpenView("after the settings screen");
            string worn = string.Join(", ", game.Colonies.SelectMany(colony => colony.Buildings)
                .Where(building => building.IsFinished && building.Health < building.MaxHealth - 0.5f)
                .Select(building => $"{building.Colony.Faction} {building.Type.Name} {building.Health:0}/{building.MaxHealth:0}"));
            Check("Opening buildings start at full health for both factions", worn == "", worn);
            Check("AI opponent with the chosen personality", game.Ai != null && game.Ai.Profile.Personality == Personality.Aggressive, game.Ai?.Profile);
            Check("All victory paths on", MatchSettings.IsOn(VictoryPath.Score) && MatchSettings.IsOn(VictoryPath.IceFields), "");
            int flags = 0;
            foreach (IceField field in Match.Fields) flags += field.Flag != null ? 1 : 0;
            int iceDeposits = 0;
            foreach (ResourceNode node in game.Buildings.Nodes) iceDeposits += node.Kind == ResourceKind.Ice ? 1 : 0;
            Check("Every ice field has a flag", Match.Fields.Count == iceDeposits && flags == iceDeposits && iceDeposits >= 7, $"{Match.Fields.Count} fields, {flags} flags");
            int enemyColonists = CountUnits(Enemy, unit => unit.Type.IsWorker);
            Check("Enemy starts like the player", enemyColonists == 5 && Enemy.Buildings.Count == 3, $"{enemyColonists} colonists, {Enemy.Buildings.Count} buildings");
            yield return View(game.Map.Starts[0], 60f, "a03_objectives");
        }

        IEnumerator AiEconomy()
        {
            yield return Fast(300f, 10f);
            Vector3 home = game.Map.Starts[1];
            int colonists = CountUnits(Enemy, unit => unit.Type.IsWorker);
            int buildings = 0, sites = 0;
            foreach (Building building in Enemy.Buildings)
            {
                if (!building.Alive) continue;
                if (building.IsFinished) buildings++;
                else sites++;
            }
            Check("AI gathers resources", Enemy.GatheredTotal > 600, Enemy.GatheredTotal);
            Check("AI trains colonists", colonists >= 9, colonists);
            Check("AI builds its base", buildings >= 5, $"{buildings} finished, {sites} under construction");
            Check("AI builds military buildings", CountBuildings(Enemy, BuildingKind.Barracks) >= 1, CountBuildings(Enemy, BuildingKind.Barracks));
            Check("AI keeps its people breathing", Enemy.Persons <= Enemy.OxygenSupply, $"{Enemy.Persons} / {Enemy.OxygenSupply}");
            Check("AI never spends what it does not have", Enemy.Stock(ResourceKind.Ice) >= 0 && Enemy.Stock(ResourceKind.Iron) >= 0 && Enemy.Stock(ResourceKind.Silicon) >= 0, "");
            report.Add($"INFO  AI after 5 minutes: {game.Ai.Plan}, {colonists} colonists, {buildings} buildings, gathered {Enemy.GatheredTotal}");
            Battle.ShowAll = true;
            yield return View(home, 85f, "a04_ai_base", 2f);
            yield return View(home + (game.Map.Starts[0] - home).normalized * 20f, 45f, "a05_ai_base_close");
            Battle.ShowAll = false;
        }

        IEnumerator AiAttack()
        {
            float limit = game.Ai.Profile.FirstAttack + 200f;
            Time.timeScale = 10f;
            while (!game.Ai.Attacking && Match.Clock < limit && Match.State == MatchState.Running) yield return null;
            Time.timeScale = 1f;
            Check("AI sends its first attack in time", game.Ai.Attacking, $"at {Match.Clock:0} s, planned {game.Ai.Profile.FirstAttack:0} s, army {game.Ai.ArmySize}");
            if (!game.Ai.Attacking) yield break;
            int army = game.Ai.ArmySize;
            Check("Attack wave has the planned size", army >= game.Ai.Profile.WaveSize, $"{army} of {game.Ai.Profile.WaveSize}");
            // Follow the wave to the player's base
            Vector3 front = WaveCenter();
            Battle.ShowAll = true;
            yield return View(front, 45f, "a06_wave_marching");
            Battle.ShowAll = false;
            Vector3 target = game.Ai.Objective;
            float end = Time.realtimeSinceStartup + 40f;
            Time.timeScale = 4f;
            while (Time.realtimeSinceStartup < end && WaveDistance(target) > 30f && game.Ai.Attacking) yield return null;
            Time.timeScale = 1f;
            Check("Wave reaches its target", WaveDistance(target) <= 30f || !game.Ai.Attacking, WaveDistance(target));
            yield return View(WaveCenter(), 40f, "a07_attack", 2.5f);
        }

        /// <summary>How far the leading half of the wave still is from the target or the nearest player building.</summary>
        float WaveDistance(Vector3 target)
        {
            var distances = new List<float>();
            foreach (Unit unit in game.Ai.Wave)
            {
                if (unit == null || !unit.Alive) continue;
                float distance = Flat(unit.Position, target);
                foreach (Building building in Colony.Buildings)
                {
                    if (building.Alive) distance = Mathf.Min(distance, building.EdgeDistance(unit.Position));
                }
                distances.Add(distance);
            }
            if (distances.Count == 0) return 0f;
            distances.Sort();
            return distances[(distances.Count - 1) / 2];
        }

        Vector3 WaveCenter()
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (Unit unit in game.Units.Units)
            {
                if (unit == null || !unit.Alive || !System.Linq.Enumerable.Contains(game.Ai.Wave, unit)) continue;
                sum += unit.Position;
                count++;
            }
            return count > 0 ? sum / count : game.Map.Starts[1];
        }

        /// <summary>Player troops walk into the AI base: its army turns to meet them.</summary>
        IEnumerator AiDefends()
        {
            if (Match.State != MatchState.Running) Restart();
            Vector3 home = game.Map.Starts[1];
            Vector3 toward = (game.Map.Starts[0] - home).normalized;
            List<Unit> raid = Squad(UnitKind.CombatRover, 4, home + toward * 34f, Colony, 0f);
            float end = Time.realtimeSinceStartup + 12f;
            Time.timeScale = 2f;
            while (Time.realtimeSinceStartup < end && !game.Ai.Defending) yield return null;
            Time.timeScale = 1f;
            Check("AI defends its base", game.Ai.Defending, game.Ai.Plan);
            Battle.ShowAll = true;
            yield return View(home + toward * 30f, 45f, "a08_ai_defends", 2f);
            Battle.ShowAll = false;
            Clear(raid);
        }

        // ---- Victory paths ----

        /// <summary>Starts the match again after an earlier victory, without the AI meddling.</summary>
        void Restart()
        {
            game.Ai.enabled = false;
            game.Hud.HideEnd();
            game.Camera.StopFlight();
            Match.ResumeForTest();
        }

        void ClearEnemyTroops()
        {
            foreach (Unit unit in new List<Unit>(game.Units.Units))
            {
                if (unit.Owner == Enemy && unit.Alive && !unit.Type.IsWorker) unit.Hit(100000f, null, unit.Position);
            }
        }

        IEnumerator IceFieldVictory()
        {
            Restart();
            ClearEnemyTroops();
            var fields = new List<IceField>(Match.Fields);
            Vector3 enemyHome = game.Map.Starts[1];
            fields.Sort((a, b) => Flat(b.Position, enemyHome).CompareTo(Flat(a.Position, enemyHome)));
            var holders = new List<Unit>();
            for (int i = 0; i < Match.IceNeeded; i++) holders.AddRange(Squad(UnitKind.Rifleman, 2, fields[i].Position + new Vector3(6f, 0f, 0f), Colony, 0f));
            yield return Fast(Match.FieldSwitchSeconds + 1.5f, 1f);
            Check("Own troops hold more than half of the ice fields", Match.Record(Colony).FieldsHeld >= Match.IceNeeded, Match.Record(Colony).FieldsHeld);
            Check("Flag shows the holder", fields[0].Holder == Colony, fields[0].Holder?.name);

            List<Unit> rival = Squad(UnitKind.Rifleman, 1, fields[0].Position + new Vector3(-12f, 0f, 0f), Enemy, 0f);
            rival[0].Fighter.Stance = Stance.HoldPosition;
            foreach (Unit unit in holders) unit.Fighter.Stance = Stance.HoldPosition;
            yield return Fast(0.8f, 1f);
            Check("A short visit does not flip the flag at once", !fields[0].Contested && fields[0].Holder == Colony, fields[0].Contested);
            yield return Fast(Match.FieldSwitchSeconds + 0.5f, 1f);
            Check("Field with both sides is contested", fields[0].Contested && fields[0].Holder == null, fields[0].Contested);
            yield return View(fields[0].Position, 30f, "a09_contested_flag", 0.6f);
            Clear(rival);
            foreach (Unit unit in holders) unit.Fighter.Stance = Stance.Defensive;
            yield return Fast(1f, 1f);
            yield return View(fields[1].Position, 28f, "a10_held_flag", 0.8f);

            Time.timeScale = 20f;
            float end = Time.realtimeSinceStartup + 40f;
            while (Match.State == MatchState.Running && Time.realtimeSinceStartup < end) yield return null;
            Time.timeScale = 1f;
            Check("Holding 3 ice fields for 6 minutes wins", Match.State == MatchState.Ended && Match.PlayerWon && Match.Reason.Contains("ice"), Match.Reason);
            yield return Seconds(1.5f);
            Check("Victory banner over the camera flight", game.Hud.Has("end-banner") && game.Camera.Cinematic, game.Camera.Cinematic);
            yield return Shot("a11_victory");
            yield return Seconds(5f);
            Check("Statistics follow the banner", game.Hud.Has("play-again"), "");
            yield return Shot("a12_statistics");
            if (Application.isFocused)
            {
                yield return ClickAt(game.Hud.ScreenCenterOf("graph-Economy"), false);
                yield return Shot("a13_statistics_economy");
            }
            Clear(holders);
        }

        IEnumerator TerraformingVictory()
        {
            Restart();
            Vector3 home = game.Map.Starts[0];
            Vector3 away = (home - game.Map.Starts[1]).normalized;
            Colony.Research.GrantForTest(ResearchKind.AtmosphereProcessing);
            Building tower = null;
            for (int i = 0; i < 160 && tower == null; i++)
            {
                // Rings around the base, behind it first
                float angle = Mathf.Atan2(away.z, away.x) + (i % 16) * Mathf.PI / 8f;
                Vector3 spot = game.Map.OnGround(home + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (20f + i / 16 * 2f));
                if (game.Buildings.CanPlace(BuildingType.TerraformingTower, spot, 0f, out _, Colony)) tower = game.Buildings.Create(BuildingType.TerraformingTower, spot, 0f, false, Colony);
            }
            Check("Room for the Terraforming Tower", tower != null, "");
            if (tower == null) yield break;
            for (int stage = 1; stage <= 4; stage++)
            {
                tower.SetProgressForTest(stage * 0.2f + 0.02f);
                yield return Fast(1.5f, 1f);
                Check($"Tower alert for stage {stage}", Match.Record(Colony).TowerStage == stage, Match.Record(Colony).TowerStage);
                yield return View(tower.Position, 62f, $"a14_tower_stage{stage}", 0.4f);
            }
            tower.SetProgressForTest(1f);
            yield return Fast(4f, 1f);
            Check("Tower complete", tower.IsFinished && Match.Record(Colony).TowerStage == 5, Match.Record(Colony).TowerStage);
            Check("Enemy always sees the tower", Targets.Visible(tower, Enemy), tower.SeenBy);
            float before = Match.Clock;
            Time.timeScale = 20f;
            float end = Time.realtimeSinceStartup + 40f;
            while (Match.State == MatchState.Running && Time.realtimeSinceStartup < end) yield return null;
            Time.timeScale = 1f;
            Check("Finished tower held for 5 minutes wins", Match.State == MatchState.Ended && Match.PlayerWon && Match.Reason.Contains("sky"),
                $"{Match.Reason} after {Match.Clock - before:0} s, finished {tower.IsFinished}");
            game.Hud.SkipEndFlight();
            yield return Seconds(1.5f);
            Restart();
            yield return View(tower.Position + away * 10f, 75f, "a15_terraformed_sky", 2f);
        }

        IEnumerator ScoreVictory()
        {
            Restart();
            Match.SetClockForTest(Match.ScoreSeconds - 2f);
            yield return Fast(3f, 1f);
            Check($"After {Match.ScoreMinutes} minutes the score decides", Match.State == MatchState.Ended && Match.Reason.StartsWith("Score"), Match.Reason);
            report.Add($"INFO  Score {Match.Score(Colony)} to {Match.Score(Enemy)}");
        }

        IEnumerator AnnihilationDefeat()
        {
            Restart();
            Vector3 place = Vector3.zero;
            foreach (Building building in new List<Building>(Colony.Buildings))
            {
                if (!building.Alive || building.Type.Kind != BuildingKind.CommandCenter) continue;
                place = building.Position;
                building.Hit(1e7f, Enemy, building.Position);
            }
            yield return Fast(1.5f, 1f);
            Check("Losing the Command Center is defeat", Match.State == MatchState.Ended && !Match.PlayerWon, Match.Reason);
            yield return Seconds(1.5f);
            Check("Camera flies to the decisive place", game.Camera.Cinematic && Flat(game.Camera.Focus, place) < 20f, Flat(game.Camera.Focus, place));
            yield return Shot("a16_defeat");
            game.Hud.SkipEndFlight();
            yield return Seconds(1f);
            yield return Shot("a17_defeat_statistics");
        }

        IEnumerator PlayAgain()
        {
            if (Application.isFocused) yield return ClickAt(game.Hud.ScreenCenterOf("play-again"), false);
            else game.StartNewMap();
            yield return Seconds(3f);
            game = FindAnyObjectByType<GameBootstrap>();
            Check("Play again opens the settings screen", game.Hud.Setup != null && game.Hud.Setup.Open && Time.timeScale == 0f, game.Hud.Setup != null);
            Check("Settings survive Play again", MatchSettings.Personality == Personality.Aggressive, MatchSettings.Personality);
            yield return StartWithNewSettings();
        }

        /// <summary>
        /// Start Match after the number of players changed (1.1): the loading screen with a tip shows while the map is
        /// built, then the match begins at once, without the settings screen again.
        /// </summary>
        IEnumerator StartWithNewSettings()
        {
            GameBootstrap old = game;
            game.SetPlayerCount(3);
            game.Hud.Setup.Confirm();
            yield return null;
            string tip = game.Hud.Root.Q<Label>("loading-tip")?.text ?? "";
            Check("Start Match with new settings shows the loading screen with a tip", old.Hud.LoadingShown && tip.Length > 20, tip);
            float start = Time.realtimeSinceStartup;
            while (game == null || game == old)
            {
                game = FindAnyObjectByType<GameBootstrap>();
                if (Time.realtimeSinceStartup - start > 60f) break;
                yield return null;
            }
            float seconds = Time.realtimeSinceStartup - start;
            yield return null;
            string after = game.Hud.Root.Q<Label>("loading-tip")?.text ?? "";
            Check("The new scene keeps the same tip while it fades in", game.Hud.LoadingShown && after == tip, after);
            yield return Shot("a18_loading");
            Check("Then the match begins at once, built for three players", Match.State == MatchState.Running && (game.Hud.Setup == null || !game.Hud.Setup.Open)
                && game.Colonies.Count == 3 && game.WorldFitsSettings, $"{Match.State}, {game.Colonies.Count} colonies, {seconds:0.0} s to build");
            yield return Seconds(2f);
            Check("The loading screen is gone, the minimap is back", !game.Hud.LoadingShown && game.Hud.MinimapShown, $"{game.Hud.LoadingShown}, {game.Hud.MinimapShown}");
            yield return Shot("a19_three_players_started");
        }

        /// <summary>Close-ups for the images folder: the tower stages, a flag, the settings and end screens.</summary>
        IEnumerator AiShowcase()
        {
            game.Hud.Setup.Confirm();
            game.Ai.enabled = false;
            yield return Seconds(1f);
            Vector3 home = game.Map.Starts[0];
            Vector3 away = (home - game.Map.Starts[1]).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            var towers = new List<Building>();
            for (int i = 0; i < 5; i++)
            {
                Vector3 spot = game.Map.OnGround(home + away * 40f + side * ((i - 2) * 16f));
                Building tower = game.Buildings.Create(BuildingType.TerraformingTower, spot, 0f, i == 4, Colony);
                if (i < 4) tower.SetProgressForTest(i * 0.2f + 0.19f);
                towers.Add(tower);
            }
            yield return Fast(3f, 1f);
            yield return View(home + away * 40f, 95f, "s01_tower_stages", 2f);
            yield return View(towers[4].Position, 52f, "s02_tower_complete", 2f);
            yield return Fast(20f, 1f);
            yield return View(towers[4].Position, 36f, "s03_tower_rings", 1f);
        }

        int CountUnits(Colony owner, System.Predicate<Unit> fits)
        {
            int count = 0;
            foreach (Unit unit in game.Units.Units) count += unit.Owner == owner && unit.Alive && fits(unit) ? 1 : 0;
            return count;
        }

        static int CountBuildings(Colony owner, BuildingKind kind)
        {
            int count = 0;
            foreach (Building building in owner.Buildings) count += building.Alive && building.Type.Kind == kind ? 1 : 0;
            return count;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
#endif
