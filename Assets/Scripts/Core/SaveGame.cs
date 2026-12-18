using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Save games as JSON files: the map seed and settings, the clock, both factions' stock and research, every
    /// building and unit with its place and health, the deposits and the victory counters. Loading builds the map
    /// again from the seed and puts everything back; orders and training queues start afresh.
    /// </summary>
    public static class SaveGame
    {
        public const string AutoName = "Autosave";
        public const float AutoSeconds = 300f;

        [Serializable]
        public sealed class Data
        {
            public int Version = 2;
            public string Title;
            public int Seed;
            public float Clock, DayTime;
            public int Difficulty, Personality, PlayerFaction;
            public bool[] Paths;
            public bool Sandstorms, SolarStorms, LargeMap, PlentyResources;
            public ColonyData[] Colonies;
            public SeatData[] Seats;

            /// <summary>Allied pairs of colonies, as first × 4 + second (stage 9).</summary>
            public int[] Alliances;
            public BuildingData[] Buildings;
            public UnitData[] Units;
            public int[] Nodes;
        }

        [Serializable]
        public sealed class SeatData
        {
            public int Kind, Team, Difficulty;
        }

        [Serializable]
        public sealed class ColonyData
        {
            public int Seat = -1, Faction = -1, Personality = -1;
            public bool Defeated;
            public int[] Stock;
            public int[] Done;
            public float[] Progress;
            public int[] Queue;
            public float TowerHeld, IceHeld;
            public int TowerStage, Trained, Lost, Kills, BuildingsBuilt, BuildingsLost, ValueDestroyed;
        }

        [Serializable]
        public sealed class BuildingData
        {
            public int Kind, Team;
            public Vector3 Position;
            public float Yaw, Progress, Health;
        }

        [Serializable]
        public sealed class UnitData
        {
            public int Kind, Team, Stance;
            public Vector3 Position;
            public float Yaw, Health;
        }

        /// <summary>The save to put back when the scene loads next, or null.</summary>
        public static Data Pending { get; private set; }

        static string Folder => Path.Combine(Application.persistentDataPath, "Saves");

        // ---- Files ----

        /// <summary>Saved games, newest first: file name and title.</summary>
        public static List<(string file, string title)> List()
        {
            var result = new List<(string file, string title, DateTime time)>();
            if (Directory.Exists(Folder))
            {
                foreach (string file in Directory.GetFiles(Folder, "*.json"))
                {
                    try
                    {
                        var data = JsonUtility.FromJson<Data>(File.ReadAllText(file));
                        result.Add((file, data.Title, File.GetLastWriteTime(file)));
                    }
                    catch (Exception) { }
                }
            }
            result.Sort((a, b) => b.time.CompareTo(a.time));
            return result.ConvertAll(entry => (entry.file, entry.title));
        }

        /// <summary>Writes the running match; the autosave keeps one file, named saves get a new one each time.</summary>
        public static string Save(GameBootstrap game, bool auto)
        {
            Data data = Capture(game);
            data.Title = $"{(auto ? AutoName : "Saved")} · Sol {Mathf.FloorToInt((data.Clock + DayCycle.StartAt) / DayCycle.CycleSeconds) + 1}, "
                + $"{Mathf.FloorToInt(data.Clock / 60f):00}:{Mathf.FloorToInt(data.Clock % 60f):00} · Map {data.Seed} · {DateTime.Now:dd.MM. HH:mm}";
            Directory.CreateDirectory(Folder);
            string name = auto ? AutoName : $"Save {DateTime.Now:yyyyMMdd-HHmmss}";
            string file = Path.Combine(Folder, name + ".json");
            File.WriteAllText(file, JsonUtility.ToJson(data));
            return data.Title;
        }

        /// <summary>Reads a save and reloads the scene with it.</summary>
        public static bool Load(string file)
        {
            try
            {
                Pending = JsonUtility.FromJson<Data>(File.ReadAllText(file));
            }
            catch (Exception)
            {
                Pending = null;
                return false;
            }
            GameBootstrap.RequestMap(Pending.Seed);
            return true;
        }

        // ---- Capture ----

        static Data Capture(GameBootstrap game)
        {
            var data = new Data
            {
                Seed = game.Map.Seed,
                Clock = game.Match.Clock,
                DayTime = DayCycle.Time,
                Difficulty = (int)MatchSettings.Difficulty,
                Personality = game.Ai != null ? (int)game.Ai.Personality : -1,
                PlayerFaction = (int)game.Colony.Faction,
                Sandstorms = MatchSettings.Sandstorms,
                LargeMap = MatchSettings.LargeMap,
                PlentyResources = MatchSettings.PlentyResources,
                SolarStorms = MatchSettings.SolarStorms,
                Paths = new bool[MatchSettings.PathCount],
            };
            for (int i = 0; i < data.Paths.Length; i++) data.Paths[i] = MatchSettings.IsOn((VictoryPath)i);
            data.Colonies = new ColonyData[game.Colonies.Count];
            for (int i = 0; i < data.Colonies.Length; i++) data.Colonies[i] = CaptureColony(game, game.Colonies[i]);
            data.Seats = new SeatData[MatchSettings.MaxSeats];
            for (int i = 0; i < data.Seats.Length; i++)
            {
                Seat seat = MatchSettings.Seats[i];
                data.Seats[i] = new SeatData { Kind = (int)seat.Kind, Team = seat.Team, Difficulty = (int)seat.Difficulty };
            }
            var alliances = new List<int>();
            foreach (Colony a in game.Colonies)
            {
                foreach (Colony b in game.Colonies)
                {
                    if (a != b && Diplomacy.Allied(a, b)) alliances.Add(a.Team * MatchSettings.MaxSeats + b.Team);
                }
            }
            data.Alliances = alliances.ToArray();

            var buildings = new List<BuildingData>();
            foreach (Building building in game.Buildings.All)
            {
                if (building == null || !building.Alive || building.Demolishing) continue;
                buildings.Add(new BuildingData
                {
                    Kind = (int)building.Type.Kind, Team = building.Colony.Team, Position = building.Position,
                    Yaw = building.transform.eulerAngles.y, Progress = building.Progress, Health = building.Health
                });
            }
            data.Buildings = buildings.ToArray();

            var units = new List<UnitData>();
            foreach (Unit unit in game.Units.Units)
            {
                if (!unit.Alive) continue;
                units.Add(new UnitData
                {
                    Kind = (int)unit.Type.Kind, Team = unit.Owner.Team, Position = unit.Position, Yaw = unit.transform.eulerAngles.y,
                    Health = unit.Health, Stance = unit.Fighter != null ? (int)unit.Fighter.Stance : 0
                });
            }
            data.Units = units.ToArray();

            data.Nodes = new int[game.Buildings.Nodes.Count];
            for (int i = 0; i < data.Nodes.Length; i++) data.Nodes[i] = game.Buildings.Nodes[i].Amount;
            return data;
        }

        static ColonyData CaptureColony(GameBootstrap game, Colony colony)
        {
            FactionRecord record = game.Match.Record(colony);
            AiPlayer ai = null;
            foreach (AiPlayer player in game.Ais) if (player.Colony == colony) ai = player;
            var data = new ColonyData
            {
                Seat = colony.Seat, Faction = (int)colony.Faction, Personality = ai != null ? (int)ai.Personality : -1, Defeated = colony.Defeated,
                Stock = new int[Cost.Kinds],
                TowerHeld = record.TowerHeld, IceHeld = record.IceHeld, TowerStage = record.TowerStage,
                Trained = record.Trained, Lost = record.Lost, Kills = record.Kills,
                BuildingsBuilt = record.BuildingsBuilt, BuildingsLost = record.BuildingsLost, ValueDestroyed = record.ValueDestroyed,
            };
            for (int i = 0; i < Cost.Kinds; i++) data.Stock[i] = colony.Stock((ResourceKind)i);
            colony.Research.Export(out data.Done, out data.Progress, out data.Queue);
            return data;
        }

        // ---- Restore ----

        /// <summary>Settings of the save, before the colonies are founded.</summary>
        public static void ApplySettings()
        {
            Data data = Pending;
            MatchSettings.Difficulty = (Difficulty)data.Difficulty;
            MatchSettings.Personality = data.Personality >= 0 ? (Personality)data.Personality : (Personality?)null;
            MatchSettings.PlayerFaction = (Faction)data.PlayerFaction;
            MatchSettings.Sandstorms = data.Sandstorms;
            MatchSettings.LargeMap = data.LargeMap;
            MatchSettings.PlentyResources = data.PlentyResources;
            MatchSettings.SolarStorms = data.SolarStorms;
            for (int i = 0; i < data.Paths.Length && i < MatchSettings.PathCount; i++) MatchSettings.Set((VictoryPath)i, data.Paths[i]);
            // Older saves know two players: you and the AI
            for (int i = 0; i < MatchSettings.MaxSeats; i++)
            {
                Seat seat = MatchSettings.Seats[i];
                SeatData saved = data.Seats != null && i < data.Seats.Length ? data.Seats[i] : null;
                seat.Kind = saved != null ? (SeatKind)saved.Kind : i == 0 ? SeatKind.Human : i == 1 ? SeatKind.Ai : SeatKind.Closed;
                seat.Team = saved != null ? saved.Team : i + 1;
                if (saved != null) seat.Difficulty = (Difficulty)saved.Difficulty;
            }
            if (MatchSettings.Seats[1].Kind == SeatKind.Closed) MatchSettings.Seats[1].Kind = SeatKind.Ai;
            for (int c = 0; c < data.Colonies.Length; c++)
            {
                ColonyData colony = data.Colonies[c];
                int seat = colony.Seat >= 0 ? colony.Seat : c;
                if (seat <= 0) continue;
                if (colony.Faction >= 0) MatchSettings.Seats[seat].Faction = (Faction)colony.Faction;
                if (colony.Personality >= 0) MatchSettings.Seats[seat].Personality = (Personality)colony.Personality;
            }
        }

        /// <summary>The alliances and the players already out, before the AIs wake (stage 9).</summary>
        public static void RestoreAlliances(GameBootstrap game)
        {
            Data data = Pending;
            if (data == null) return;
            for (int c = 0; c < data.Colonies.Length && c < game.Colonies.Count; c++) game.Colonies[c].Defeated = data.Colonies[c].Defeated;
            if (data.Alliances == null) return;
            foreach (int pair in data.Alliances)
            {
                // Pairs are counted in the seat count of the save: four before stage 10, eight since
                int per = data.Seats != null && data.Seats.Length > 0 ? data.Seats.Length : MatchSettings.MaxSeats;
                int a = pair / per, b = pair % per;
                if (a < game.Colonies.Count && b < game.Colonies.Count) Diplomacy.SetTeam(game.Colonies[a], game.Colonies[b]);
            }
        }

        static Colony Owner(GameBootstrap game, int team) => team >= 0 && team < game.Colonies.Count ? game.Colonies[team] : null;

        /// <summary>Puts the saved buildings and units on the map; returns the player's Command Center.</summary>
        public static Building Spawn(GameBootstrap game)
        {
            Data data = Pending;
            Building center = null;
            foreach (BuildingData saved in data.Buildings)
            {
                Colony owner = Owner(game, saved.Team);
                if (owner == null) continue;
                BuildingType type = BuildingType.Get((BuildingKind)saved.Kind);
                Building building = game.Buildings.Create(type, saved.Position, saved.Yaw, saved.Progress >= 1f, owner);
                if (building == null) continue;
                building.Restore(saved.Progress, saved.Health);
                if (center == null && owner == game.Colony && type.Kind == BuildingKind.CommandCenter) center = building;
            }
            foreach (UnitData saved in data.Units)
            {
                Colony owner = Owner(game, saved.Team);
                if (owner == null) continue;
                Unit unit = game.Units.Spawn((UnitKind)saved.Kind, saved.Position, saved.Yaw, owner);
                if (unit == null) continue;
                if (saved.Health < unit.MaxHealth) unit.Hit(unit.MaxHealth - saved.Health, null, unit.Position);
                if (unit.Fighter != null) unit.Fighter.Stance = (Stance)saved.Stance;
            }
            return center;
        }

        /// <summary>Clock, day, stock, research, deposits and victory counters, once the match runs.</summary>
        public static void Finish(GameBootstrap game)
        {
            Data data = Pending;
            Pending = null;
            game.Match.Restore(data.Clock);
            DayCycle.SetForTest(data.DayTime);
            Weather.Advance(data.Clock);
            IReadOnlyList<Colony> colonies = game.Colonies;
            for (int c = 0; c < colonies.Count && c < data.Colonies.Length; c++)
            {
                Colony colony = colonies[c];
                ColonyData saved = data.Colonies[c];
                for (int i = 0; i < Cost.Kinds; i++) colony.Add((ResourceKind)i, saved.Stock[i] - colony.Stock((ResourceKind)i));
                colony.Research.Import(saved.Done, saved.Progress, saved.Queue);
                FactionRecord record = game.Match.Record(colony);
                record.TowerHeld = saved.TowerHeld;
                record.IceHeld = saved.IceHeld;
                record.TowerStage = saved.TowerStage;
                record.Trained = saved.Trained;
                record.Lost = saved.Lost;
                record.Kills = saved.Kills;
                record.BuildingsBuilt = saved.BuildingsBuilt;
                record.BuildingsLost = saved.BuildingsLost;
                record.ValueDestroyed = saved.ValueDestroyed;
            }
            for (int i = 0; i < data.Nodes.Length && i < game.Buildings.Nodes.Count; i++)
            {
                ResourceNode node = game.Buildings.Nodes[i];
                if (node.Amount > data.Nodes[i]) node.Take(node.Amount - data.Nodes[i]);
            }
        }
    }
}
