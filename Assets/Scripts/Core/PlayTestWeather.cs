#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Stage 6: sandstorms and solar storms. Run with -weather.</summary>
    public sealed partial class PlayTest
    {
        IEnumerator WeatherTest()
        {
            Colony.Add(ResourceKind.Ice, 5000);
            Colony.Add(ResourceKind.Iron, 5000);
            Colony.Add(ResourceKind.Silicon, 5000);
            game.Hud.HideHelp();
            yield return StormPlan();
            yield return Sandstorm();
            yield return SolarStorm();
        }

        IEnumerator StormPlan()
        {
            MatchSettings.Sandstorms = MatchSettings.SolarStorms = true;
            Weather.Plan(game.Map.Seed);
            int sand = 0, solar = 0;
            foreach (Storm storm in Weather.Storms)
            {
                if (storm.Kind == StormKind.Sand) sand++;
                else solar++;
            }
            Check("A match plans two sandstorms and one solar storm", sand == 2 && solar == 1, $"{sand} sand, {solar} solar");
            Check("Storms keep out of the first nine minutes", Weather.Storms.Count > 0 && Weather.Storms[0].Start >= 540f, Weather.Storms.Count > 0 ? Weather.Storms[0].Start : 0f);
            MatchSettings.Sandstorms = false;
            Weather.Plan(game.Map.Seed);
            Check("Switched off sandstorms stay away", Weather.Storms.Count == 1 && Weather.Storms[0].Kind == StormKind.Solar, Weather.Storms.Count);
            MatchSettings.SolarStorms = false;
            Weather.Plan(game.Map.Seed);
            Check("Both switched off: a calm match", Weather.Storms.Count == 0, Weather.Storms.Count);
            MatchSettings.Sandstorms = MatchSettings.SolarStorms = true;
            Weather.Restart();
            Weather.Advance(game.Match.Clock);
            yield return null;
        }

        IEnumerator Sandstorm()
        {
            Vector3 spot = game.Map.OnGround(game.Map.Starts[0] + Toward(45f));
            Building solar = Make(BuildingType.SolarArray, spot + Toward(-14f));
            Building mast = Make(BuildingType.SensorMast, spot + Quaternion.Euler(0f, 90f, 0f) * Toward(16f));
            Unit runner = game.Units.Spawn(UnitKind.Rifleman, spot, 0f, Colony);
            Unit drone = game.Units.Spawn(UnitKind.ReconDrone, spot + Quaternion.Euler(0f, -90f, 0f) * Toward(8f), 0f, Colony);
            yield return Seconds(1f);
            float clearSolar = solar.Output;

            // Announcement first, the front still far away
            Weather.Advance(game.Match.Clock);
            Storm storm = Weather.Add(StormKind.Sand, game.Match.Clock + 20f, 30f);
            yield return Seconds(0.6f);
            Check("Sandstorm is announced with a countdown", Weather.Status(Colony) is string coming && coming.StartsWith("Sandstorm in"), Weather.Status(Colony));
            Check("Without the Weather Radar the warning comes a minute ahead", Mathf.Approximately(Weather.Warning(StormKind.Sand, Colony), Weather.SandWarning), Weather.Warning(StormKind.Sand, Colony));

            // Put the front just past the spot, then look at the rolling wall
            // The wall a few seconds before it reaches the spot, seen from outside
            storm.Start = game.Match.Clock - (Weather.ArrivalAt(storm, spot) - storm.Start) + 14f;
            Weather.Advance(game.Match.Clock);
            yield return LookAt(spot, 70f);
            yield return Fast(6f, 1f);
            yield return Shot("w01_sandstorm_front");

            storm.Start -= 35f;
            yield return Fast(4f, 1f);
            float sand = Weather.SandAt(spot);
            Check("Deep inside the dust", sand > 0.9f, sand);
            Check("Sight halves in the sandstorm", Mathf.Abs(runner.Sight - runner.Type.Sight * 0.5f) < 0.6f, $"{runner.Sight:0.0} of {runner.Type.Sight:0}");
            Check("Solar power drops in the dust", solar.Output < clearSolar * 0.2f, $"{clearSolar:0.0} -> {solar.Output:0.0}");
            Check("Drones land in the dust", drone.Grounded && drone.Altitude < 1f, $"grounded {drone.Grounded}, height {drone.Altitude:0.0}");
            Check("Status says sandstorm", Weather.Status(Colony) == "Sandstorm", Weather.Status(Colony));
            float mastSight = mast.Sight;
            Check("Sensor Mast is half blind without the radar", mastSight < mast.Type.Sight * 0.6f, mastSight);

            runner.MoveTo(runner.Position + Toward(-30f), float.MaxValue, false);
            yield return Seconds(1.2f);
            float pace = runner.Velocity.magnitude;
            Check("Units move a quarter slower", pace > runner.Type.Speed * 0.65f && pace < runner.Type.Speed * 0.82f, $"{pace:0.00} of {runner.Type.Speed:0.0}");
            yield return LookAt(spot, 30f);
            yield return Seconds(1f);
            yield return Shot("w02_inside_sandstorm");

            Colony.Research.GrantForTest(ResearchKind.WeatherRadar);
            yield return Seconds(0.6f);
            Check("With the Weather Radar the Sensor Mast sees through the dust", Mathf.Approximately(mast.Sight, mast.Type.Sight), mast.Sight);
            Check("The Weather Radar warns two minutes ahead", Mathf.Approximately(Weather.Warning(StormKind.Sand, Colony), Weather.RadarWarning), Weather.Warning(StormKind.Sand, Colony));

            // The wall moves on
            storm.Start -= 120f;
            yield return Fast(5f, 1f);
            Check("Sight comes back behind the storm", Mathf.Approximately(runner.Sight, runner.Type.Sight), runner.Sight);
            yield return Seconds(3f);
            Check("Drones take off again", !drone.Grounded && drone.Altitude > 4f, drone.Altitude);
            Weather.Restart();
            Weather.Advance(game.Match.Clock);
            Clear(new List<Unit> { runner, drone });
        }

        IEnumerator SolarStorm()
        {
            Building center = null;
            foreach (Building building in Colony.Buildings)
            {
                if (building.Type.Kind == BuildingKind.CommandCenter) center = building;
            }
            Vector3 home = center.Position;
            // Colonists at work around the base
            var colonists = new List<Unit>();
            foreach (Unit unit in game.Units.Units)
            {
                if (unit.Owner == Colony && unit.Type.Kind == UnitKind.Colonist) colonists.Add(unit);
            }
            while (colonists.Count < 6) colonists.Add(game.Units.Spawn(UnitKind.Colonist, home + Toward(14f) + Random.insideUnitSphere * 3f, 0f, Colony));
            foreach (Unit colonist in colonists)
            {
                ResourceNode node = NearestNode(colonist.Position);
                if (node != null) colonist.Worker.Gather(node);
            }
            Building turret = Make(BuildingType.GunTurret, home + Toward(28f));
            Make(BuildingType.SolarArray, home + Toward(28f) + Quaternion.Euler(0f, 90f, 0f) * Toward(8f));
            Unit drone = game.Units.Spawn(UnitKind.StrikeDrone, home + Toward(20f), 0f, Colony);
            Unit shielded = game.Units.Spawn(UnitKind.Rifleman, home + Toward(34f), 0f, Colony);
            Unit bare = game.Units.Spawn(UnitKind.Rifleman, Arena(80f), 0f, game.Enemy);
            bare.Fighter.Stance = Stance.HoldPosition;
            Colony.Research.GrantForTest(ResearchKind.RadiationShielding);
            yield return Seconds(3f);

            Storm storm = Weather.Add(StormKind.Solar, game.Match.Clock + 20f);
            yield return Seconds(0.8f);
            Check("Solar storm is announced", Weather.Status(Colony) is string coming && coming.StartsWith("Solar storm in"), Weather.Status(Colony));
            int running = colonists.FindAll(u => u.TakingCover).Count;
            Check("Colonists run for cover on their own", running == colonists.Count, $"{running} of {colonists.Count}");
            yield return LookAt(home + Toward(10f), 50f);
            yield return Fast(19f, 2f);
            int inside = colonists.FindAll(u => u.Inside != null).Count;
            Check("Colonists wait inside", inside == colonists.Count, $"{inside} of {colonists.Count}, inside the center {MarsGame.Riding.Riders(game.Units, center)}");

            float shieldedBefore = shielded.Health, bareBefore = bare.Health;
            var colonistHealth = colonists.ConvertAll(u => u.Health);
            yield return Fast(4f, 1f);
            Check("Solar storm has begun", Weather.Blackout, Weather.Status(Colony));
            Check("Turrets shut down", !turret.GetComponent<Turret>().Powered, "");
            yield return Seconds(1f);
            yield return LookAt(home + Toward(26f), 40f);
            yield return Seconds(2.5f);
            yield return Shot("w03_solar_storm");
            Check("Aurora light over the land", StormView.Aurora > 0.8f, StormView.Aurora);
            yield return LookAt(home + Toward(26f), 9f);
            yield return Seconds(1.5f);
            yield return Shot("w04_solar_storm_close");
            Check("Drones land in the solar storm", drone.Grounded && drone.Altitude < 1.5f, drone.Altitude);
            yield return Fast(storm.End - game.Match.Clock - 3f, 3f);
            float shieldedLoss = (shieldedBefore - shielded.Health) / shielded.MaxHealth;
            float bareLoss = (bareBefore - bare.Health) / bare.MaxHealth;
            Check("Radiation hurts people outdoors", bareLoss > 0.25f && bareLoss < 0.42f, $"{bareLoss:P0} of their health");
            Check("Radiation Shielding halves the harm", Mathf.Abs(shieldedLoss - bareLoss * 0.5f) < 0.04f, $"{shieldedLoss:P0} against {bareLoss:P0}");
            bool unharmed = true;
            for (int i = 0; i < colonists.Count; i++) unharmed &= colonists[i].Health >= colonistHealth[i];
            Check("People inside are safe", unharmed, "");

            yield return Fast(6f, 2f);
            Check("Turrets work again after the storm", turret.GetComponent<Turret>().Powered, "");
            int outside = colonists.FindAll(u => u.Inside == null && !u.TakingCover).Count;
            Check("Colonists come out after the storm", outside == colonists.Count, $"{outside} of {colonists.Count}");
            yield return Fast(3f, 1f);
            int working = colonists.FindAll(u => u.Worker.Node != null || u.Worker.Site != null).Count;
            Check("Colonists go back to work", working == colonists.Count, $"{working} of {colonists.Count}");
            yield return Seconds(2f);
            Check("Drones fly again after the storm", !drone.Grounded && drone.Altitude > 4f, drone.Altitude);
            Clear(new List<Unit> { drone, shielded, bare });
        }

        ResourceNode NearestNode(Vector3 from)
        {
            ResourceNode best = null;
            float nearest = float.MaxValue;
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                if (node == null || node.Exhausted) continue;
                float distance = Vector3.Distance(node.Position, from);
                if (distance < nearest)
                {
                    nearest = distance;
                    best = node;
                }
            }
            return best;
        }
    }
}
#endif
