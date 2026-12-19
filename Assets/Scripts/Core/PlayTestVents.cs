#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Before 1.0: steam vents on many maps of every kind. Each map must have vents, as many for every player,
    /// and on each vent a Geothermal Plant must fit and the colonists must be able to walk to it.
    /// </summary>
    public sealed partial class PlayTest
    {
        const int VentMapsPerKind = 20;

        IEnumerator VentCheck()
        {
            var seeds = new System.Random(2080);
            (string name, int players, bool large)[] kinds =
            {
                ("small map, two players", 2, false),
                ("large map, two players", 2, true),
                ("corner map, four players", 4, true),
                ("huge map, eight players", 8, true),
            };
            foreach ((string name, int players, bool large) in kinds)
            {
                int maps = 0, vents = 0, noVents = 0, uneven = 0;
                var unplaceable = new List<string>();
                var unreachable = new List<string>();
                for (int i = 0; i < VentMapsPerKind; i++)
                {
                    yield return LoadVentMap(players, large, seeds.Next(1, 100000));
                    if (game == null) break;
                    maps++;
                    List<Vector3> found = game.Map.Vents;
                    vents += found.Count;
                    if (found.Count == 0) noVents++;
                    if (found.Count % game.Map.Starts.Count != 0) uneven++;
                    Colony owner = game.Colony;
                    owner.Research.GrantForTest(ResearchKind.AtmosphereProcessing);
                    Vector3 exit = game.Map.Starts[0] + Scenery.FacingCenter(game.Map.Starts[0]) * Vector3.forward * 16f;
                    foreach (Vector3 vent in found)
                    {
                        string where = $"map {game.Map.Seed} at ({vent.x:0}, {vent.z:0})";
                        if (!FitsSomeWay(vent, owner, out string why)) unplaceable.Add($"{where}: {why}");
                        if (!Reachable(vent, exit)) unreachable.Add(where);
                    }
                    report.Add($"INFO   {name}, map {game.Map.Seed}: {found.Count} vents");
                }
                Check($"{name}: every map has vents", maps == VentMapsPerKind && noVents == 0, $"{maps} maps, {noVents} without vents");
                Check($"{name}: as many vents for every player", uneven == 0, $"{uneven} maps uneven");
                Check($"{name}: a Geothermal Plant fits on every vent", unplaceable.Count == 0,
                    $"{vents - unplaceable.Count} of {vents}" + (unplaceable.Count > 0 ? "; " + string.Join("; ", unplaceable.GetRange(0, Mathf.Min(5, unplaceable.Count))) : ""));
                Check($"{name}: colonists reach every vent", unreachable.Count == 0,
                    $"{vents - unreachable.Count} of {vents}" + (unreachable.Count > 0 ? "; " + string.Join("; ", unreachable.GetRange(0, Mathf.Min(5, unreachable.Count))) : ""));
            }
        }

        /// <summary>A new match on the map from this seed, with the seats and size given.</summary>
        IEnumerator LoadVentMap(int players, bool large, int seed)
        {
            Seat[] seats = MatchSettings.Seats;
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i].Kind = i == 0 ? SeatKind.Human : i < players ? SeatKind.Ai : SeatKind.Closed;
                seats[i].Team = i + 1;
            }
            MatchSettings.LargeMap = large;
            GameBootstrap old = game;
            GameBootstrap.RequestMap(seed);
            game.StartNewMap();
            float start = Time.realtimeSinceStartup;
            game = null;
            while (game == null || game == old)
            {
                game = FindAnyObjectByType<GameBootstrap>();
                if (Time.realtimeSinceStartup - start > 60f)
                {
                    Check("A new map loads", false, $"seed {seed}");
                    game = null;
                    yield break;
                }
                yield return null;
            }
            yield return Seconds(1f);
        }

        /// <summary>The plant fits on the vent in one of eight directions; otherwise the first reason.</summary>
        bool FitsSomeWay(Vector3 vent, Colony owner, out string why)
        {
            why = null;
            for (int i = 0; i < 8; i++)
            {
                if (game.Buildings.CanPlace(BuildingType.GeothermalPlant, vent, i * 45f, out string reason, owner)) return true;
                why ??= reason;
            }
            return false;
        }

        /// <summary>Some ground right beside the plant can be walked to from the first base.</summary>
        static bool Reachable(Vector3 vent, Vector3 exit)
        {
            float reach = BuildingType.GeothermalPlant.OuterRadius + 2f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Vector3 beside = vent + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * reach;
                if (NavigationMap.TryFindGround(beside, 2f, out Vector3 ground) && NavigationMap.AreConnected(exit, ground)) return true;
            }
            return false;
        }
    }
}
#endif
