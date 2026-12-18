using System.Collections.Generic;

namespace MarsGame
{
    /// <summary>
    /// Every unit and building gets a number when it is made. Host and guest build the start of a match the same way,
    /// so the numbers agree; later ones the guest takes from the host's state.
    /// </summary>
    public static class NetIds
    {
        static int next;
        static int shadow = -1;
        static readonly Dictionary<int, Unit> units = new Dictionary<int, Unit>();
        static readonly Dictionary<int, Building> buildings = new Dictionary<int, Building>();

        /// <summary>The guest sets this before it makes a unit or building from the host's state.</summary>
        public static int? Forced;

        public static void Reset()
        {
            next = 0;
            shadow = -1;
            Forced = null;
            units.Clear();
            buildings.Clear();
        }

        static int Take()
        {
            if (Forced is int forced)
            {
                Forced = null;
                if (forced >= next) next = forced + 1;
                return forced;
            }
            // Made by the guest's own world only: numbers below zero, gone with the next state from the host
            if (NetSession.Shadow) return --shadow;
            return next++;
        }

        public static int Register(Unit unit)
        {
            int id = Take();
            units[id] = unit;
            return id;
        }

        public static int Register(Building building)
        {
            int id = Take();
            buildings[id] = building;
            return id;
        }

        public static Unit Unit(int id) => id >= 0 && units.TryGetValue(id, out Unit unit) && unit != null ? unit : null;

        public static Building Building(int id) => id >= 0 && buildings.TryGetValue(id, out Building building) && building != null ? building : null;

        public static void Forget(Unit unit) { if (unit != null) units.Remove(unit.NetId); }

        public static void Forget(Building building) { if (building != null) buildings.Remove(building.NetId); }
    }
}
