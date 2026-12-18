using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Applies the weather to the match: sight, pace and grounded drones in the dust, radiation in a solar storm,
    /// announcements for both colonies, and colonists who run for cover on their own and go back to work afterwards.
    /// </summary>
    public sealed class StormEffects : MonoBehaviour
    {
        const float Tick = 0.25f;

        GameBootstrap game;
        float elapsed;
        readonly HashSet<string> told = new HashSet<string>();
        readonly Dictionary<Colony, Storm> sheltered = new Dictionary<Colony, Storm>();
        readonly Dictionary<Unit, (ResourceNode node, Building site)> work = new Dictionary<Unit, (ResourceNode, Building)>();

        public void Initialize(GameBootstrap owner) => game = owner;

        void Update()
        {
            if (game == null || game.Match == null || game.Match.State != MatchState.Running) return;
            elapsed += Time.deltaTime;
            if (elapsed < Tick) return;
            float dt = elapsed;
            elapsed = 0f;
            Weather.Advance(game.Match.Clock);
            UpdateUnits(dt);
            UpdateBuildings();
            foreach (Colony colony in game.Colonies)
            {
                if (colony == null) continue;
                Announce(colony);
                TakeCover(colony);
            }
        }

        // ---- Units and buildings ----

        readonly List<Unit> exposed = new List<Unit>();

        void UpdateUnits(float dt)
        {
            float radiation = Weather.SolarStrength;
            // A copy: radiation can kill, and the dead leave the list
            exposed.Clear();
            exposed.AddRange(game.Units.Units);
            foreach (Unit unit in exposed)
            {
                if (!unit.Alive) continue;
                Vector3 position = unit.Position;
                unit.SightFactor = Weather.SightFactor(position);
                unit.StormPace = Weather.PaceFactor(position);
                if (unit.Type.Flies) unit.Grounded = Weather.Grounded(position);
                if (radiation > 0f && unit.Type.IsPerson && unit.Inside == null)
                {
                    float shield = unit.Owner.Research.Has(ResearchKind.RadiationShielding) ? 0.5f : 1f;
                    unit.Hit(unit.MaxHealth * Weather.SolarHarm / Weather.SolarSeconds * radiation * shield * dt, null, position);
                }
            }
        }

        void UpdateBuildings()
        {
            foreach (Colony colony in game.Colonies)
            {
                if (colony == null) continue;
                bool radar = colony.Research.Has(ResearchKind.WeatherRadar);
                foreach (Building building in colony.Buildings)
                {
                    // With the Weather Radar the Sensor Mast sees through the dust
                    bool clear = radar && building.Type.Kind == BuildingKind.SensorMast;
                    building.SightFactor = clear ? 1f : Weather.SightFactor(building.Position);
                }
            }
        }

        // ---- Announcements ----

        void Announce(Colony colony)
        {
            for (int i = 0; i < Weather.Storms.Count; i++)
            {
                Storm storm = Weather.Storms[i];
                float now = Weather.Now;
                bool sand = storm.Kind == StormKind.Sand;
                if (now >= storm.End)
                {
                    if (now - storm.End < 5f) Once(colony, i, "end", sand ? "The sandstorm has passed" : "The solar storm is over. Colonists go back to work", AlertKind.Info);
                }
                else if (now >= storm.Start)
                {
                    Once(colony, i, "start", sand ? "Sandstorm! Half sight and slow going in the dust, drones land, solar power drops"
                        : "Solar storm! Radiation outdoors, drones grounded, turrets offline", AlertKind.Warning);
                }
                else if (storm.Start - now <= Weather.Warning(storm.Kind, colony))
                {
                    string text = sand ? $"Sandstorm approaching from the {From(storm.Direction)}, reaches the base in about {Mathf.RoundToInt(Weather.ArrivalAt(storm, Home(colony)) - now)} seconds"
                        : $"Solar storm in {Mathf.RoundToInt(storm.Start - now)} seconds! Colonists head for cover";
                    Once(colony, i, "warn", text, AlertKind.Warning);
                }
            }
        }

        static Vector3 Home(Colony colony)
        {
            foreach (Building building in colony.Buildings)
            {
                if (building.Type.Kind == BuildingKind.CommandCenter) return building.Position;
            }
            return Vector3.zero;
        }

        void Once(Colony colony, int storm, string phase, string text, AlertKind kind)
        {
            if (told.Add($"{colony.Team}:{storm}:{phase}")) colony.Say(text, kind, null, 0f);
        }

        /// <summary>Compass side the wall comes from: it travels along its direction, so it comes from the opposite side.</summary>
        static string From(Vector3 direction)
        {
            Vector3 from = -direction;
            if (Mathf.Abs(from.x) > Mathf.Abs(from.z) * 2f) return from.x > 0f ? "east" : "west";
            if (Mathf.Abs(from.z) > Mathf.Abs(from.x) * 2f) return from.z > 0f ? "north" : "south";
            return (from.z > 0f ? "north" : "south") + (from.x > 0f ? "east" : "west");
        }

        // ---- Taking cover ----

        void TakeCover(Colony colony)
        {
            Storm coming = Weather.Active(StormKind.Solar) ?? Weather.Announced(StormKind.Solar, colony);
            sheltered.TryGetValue(colony, out Storm done);
            if (coming != null && coming != done)
            {
                sheltered[colony] = coming;
                SendInside(colony);
            }
            else if (coming == null && done != null && Weather.Now >= done.End)
            {
                sheltered.Remove(colony);
                SendBack(colony);
            }
        }

        /// <summary>Every colonist outdoors walks to the nearest Command Center, Habitat or Shelter that still has room.</summary>
        void SendInside(Colony colony)
        {
            var room = new Dictionary<Building, int>();
            foreach (Building building in colony.Buildings)
            {
                if (building.Alive && building.IsFinished && building.Type.Seats > 0) room[building] = building.Type.Seats - Riding.Riders(game.Units, building);
            }
            foreach (Unit unit in new List<Unit>(game.Units.Units))
            {
                if (unit.Owner != colony || !unit.Alive || unit.Type.Kind != UnitKind.Colonist || unit.Inside != null || unit.Boarding != null) continue;
                Building best = null;
                float nearest = float.MaxValue;
                foreach (KeyValuePair<Building, int> pair in room)
                {
                    if (pair.Value <= 0) continue;
                    float distance = pair.Key.EdgeDistance(unit.Position);
                    if (distance < nearest)
                    {
                        nearest = distance;
                        best = pair.Key;
                    }
                }
                if (best == null) continue;
                room[best]--;
                work[unit] = (unit.Worker.Node, unit.Worker.Site);
                unit.Board(best);
                unit.TakingCover = true;
            }
        }

        /// <summary>After the storm the colonists climb out and pick up the work they left.</summary>
        void SendBack(Colony colony)
        {
            foreach (Unit unit in new List<Unit>(game.Units.Units))
            {
                if (unit.Owner != colony || !unit.Alive || !unit.TakingCover) continue;
                unit.TakingCover = false;
                if (unit.Inside is Building building)
                {
                    float angle = Random.value * Mathf.PI * 2f;
                    unit.Leave(building.Position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (building.Type.OuterRadius + 1.6f));
                }
                else if (unit.Boarding != null) unit.Stop();
                if (!work.TryGetValue(unit, out var job)) continue;
                work.Remove(unit);
                if (job.site != null && job.site.Alive && !job.site.IsFinished) unit.Worker.Build(job.site, false);
                else if (job.node != null) unit.Worker.Gather(job.node);
            }
        }
    }
}
