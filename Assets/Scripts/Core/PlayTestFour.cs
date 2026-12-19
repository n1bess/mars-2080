#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MarsGame
{
    /// <summary>
    /// Stage 9: four players on the corner map. You (Blue) and Green start as one team, Red and Yellow play alone.
    /// Checks the seats, the map, shared sight, no friendly fire, the Diplomacy window, saving, players who are
    /// out, and the shared victory.
    /// </summary>
    public sealed partial class PlayTest
    {
        /// <summary>The seats for -four, set before the first scene loads.</summary>
        static void SeatFour()
        {
            Seat[] seats = MatchSettings.Seats;
            seats[0].Team = 1;
            seats[1].Kind = SeatKind.Ai;
            seats[1].Team = 2;
            seats[2].Kind = SeatKind.Ai;
            seats[2].Team = 1;
            seats[3].Kind = SeatKind.Ai;
            seats[3].Team = 3;
            for (int i = 1; i < seats.Length; i++) seats[i].Difficulty = Difficulty.Normal;
        }

        Colony Seated(int seat) => game.Colonies.Count > seat ? game.Colonies[seat] : null;

        IEnumerator FourPlayers()
        {
            yield return FourSetup();
            yield return FourMap();
            yield return FourSightAndFire();
            yield return FourIceFields();
            yield return FourDiplomacy();
            yield return FourDefeatAndSave();
            yield return FourWatchAndWin();
        }

        IEnumerator FourSetup()
        {
            Check("Settings show four seats", game.Hud.Setup != null && game.Hud.Setup.Open && game.Hud.Has("seat-kind-3") && game.Hud.Has("seat-team-0"),
                game.Hud.Setup != null);
            yield return SetupSizes("Four players", false, true, false, 1);
            Check("Three or four players: the large map", MapData.Large && MapData.FourCorners, $"{MapData.Large}, {MapData.FourCorners}");
            yield return Seconds(1f);
            game.Hud.Setup.Reveal("seat-3");
            yield return Seconds(0.4f);
            yield return Shot("f01_settings");
            if (Application.isFocused)
            {
                yield return ClickAt(game.Hud.ScreenCenterOf("seat-difficulty-3"), false);
                Check("Difficulty of a seat set by click", MatchSettings.Seats[3].Difficulty == Difficulty.Hard, MatchSettings.Seats[3].Difficulty);
                yield return ClickAt(game.Hud.ScreenCenterOf("seat-difficulty-3"), false);
                yield return ClickAt(game.Hud.ScreenCenterOf("seat-difficulty-3"), false);
                yield return ClickAt(game.Hud.ScreenCenterOf("seat-difficulty-3"), false);
                game.Hud.Setup.Reveal("start-match");
                yield return ClickAt(game.Hud.ScreenCenterOf("start-match"), false);
            }
            else
            {
                report.Add("SKIPPED Seat clicks, window without focus");
                game.Hud.Setup.Confirm();
            }
            yield return Seconds(1f);
            Check("Start Match begins the four-player match", Match.State == MatchState.Running && !game.Hud.Setup.Open, Match.State);
        }

        IEnumerator FourMap()
        {
            Check("Four colonies, four starts", game.Colonies.Count == 4 && game.Map.Starts.Count == 4, $"{game.Colonies.Count}, {game.Map.Starts.Count}");
            Check("Three AI opponents", game.Ais.Count == 3, game.Ais.Count);
            var names = new List<string>();
            foreach (Colony colony in game.Colonies) names.Add(colony.Name);
            Check("Seat names Blue, AI Red, AI Green, AI Yellow", string.Join(",", names) == "Blue,AI Red,AI Green,AI Yellow", string.Join(",", names));
            Check("Seat colours differ", Seated(2).Color != Seated(3).Color && Seated(0).Color != Seated(1).Color, Seated(2).Color);

            // The starts sit in the four corners, each a quarter turn from the next
            float shortest = float.MaxValue, longest = 0f;
            for (int a = 0; a < 4; a++)
            {
                for (int b = a + 1; b < 4; b++)
                {
                    float distance = Flat(game.Map.Starts[a], game.Map.Starts[b]);
                    shortest = Mathf.Min(shortest, distance);
                    longest = Mathf.Max(longest, distance);
                }
            }
            Check("Starts in four corners", shortest > 150f && longest / shortest > 1.3f && longest / shortest < 1.5f, $"{shortest:0} .. {longest:0}");
            Check("Nine ice fields", Match.Fields.Count == 9, Match.Fields.Count);
            int homeIce = 0;
            foreach (Vector3 start in game.Map.Starts)
            {
                foreach (IceField field in Match.Fields)
                {
                    if (Flat(field.Position, start) < 45f) { homeIce++; break; }
                }
            }
            Check("An ice field at every base", homeIce == 4, homeIce);
            int iron = 0, silicon = 0;
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                if (node.Kind == ResourceKind.Iron) iron++;
                if (node.Kind == ResourceKind.Silicon) silicon++;
            }
            Check("Iron and silicon come in fours", iron % 4 == 0 && silicon % 4 == 0 && silicon > 0, $"{iron} iron, {silicon} silicon");
            // RC3 had no vents on many corner maps: the rocks left no room for all four copies (fixed in stage 10)
            Check("Steam vents in fours", game.Map.Vents.Count >= 4 && game.Map.Vents.Count % 4 == 0, game.Map.Vents.Count);
            bool connected = true;
            for (int i = 1; i < 4; i++) connected &= NavigationMap.AreConnected(game.Map.Starts[0], game.Map.Starts[i]);
            Check("Every base reaches every other", connected, connected);
            Check("Blue and Green allied by team, Red and Yellow hostile",
                Diplomacy.Allied(Colony, Seated(2)) && Diplomacy.Hostile(Colony, Seated(1)) && Diplomacy.Hostile(Colony, Seated(3)) && Diplomacy.Hostile(Seated(2), Seated(1)),
                "teams");
            game.Camera.JumpTo(game.Map.Starts[0]);
            game.Camera.SetZoom(120f);
            yield return Seconds(1.5f);
            yield return Shot("f02_start");
        }

        IEnumerator FourSightAndFire()
        {
            foreach (AiPlayer ai in game.Ais) ai.enabled = false;
            Colony green = Seated(2), red = Seated(1);
            // An ally's base shows like your own
            Building greenCenter = Center(green);
            Check("Allied buildings are seen", greenCenter != null && Targets.Visible(greenCenter, Colony) && greenCenter.Shown, greenCenter != null);
            // An enemy next to the ally's base is seen through the ally's eyes
            Vector3 greenHome = game.Map.Starts[green.Team];
            Vector3 toCentre = (-greenHome).normalized;
            List<Unit> scouts = Squad(UnitKind.Rifleman, 1, game.Map.OnGround(greenHome + toCentre * 22f), red, 0f);
            yield return Fast(1.2f, 1f);
            Check("Allies share their sight", Targets.Visible(scouts[0], Colony) && scouts[0].Shown, scouts[0].Shown);
            foreach (Unit unit in scouts) if (unit.Alive) unit.Hit(1e6f, null, unit.Position);

            // Own and allied riflemen side by side leave each other alone
            Vector3 field = game.Map.OnGround(Vector3.Lerp(game.Map.Starts[0], game.Map.Starts[green.Team], 0.5f) * 0.8f);
            List<Unit> blue = Squad(UnitKind.Rifleman, 3, field, Colony, 0f);
            List<Unit> allies = Squad(UnitKind.Rifleman, 3, field + new Vector3(0f, 0f, 6f), green, 180f);
            yield return Fast(4f, 1f);
            bool calm = true;
            foreach (Unit unit in blue) calm &= unit.Fighter.Target == null && unit.Health >= unit.MaxHealth;
            foreach (Unit unit in allies) calm &= unit.Fighter.Target == null && unit.Health >= unit.MaxHealth;
            Check("Allies never pick each other as targets", calm, calm);

            // An attack order on an ally is refused
            MarsGame.Orders.Issue(new Order { Kind = OrderKind.Attack, Units = Order.For(OrderKind.Attack, blue).Units, Target = allies[0].NetId });
            yield return Fast(1.5f, 1f);
            Check("Attack order on an ally is refused", blue[0].Fighter.Target == null && allies[0].Health >= allies[0].MaxHealth, blue[0].Fighter.Target);

            // A blast spares allies, but not the enemy
            List<Unit> foes = Squad(UnitKind.Rifleman, 1, field + new Vector3(3f, 0f, 3f), red, 0f);
            float allyBefore = allies[0].Health;
            game.Battle.Blast(field + new Vector3(1.5f, 0f, 3f), 7f, 40f, Colony);
            Check("Splash damage spares allies", allies[0].Health >= allyBefore, $"{allyBefore} -> {allies[0].Health}");
            Check("Splash damage hits the enemy", !foes[0].Alive || foes[0].Health < foes[0].MaxHealth, foes[0].Health);
            // A red rifleman arriving is fought at once
            List<Unit> attackers = Squad(UnitKind.Rifleman, 3, field + new Vector3(12f, 0f, 0f), red, 270f);
            yield return Fast(3f, 1f);
            bool fighting = false;
            foreach (Unit unit in blue) fighting |= unit.Alive && unit.Fighter.Target != null;
            foreach (Unit unit in allies) fighting |= unit.Alive && unit.Fighter.Target != null;
            Check("Enemies are still fought", fighting, fighting);
            game.Camera.JumpTo(field);
            game.Camera.SetZoom(40f);
            yield return Seconds(0.8f);
            yield return Shot("f03_allies_fight");
            foreach (Unit unit in new List<Unit>(game.Units.Units))
            {
                if (unit.Alive && (blue.Contains(unit) || allies.Contains(unit) || attackers.Contains(unit) || foes.Contains(unit))) unit.Hit(1e6f, null, unit.Position);
            }
            Check("Alliance score is the sum of its members", Match.SideScore(Colony) == Match.Score(Colony) + Match.Score(green),
                $"{Match.SideScore(Colony)} = {Match.Score(Colony)} + {Match.Score(green)}");
        }

        IEnumerator FourIceFields()
        {
            Colony green = Seated(2), red = Seated(1);
            // The field in the centre belongs to nobody at the start
            IceField centre = null;
            foreach (IceField field in Match.Fields)
            {
                if (centre == null || Flat(field.Position, Vector3.zero) < Flat(centre.Position, Vector3.zero)) centre = field;
            }
            Vector3 spot = centre.Position + new Vector3(6f, 0f, 0f);
            List<Unit> blue = Squad(UnitKind.Rifleman, 1, game.Map.OnGround(spot), Colony, 0f);
            List<Unit> allies = Squad(UnitKind.Rifleman, 1, game.Map.OnGround(spot + new Vector3(0f, 0f, 3f)), green, 0f);
            foreach (Unit unit in blue) unit.Fighter.Stance = Stance.HoldPosition;
            yield return Fast(Match.FieldSwitchSeconds + 1.5f, 1f);
            Check("Allies hold an ice field together", !centre.Contested && centre.Holder != null && Diplomacy.Allied(centre.Holder, Colony),
                centre.Holder != null ? centre.Holder.Name : "nobody");
            List<Unit> foes = Squad(UnitKind.Rifleman, 1, game.Map.OnGround(spot + new Vector3(0f, 0f, -4f)), red, 0f);
            foreach (Unit unit in allies) unit.Fighter.Stance = Stance.HoldPosition;
            foes[0].Fighter.Stance = Stance.HoldPosition;
            yield return Fast(Match.FieldSwitchSeconds + 0.5f, 1f);
            Check("An enemy at the field contests it", centre.Contested, centre.Contested);
            foreach (Unit unit in new List<Unit>(game.Units.Units))
            {
                if (unit.Alive && (blue.Contains(unit) || allies.Contains(unit) || foes.Contains(unit))) unit.Hit(1e6f, null, unit.Position);
            }
            yield return null;
        }

        IEnumerator FourDiplomacy()
        {
            yield return Press(Key.F3);
            yield return Seconds(0.5f);
            Check("F3 opens the Diplomacy window", game.Hud.DiplomacyOpen && game.Hud.Has("diplomacy-offer-1"), game.Hud.DiplomacyOpen);
            yield return Shot("f04_diplomacy");
            foreach (AiPlayer ai in game.Ais) ai.enabled = true;
            // An AI accepts unless the one offering is the colony it fights
            AiPlayer accepter = null, decliner = null;
            foreach (AiPlayer ai in game.Ais)
            {
                if (!Diplomacy.Hostile(ai.Colony, Colony)) continue;
                if (ai.Rival == Colony) decliner ??= ai;
                else accepter ??= ai;
            }
            report.Add($"INFO accepter {(accepter != null ? accepter.Colony.Name : "none")}, decliner {(decliner != null ? decliner.Colony.Name : "none")}");
            if (accepter != null)
            {
                yield return Offer(accepter.Colony);
                Check($"{accepter.Colony.Name} accepts the alliance", Diplomacy.Allied(Colony, accepter.Colony), Diplomacy.Offered(Colony, accepter.Colony));
                yield return Shot("f05_allied");
                if (Application.isFocused) yield return ClickAt(game.Hud.ScreenCenterOf($"diplomacy-end-{accepter.Colony.Seat}"), false);
                else Diplomacy.End(Colony, accepter.Colony);
                yield return Seconds(0.3f);
                Check("Ending an alliance warns first", Diplomacy.Allied(Colony, accepter.Colony) && Diplomacy.EndingIn(Colony, accepter.Colony) > 25f,
                    Diplomacy.EndingIn(Colony, accepter.Colony));
                yield return Shot("f06_ending");
                yield return Fast(31f, 4f);
                Check("After 30 seconds the alliance has ended", Diplomacy.Hostile(Colony, accepter.Colony), Diplomacy.EndingIn(Colony, accepter.Colony));
            }
            else report.Add("SKIPPED Accepting AI: every hostile AI fights Blue");
            if (decliner != null)
            {
                yield return Offer(decliner.Colony);
                Check($"{decliner.Colony.Name} declines: Blue is its target", Diplomacy.Hostile(Colony, decliner.Colony) && !Diplomacy.Offered(Colony, decliner.Colony),
                    Diplomacy.Offered(Colony, decliner.Colony));
            }
            else report.Add("SKIPPED Declining AI: no AI fights Blue");
            game.Hud.CloseDiplomacy();
            foreach (AiPlayer ai in game.Ais) ai.enabled = false;
        }

        IEnumerator Offer(Colony to)
        {
            if (Application.isFocused) yield return ClickAt(game.Hud.ScreenCenterOf($"diplomacy-offer-{to.Seat}"), false);
            else Diplomacy.Offer(Colony, to);
            yield return Seconds(0.3f);
            Check($"Offer to {to.Name} is sent", Diplomacy.Offered(Colony, to) || Diplomacy.Allied(Colony, to), Diplomacy.OfferLeft(Colony, to));
            yield return Fast(8f, 2f);
        }

        static Building Center(Colony colony)
        {
            foreach (Building building in colony.Buildings)
            {
                if (building != null && building.Alive && building.Type.Kind == BuildingKind.CommandCenter) return building;
            }
            return null;
        }

        void KnockDown(Colony colony)
        {
            foreach (Building building in new List<Building>(colony.Buildings))
            {
                if (building.Alive && building.Type.Kind == BuildingKind.CommandCenter) building.Hit(1e7f, null, building.Position);
            }
        }

        int Owned(Colony colony)
        {
            int count = 0;
            foreach (Unit unit in game.Units.Units) count += unit.Alive && unit.Owner == colony ? 1 : 0;
            foreach (Building building in colony.Buildings) count += building != null && building.Alive ? 1 : 0;
            return count;
        }

        IEnumerator FourDefeatAndSave()
        {
            Colony yellow = Seated(3);
            KnockDown(yellow);
            yield return Fast(3f, 1f);
            Check("Losing the Command Center puts Yellow out", yellow.Defeated && Match.State == MatchState.Running, $"{yellow.Defeated}, {Match.State}");
            Check("Yellow's units and buildings fall apart", Owned(yellow) == 0, Owned(yellow));
            Check("Yellow's AI stops", game.Ais.Count == 2 && !new List<AiPlayer>(game.Ais).Exists(ai => ai.Colony == yellow), game.Ais.Count);

            string title = SaveGame.Save(game, false);
            string folderPath = Path.Combine(Application.persistentDataPath, "Saves");
            string newest = null;
            foreach (string file in Directory.GetFiles(folderPath, "*.json"))
            {
                if (newest == null || File.GetLastWriteTime(file) > File.GetLastWriteTime(newest)) newest = file;
            }
            var data = JsonUtility.FromJson<SaveGame.Data>(File.ReadAllText(newest));
            Check("The save holds four colonies and the alliance", data.Colonies.Length == 4 && data.Alliances != null && data.Alliances.Length >= 2 && data.Colonies[3].Defeated,
                $"{data.Colonies.Length}, {data.Alliances?.Length}");
            SaveGame.Load(newest);
            yield return Seconds(4f);
            game = FindAnyObjectByType<GameBootstrap>();
            Check("Loaded: four colonies, Yellow still out, Green still allied, two AIs",
                game.Colonies.Count == 4 && Seated(3).Defeated && Diplomacy.Allied(Colony, Seated(2)) && Diplomacy.Hostile(Colony, Seated(1)) && game.Ais.Count == 2
                && Match.State == MatchState.Running,
                $"{game.Colonies.Count}, {Seated(3).Defeated}, {game.Ais.Count}, {Match.State}");
            Check("Loaded colonies keep their colours", Seated(2).Color == MatchSettings.SeatColors[2] && Seated(1).Color == MatchSettings.SeatColors[1], Seated(2).Color);
            foreach (AiPlayer ai in game.Ais) ai.enabled = false;
        }

        IEnumerator FourWatchAndWin()
        {
            Colony red = Seated(1), green = Seated(2);
            KnockDown(Colony);
            yield return Fast(3f, 1f);
            Building redCenter = Center(red);
            Check("You are out while your ally fights on", Colony.Defeated && Match.Watching && Match.State == MatchState.Running, $"{Colony.Defeated}, {Match.State}");
            Check("A player who is out sees the whole map", redCenter != null && redCenter.Shown, redCenter != null && redCenter.Shown);
            game.Camera.JumpTo(game.Map.Starts[red.Team]);
            game.Camera.SetZoom(110f);
            yield return Seconds(1.2f);
            yield return Shot("f07_watching");
            KnockDown(red);
            yield return Fast(3f, 1f);
            Check("Green's victory is the alliance's: you win too", Match.State == MatchState.Ended && Match.PlayerWon && Match.Won(green) && !Match.Won(red),
                Match.Reason);
            yield return Seconds(2f);
            yield return Shot("f08_victory");
            game.Hud.SkipEndFlight();
            yield return Seconds(1.5f);
            yield return Shot("f09_statistics");
        }
    }
}
#endif
