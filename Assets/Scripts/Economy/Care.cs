using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Healing and repair of one faction: Med Bay and Repair Bay at their location,
    /// and Field Rations everywhere.
    /// </summary>
    public static class Care
    {
        const float RationRate = 0.3f;

        public static void Tick(Colony colony, UnitManager units, float dt)
        {
            bool rations = colony.Research.Healing;
            foreach (Unit patient in units.Units)
            {
                if (patient.Owner != colony || !patient.Alive || patient.Health >= patient.MaxHealth) continue;
                float rate = rations && patient.Type.IsPerson ? RationRate : 0f;
                foreach (Building building in colony.Buildings)
                {
                    BuildingType type = building.Type;
                    if (type.CareRate <= 0f || !building.IsFinished || !building.Alive) continue;
                    if (type.CaresForVehicles != !patient.Type.IsPerson) continue;
                    if (building.EdgeDistance(patient.Position) > type.CareRadius) continue;
                    rate += type.CareRate * building.Efficiency;
                    building.Caring = Time.time;
                    building.CarePoint = patient.Position;
                }
                if (rate > 0f) patient.Heal(rate * dt);
            }
        }
    }
}
