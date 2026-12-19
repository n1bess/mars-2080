using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    public enum MatchState { Setup, Running, Ended }

    /// <summary>One of the five ice fields that count for the "Hold the ice fields" victory.</summary>
    public sealed class IceField
    {
        public ResourceNode Node;
        public Vector3 Position;
        public Colony Holder;
        public bool Contested;
        public IceFieldFlag Flag;

        // A new situation at the field must last a moment before it counts, so the flag does not flicker
        public Colony NextHolder;
        public bool NextContested;
        public float NextSince;
    }

    /// <summary>Numbers of one faction at one moment, for the graphs on the statistics screen.</summary>
    public readonly struct MatchSample
    {
        public readonly float Time;
        public readonly int Gathered, Army, Units, Buildings;

        public MatchSample(float time, int gathered, int army, int units, int buildings)
        {
            Time = time;
            Gathered = gathered;
            Army = army;
            Units = units;
            Buildings = buildings;
        }
    }

    /// <summary>Running totals of one faction.</summary>
    public sealed class FactionRecord
    {
        public int Trained, Lost, Kills, BuildingsBuilt, BuildingsLost, ValueDestroyed;
        public readonly List<MatchSample> Samples = new List<MatchSample>();
        public float TowerHeld, IceHeld;
        public int FieldsHeld;
        public Building Tower;
        public int TowerStage;
        public Vector3 LastCommandCenterLost;
    }

    /// <summary>
    /// Referee of the whole match: the clock, the four victory paths, the statistics and the end.
    /// Both factions are judged by the same rules.
    /// </summary>
    public sealed class Match : MonoBehaviour
    {
        public const float TerraformHoldSeconds = 300f;
        public const float IceHoldSeconds = 360f;
        /// <summary>When the score decides: after 45 minutes on the small map, 90 on the large one.</summary>
        public static float ScoreSeconds => MapData.Huge ? 7200f : MapData.Large ? 5400f : 2700f;
        public static int ScoreMinutes => Mathf.RoundToInt(ScoreSeconds / 60f);
        public const float IceRadius = 20f;
        /// <summary>Ice fields to hold for the ice victory: more than half of them.</summary>
        public static int IceNeeded { get; private set; } = 3;

        /// <summary>How long a new holder (or a fight) must last at an ice field before the flag changes.</summary>
        public const float FieldSwitchSeconds = 3f;
        const float CheckInterval = 0.5f;
        const float SampleInterval = 15f;

        GameBootstrap game;
        IReadOnlyList<Colony> colonies;
        FactionRecord[] records;
        readonly List<IceField> fields = new List<IceField>();
        float checkTimer, sampleTimer;

        public MatchState State { get; private set; } = MatchState.Setup;

        /// <summary>Seconds of play since the start.</summary>
        public float Clock { get; private set; }

        public Colony Winner { get; private set; }

        /// <summary>The winner and its allies: an alliance wins together (stage 9).</summary>
        public IReadOnlyList<Colony> Winners => winners;
        readonly List<Colony> winners = new List<Colony>();
        public string Reason { get; private set; }
        public Vector3 Decisive { get; private set; }
        public IReadOnlyList<IceField> Fields => fields;
        public bool PlayerWon => winners.Contains(game.Colony);
        public bool Won(Colony colony) => winners.Contains(colony);

        /// <summary>The player lost their Command Center while others fight on and now watches (stage 9).</summary>
        public bool Watching => game.Colony.Defeated;

        /// <summary>A colony is out: its Command Center fell while others fight on.</summary>
        public event Action<Colony> Defeated;

        public event Action Ended;

        public void Initialize(GameBootstrap bootstrap)
        {
            game = bootstrap;
            colonies = game.Colonies;
            records = new FactionRecord[colonies.Count];
            for (int i = 0; i < records.Length; i++) records[i] = new FactionRecord();
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                if (node.Kind != ResourceKind.Ice) continue;
                var field = new IceField { Node = node, Position = node.Position };
                field.Flag = IceFieldFlag.Create(field, game.Assets, transform);
                fields.Add(field);
                IceNeeded = fields.Count / 2 + 1;
            }
            foreach (Colony colony in colonies)
            {
                Colony owner = colony;
                colony.Trained += unit => Record(owner).Trained++;
                colony.Destroyed += building => OnBuildingDestroyed(owner, building);
                colony.Finished += building => Record(owner).BuildingsBuilt++;
            }
            game.Units.Died += OnUnitDied;
        }

        public FactionRecord Record(Colony colony) => records[colony.Team];

        /// <summary>The first colony still in the match that is hostile to this one (with two players: the other one).</summary>
        public Colony Opponent(Colony colony)
        {
            foreach (Colony other in colonies)
            {
                if (other != colony && !other.Defeated && Diplomacy.Hostile(other, colony)) return other;
            }
            return colony == colonies[0] ? colonies[1] : colonies[0];
        }

        /// <summary>How the player calls another colony: "Enemy" with two players, else its colour (and "ally").</summary>
        public string Label(Colony colony)
        {
            if (colony == game.Colony) return "Your";
            if (colonies.Count <= 2) return "Enemy";
            return Diplomacy.Allied(colony, game.Colony) ? $"Allied {colony.Name}" : colony.Name;
        }

        bool Friendly(Colony colony) => Diplomacy.Allied(colony, game.Colony);

        /// <summary>Loading a save: the clock goes on where it stood.</summary>
        public void Restore(float clock) => Clock = clock;

        public void Begin()
        {
            State = MatchState.Running;
            Clock = 0f;
            Sample();
        }

        void Update()
        {
            if (State != MatchState.Running) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Clock += dt;
            Diplomacy.Tick(dt);
            DayCycle.Advance(dt);
            Weather.Advance(Clock);
            checkTimer -= dt;
            if (checkTimer <= 0f)
            {
                checkTimer = CheckInterval;
                Judge(CheckInterval);
            }
            sampleTimer -= dt;
            if (sampleTimer <= 0f)
            {
                sampleTimer = SampleInterval;
                Sample();
            }
        }

        void Judge(float dt)
        {
            foreach (Colony colony in colonies) WatchTower(colony, dt);
            CountFields(dt);
            if (State != MatchState.Running) return;

            if (MatchSettings.IsOn(VictoryPath.Annihilation))
            {
                foreach (Colony colony in colonies)
                {
                    if (colony.Defeated || HasCommandCenter(colony)) continue;
                    if (colonies.Count <= 2)
                    {
                        End(Opponent(colony), VictoryPath.Annihilation, Record(colony).LastCommandCenterLost);
                        return;
                    }
                    Defeat(colony);
                }
                // More players: the match ends when everyone still standing is allied
                if (colonies.Count > 2 && LastSide() is Colony survivor)
                {
                    End(survivor, VictoryPath.Annihilation, HomeOf(survivor));
                    return;
                }
            }
            if (MatchSettings.IsOn(VictoryPath.Score) && Clock >= ScoreSeconds)
            {
                if (colonies.Count <= 2)
                {
                    int own = Score(colonies[0]), enemy = Score(colonies[1]);
                    Colony best = own >= enemy ? colonies[0] : colonies[1];
                    End(best, VictoryPath.Score, HomeOf(best));
                    return;
                }
                Colony leader = null;
                int top = int.MinValue;
                foreach (Colony colony in colonies)
                {
                    if (colony.Defeated) continue;
                    int score = SideScore(colony);
                    if (score <= top) continue;
                    top = score;
                    leader = colony;
                }
                if (leader != null) End(leader, VictoryPath.Score, HomeOf(leader));
            }
        }

        /// <summary>
        /// A player gives up (stage 11): like a fallen Command Center, everything they own falls apart and they watch
        /// the rest with the whole map open. With two colonies the other one wins at once; with more the match goes on
        /// until only allies stand, whichever victory paths are on.
        /// </summary>
        public void Surrender(Colony colony)
        {
            if (State != MatchState.Running || colony == null || colony.Defeated || NetSession.IsGuest) return;
            Debug.Log($"[Mars] {colony.Name} surrendered after {Clock:0} s");
            if (colonies.Count <= 2)
            {
                EndBySurrender(colony, Opponent(colony), HomeOf(colony));
                return;
            }
            Defeat(colony, true);
            if (LastSide() is Colony survivor) EndBySurrender(colony, survivor, HomeOf(survivor));
        }

        /// <summary>The player whose surrender ended the match, if one did.</summary>
        public Colony Quitter { get; private set; }

        void EndBySurrender(Colony quitter, Colony winner, Vector3 place)
        {
            if (State == MatchState.Ended || NetSession.Shadow) return;
            Quitter = quitter;
            Winner = winner;
            WinPath = null;
            End(winner, SurrenderText(game.Colony), place);
        }

        /// <summary>The end of a match by surrender, as one player reads it.</summary>
        string SurrenderText(Colony viewer)
        {
            if (viewer == Quitter) return "You surrendered";
            bool won = Winner != null && Diplomacy.Allied(Winner, viewer);
            if (colonies.Count <= 2) return won ? "The enemy surrendered" : $"{Quitter.Name} surrendered";
            if (won) return $"The last enemy, {Quitter.Name}, surrendered";
            List<Colony> side = Diplomacy.SideOf(Winner);
            return $"{Names(side, viewer)} {(side.Count > 1 ? "win" : "wins")}: {Quitter.Name} surrendered";
        }

        /// <summary>Someone still standing, if all who stand are allied with each other; else null.</summary>
        Colony LastSide()
        {
            Colony first = null;
            foreach (Colony colony in colonies)
            {
                if (colony.Defeated) continue;
                if (first == null) first = colony;
                else if (!Diplomacy.Allied(first, colony)) return null;
                foreach (Colony other in colonies)
                {
                    if (!other.Defeated && Diplomacy.Hostile(colony, other)) return null;
                }
            }
            return first;
        }

        string Names(List<Colony> side, Colony viewer)
        {
            var names = side.ConvertAll(colony => colony == viewer ? "You" : colony.Name);
            return names.Count <= 1 ? names[0] : string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1];
        }

        /// <summary>
        /// Out of the match (stage 9): its AI stops and everything it owns falls apart. It stays in its alliances,
        /// so it still shares the victory if its allies win.
        /// The player who is out watches the rest of the match with the whole map open.
        /// </summary>
        void Defeat(Colony colony, bool surrendered = false)
        {
            // On a LAN guest the host decides who is out
            if (NetSession.IsGuest) return;
            Vector3 place = surrendered ? HomeOf(colony) : Record(colony).LastCommandCenterLost;
            colony.Defeated = true;
            Diplomacy.ClearOffers(colony);
            game.StopAi(colony);
            var lost = new List<Unit>();
            foreach (Unit unit in game.Units.Units) if (unit.Owner == colony && unit.Alive) lost.Add(unit);
            foreach (Unit unit in lost) unit.Hit(1e6f, null, unit.Position);
            foreach (Building building in new List<Building>(colony.Buildings))
            {
                if (building != null && building.Alive) building.Hit(1e6f, null, building.Position);
            }
            // Every player hears of it; on the host the notes for LAN players go on to their computers
            foreach (Colony viewer in colonies)
            {
                if (viewer == colony)
                {
                    viewer.Notify(surrendered ? "You surrendered. You watch the rest of the match with the whole map open"
                        : "Your Command Center has fallen. You are out and watch the rest of the match", AlertKind.Warning, place, 1f);
                }
                else viewer.Notify($"{colony.Name} {(surrendered ? "surrendered" : "is out of the match")}", Diplomacy.Allied(colony, viewer) ? AlertKind.Warning : AlertKind.Info, place, 1f);
            }
            Debug.Log($"[Mars] {colony.Name} is out after {Clock:0} s");
            Defeated?.Invoke(colony);
        }

        static bool HasCommandCenter(Colony colony)
        {
            foreach (Building building in colony.Buildings)
            {
                if (building.Alive && building.Type.Kind == BuildingKind.CommandCenter) return true;
            }
            return false;
        }

        // ---- Terraforming ----

        void WatchTower(Colony colony, float dt)
        {
            FactionRecord record = Record(colony);
            Building tower = null;
            foreach (Building building in colony.Buildings)
            {
                if (building.Alive && building.Type.Kind == BuildingKind.TerraformingTower && (tower == null || building.Progress > tower.Progress)) tower = building;
            }
            bool mine = colony == game.Colony;
            bool friendly = Friendly(colony);
            string label = Label(colony);
            if (tower != record.Tower)
            {
                if (tower != null && record.Tower == null)
                {
                    if (mine) game.Colony.Say("Terraforming Tower under construction", AlertKind.Info, tower.Position, 1f);
                    else game.Colony.Say($"{label} Terraforming Tower detected", friendly ? AlertKind.Info : AlertKind.Warning, tower.Position, 1f);
                }
                if (tower == null && record.Tower != null && record.TowerHeld > 0f && !mine)
                {
                    game.Colony.Say($"{label} Terraforming Tower destroyed", friendly ? AlertKind.Warning : AlertKind.Info, record.Tower.Position, 1f);
                }
                record.Tower = tower;
                record.TowerStage = 0;
                record.TowerHeld = 0f;
            }
            if (tower == null || !MatchSettings.IsOn(VictoryPath.Terraforming)) return;

            int stage = Mathf.Min(5, Mathf.FloorToInt(tower.Progress * 5f + 0.0001f));
            if (stage > record.TowerStage && stage < 5)
            {
                string owner = mine ? "Terraforming Tower" : $"{label} Terraforming Tower";
                game.Colony.Say($"{owner}: stage {stage} of 5", friendly ? AlertKind.Info : AlertKind.Warning, tower.Position, 0.5f);
            }
            if (stage == 5 && record.TowerStage < 5)
            {
                string text = mine ? "Terraforming Tower complete. Hold it for 5 minutes"
                    : friendly ? $"{label} Terraforming Tower complete. Help to hold it for 5 minutes"
                    : $"{label} Terraforming Tower complete. Destroy it within 5 minutes";
                game.Colony.Say(text, friendly ? AlertKind.Info : AlertKind.Warning, tower.Position, 0.5f);
            }
            record.TowerStage = stage;
            if (!tower.IsFinished) return;
            record.TowerHeld += dt;
            if (record.TowerHeld >= TerraformHoldSeconds)
            {
                End(colony, VictoryPath.Terraforming, tower.Position);
            }
        }

        /// <summary>Share of the five minutes the faction's finished tower has stood, 0 to 1.</summary>
        public float TerraformShare(Colony colony) => Record(colony).TowerHeld / TerraformHoldSeconds;

        // ---- Ice fields ----

        void CountFields(float dt)
        {
            var present = new List<Colony>();
            foreach (IceField field in fields)
            {
                present.Clear();
                foreach (Colony colony in colonies)
                {
                    if (!colony.Defeated && Present(colony, field.Position)) present.Add(colony);
                }
                // Contested when enemies meet there; allies hold a field together
                bool contested = false;
                foreach (Colony a in present) foreach (Colony b in present) contested |= Diplomacy.Hostile(a, b);
                Colony holder = contested || present.Count == 0 ? null : present.Contains(game.Colony) ? game.Colony : present[0];
                if (contested == field.Contested && holder == field.Holder) field.NextSince = 0f;
                else
                {
                    if (contested != field.NextContested || holder != field.NextHolder)
                    {
                        field.NextContested = contested;
                        field.NextHolder = holder;
                        field.NextSince = 0f;
                    }
                    field.NextSince += dt;
                    if (field.NextSince >= FieldSwitchSeconds)
                    {
                        field.Contested = contested;
                        field.Holder = holder;
                    }
                }
            }
            foreach (Colony colony in colonies)
            {
                // Fields held by allies count for the whole alliance
                int count = 0;
                foreach (IceField field in fields) count += field.Holder != null && Diplomacy.Allied(field.Holder, colony) ? 1 : 0;
                FactionRecord record = Record(colony);
                bool reached = MatchSettings.IsOn(VictoryPath.IceFields) && !colony.Defeated && count >= IceNeeded;
                if (reached && record.FieldsHeld < IceNeeded)
                {
                    bool friendly = Friendly(colony);
                    string text = colony == game.Colony ? $"You hold {count} ice fields. Keep them for 6 minutes"
                        : friendly ? $"Your alliance holds {count} ice fields. Keep them for 6 minutes"
                        : colonies.Count <= 2 ? $"The enemy holds {count} ice fields. Take one back" : $"{colony.Name} holds {count} ice fields. Take one back";
                    game.Colony.Say(text, friendly ? AlertKind.Info : AlertKind.Warning, null, 1f);
                }
                record.FieldsHeld = count;
                record.IceHeld = reached ? record.IceHeld + dt : 0f;
                if (record.IceHeld >= IceHoldSeconds)
                {
                    End(colony, VictoryPath.IceFields, FieldOf(colony));
                    return;
                }
            }
        }

        bool Present(Colony colony, Vector3 position)
        {
            foreach (Unit unit in game.Units.Units)
            {
                if (unit.Alive && unit.Owner == colony && Flat(unit.Position, position) < IceRadius) return true;
            }
            foreach (Building building in colony.Buildings)
            {
                if (building.Alive && building.EdgeDistance(position) < IceRadius) return true;
            }
            return false;
        }

        Vector3 FieldOf(Colony colony)
        {
            foreach (IceField field in fields)
            {
                if (field.Holder != null && Diplomacy.Allied(field.Holder, colony)) return field.Position;
            }
            return HomeOf(colony);
        }

        public float IceShare(Colony colony) => Record(colony).IceHeld / IceHoldSeconds;

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---- Score ----

        /// <summary>Economy, military, research and territory; research joins in stage 5.</summary>
        public int Score(Colony colony)
        {
            int territory = 0;
            foreach (Building building in colony.Buildings)
            {
                if (building.Alive && building.IsFinished) territory += building.Type.Cost.Total / 4;
            }
            territory += Record(colony).FieldsHeld * 150;
            return colony.GatheredTotal / 2 + Record(colony).ValueDestroyed + territory;
        }

        /// <summary>The points of a colony and all its allies still in the match.</summary>
        public int SideScore(Colony colony)
        {
            int sum = 0;
            foreach (Colony member in Diplomacy.SideOf(colony)) sum += Score(member);
            return sum;
        }

        Vector3 HomeOf(Colony colony)
        {
            foreach (Building building in colony.Buildings)
            {
                if (building.Alive && building.Type.Kind == BuildingKind.CommandCenter) return building.Position;
            }
            return colony.Buildings.Count > 0 ? colony.Buildings[0].Position : game.Map.Starts[colony.Team];
        }

        // ---- Statistics ----

        void OnUnitDied(Unit unit)
        {
            Record(unit.Owner).Lost++;
            if (unit.LastAttacker == null) return;
            FactionRecord killer = Record(unit.LastAttacker);
            killer.Kills++;
            killer.ValueDestroyed += unit.Type.Cost.Total;
        }

        void OnBuildingDestroyed(Colony owner, Building building)
        {
            FactionRecord record = Record(owner);
            record.BuildingsLost++;
            if (building.Type.Kind == BuildingKind.CommandCenter) record.LastCommandCenterLost = building.Position;
            if (building.LastAttacker != null) Record(building.LastAttacker).ValueDestroyed += building.Type.Cost.Total;
        }

        void Sample()
        {
            foreach (Colony colony in colonies)
            {
                int army = 0, units = 0, buildings = 0;
                foreach (Unit unit in game.Units.Units)
                {
                    if (unit.Owner != colony || !unit.Alive) continue;
                    units++;
                    if (unit.Fighter != null && !unit.Type.IsWorker) army += unit.Type.Cost.Total;
                }
                foreach (Building building in colony.Buildings) buildings += building.Alive && building.IsFinished ? 1 : 0;
                Record(colony).Samples.Add(new MatchSample(Clock, colony.GatheredTotal, army, units, buildings));
            }
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
        /// <summary>Tests only: carry on after a victory to try the next victory path.</summary>
        public void ResumeForTest()
        {
            State = MatchState.Running;
            Winner = null;
            WinPath = null;
            winners.Clear();
            foreach (FactionRecord record in records)
            {
                record.IceHeld = record.TowerHeld = 0f;
            }
        }

        /// <summary>Tests only: jump the match clock.</summary>
        public void SetClockForTest(float seconds) => Clock = seconds;
#endif

        // ---- End ----

        /// <summary>LAN guest: the host's clock.</summary>
        public void SetClock(float seconds) => Clock = seconds;

        /// <summary>How the match was won, or null when it ended otherwise (a LAN host leaving).</summary>
        public VictoryPath? WinPath { get; private set; }

        /// <summary>The end of the match as one player reads it; the host sends each LAN player their own.</summary>
        public string ReasonFor(Colony viewer) =>
            viewer == null ? Reason : Quitter != null ? SurrenderText(viewer) : WinPath.HasValue ? Describe(WinPath.Value, Winner, viewer) : Reason;

        string Describe(VictoryPath path, Colony winner, Colony viewer)
        {
            bool two = colonies.Count <= 2;
            bool won = winner != null && Diplomacy.Allied(winner, viewer);
            switch (path)
            {
                case VictoryPath.Annihilation:
                    if (two) return won ? "The enemy Command Center has fallen" : "Your Command Center has fallen";
                    if (won) return "Every enemy Command Center has fallen";
                    List<Colony> side = Diplomacy.SideOf(winner);
                    return $"{Names(side, viewer)} {(side.Count > 1 ? "win" : "wins")}: every other Command Center has fallen";
                case VictoryPath.Terraforming:
                    return won ? "The Terraforming Tower has changed the sky of Mars"
                        : two ? "The enemy completed the terraforming project" : $"{winner.Name} completed the terraforming project";
                case VictoryPath.IceFields:
                    return won ? "Your colony controls the ice of Mars" : two ? "The enemy controls the ice of Mars" : $"{winner.Name} controls the ice of Mars";
                default:
                    if (two) return $"Score after {ScoreMinutes} minutes: {Score(viewer)} to {Score(Opponent(viewer))}";
                    return $"Score after {ScoreMinutes} minutes: {Names(Diplomacy.SideOf(winner), viewer)} lead with {SideScore(winner)}";
            }
        }

        void End(Colony winner, VictoryPath path, Vector3 place)
        {
            if (State == MatchState.Ended || NetSession.Shadow) return;
            // The winning side is settled first, so the text names the right players
            Winner = winner;
            WinPath = path;
            End(winner, Describe(path, winner, game.Colony), place);
        }

        public void End(Colony winner, string reason, Vector3 place)
        {
            if (State == MatchState.Ended || NetSession.Shadow) return;
            if (Winner != winner) WinPath = null;
            Sample();
            State = MatchState.Ended;
            Winner = winner;
            winners.Clear();
            // Allies who are already out share the victory
            if (winner != null) foreach (Colony colony in colonies) if (Diplomacy.Allied(winner, colony)) winners.Add(colony);
            Reason = reason;
            Decisive = place;
            Debug.Log($"[Mars] Match over after {Clock:0} s: {(winner == game.Colony ? "victory" : "defeat")}, {reason}");
            Ended?.Invoke();
        }
    }
}
