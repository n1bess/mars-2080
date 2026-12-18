using System;
using System.Collections.Generic;

namespace MarsGame
{
    public enum ResearchBranch { Supply, Industry, Military, Terraforming }

    public enum ResearchKind
    {
        EfficientElectrolysis, BatteryChemistry, FieldRations, ReactorShielding,
        DrillBits, CarryingFrames, PrefabModules, TradeContracts,
        InfantryArmour, VehiclePlating, WeaponCalibration, Speciality1, Speciality2,
        AtmosphereProcessing, RootStock, RadiationShielding, WeatherRadar
    }

    /// <summary>
    /// One research entry. None needs another one first; the strong ones cost more. Every Command Center researches
    /// one entry at a time; Seconds is the time it takes there. Only the faction specialities unlock units.
    /// </summary>
    public sealed class ResearchType
    {
        public ResearchKind Kind;
        public ResearchBranch Branch;
        public string Name;
        public string Description;
        public Cost Cost;
        public float Seconds;

        /// <summary>Row in the tree window, counted from the top of the branch.</summary>
        public int Row;

        ResearchType() { }

        public string NameFor(Faction faction) => Kind switch
        {
            ResearchKind.Speciality1 => faction == Faction.Tharsis ? "Drone Swarm" : "Siege Tank",
            ResearchKind.Speciality2 => faction == Faction.Tharsis ? "Security Mech" : "Mobile Outpost",
            _ => Name,
        };

        public string DescribeFor(Faction faction) => Kind switch
        {
            ResearchKind.Speciality1 => faction == Faction.Tharsis
                ? "Unlocks the Drone Swarm at the Drone Hangar: eight small drones, strong against vehicles"
                : "Unlocks the Siege Tank at the Vehicle Factory: slow, very strong against buildings",
            ResearchKind.Speciality2 => faction == Faction.Tharsis
                ? "Unlocks the Security Mech at the Vehicle Factory: a robot dog with a rotary gun, strong against infantry"
                : "Unlocks the Mobile Outpost at the Vehicle Factory: unfolds into a forward base with power and a drop-off point",
            _ => Description,
        };

        static ResearchType Make(ResearchKind kind, ResearchBranch branch, int row, string name, string description, Cost cost, float seconds) =>
            new ResearchType { Kind = kind, Branch = branch, Row = row, Name = name, Description = description, Cost = cost, Seconds = seconds };

        public static readonly ResearchType[] All =
        {
            Make(ResearchKind.EfficientElectrolysis, ResearchBranch.Supply, 0, "Efficient Electrolysis", "Electrolyzers make 30 % more oxygen", new Cost(0, 60, 60), 45f),
            Make(ResearchKind.BatteryChemistry, ResearchBranch.Supply, 1, "Battery Chemistry", "Battery Banks store twice as much power", new Cost(0, 75, 75), 50f),
            Make(ResearchKind.FieldRations, ResearchBranch.Supply, 2, "Field Rations", "People heal slowly everywhere", new Cost(0, 90, 90), 50f),
            Make(ResearchKind.ReactorShielding, ResearchBranch.Supply, 3, "Reactor Shielding", "Reactors no longer explode when destroyed", new Cost(0, 105, 105), 60f),

            Make(ResearchKind.DrillBits, ResearchBranch.Industry, 0, "Drill Bits", "Mining is 20 % faster", new Cost(0, 60, 60), 40f),
            Make(ResearchKind.CarryingFrames, ResearchBranch.Industry, 1, "Carrying Frames", "Workers carry 40 % more on a bigger frame", new Cost(0, 120, 120), 60f),
            Make(ResearchKind.PrefabModules, ResearchBranch.Industry, 2, "Prefab Modules", "Construction is 25 % faster", new Cost(0, 105, 105), 50f),
            Make(ResearchKind.TradeContracts, ResearchBranch.Industry, 3, "Trade Contracts", "The Supply Pad trades at better rates", new Cost(0, 130, 130), 60f),

            Make(ResearchKind.InfantryArmour, ResearchBranch.Military, 0, "Infantry Armour", "People take 25 % less damage. Chest and shoulder armour", new Cost(0, 100, 140), 75f),
            Make(ResearchKind.VehiclePlating, ResearchBranch.Military, 1, "Vehicle Plating", "Vehicles take 25 % less damage. Armour plates and side skirts", new Cost(0, 160, 140), 75f),
            Make(ResearchKind.WeaponCalibration, ResearchBranch.Military, 2, "Weapon Calibration", "All weapons deal 20 % more damage. Scopes and longer barrels", new Cost(0, 200, 200), 90f),
            Make(ResearchKind.Speciality1, ResearchBranch.Military, 3, "Speciality I", "", new Cost(0, 200, 300), 110f),
            Make(ResearchKind.Speciality2, ResearchBranch.Military, 4, "Speciality II", "", new Cost(0, 260, 300), 110f),

            Make(ResearchKind.AtmosphereProcessing, ResearchBranch.Terraforming, 0, "Atmosphere Processing", "Unlocks the Terraforming Tower", new Cost(0, 280, 280), 90f),
            Make(ResearchKind.RootStock, ResearchBranch.Terraforming, 1, "Root Stock", "The Terraforming Tower builds 30 % faster", new Cost(0, 210, 210), 75f),
            Make(ResearchKind.RadiationShielding, ResearchBranch.Terraforming, 2, "Radiation Shielding", "People outdoors take half the radiation damage of solar storms", new Cost(0, 120, 120), 60f),
            Make(ResearchKind.WeatherRadar, ResearchBranch.Terraforming, 3, "Weather Radar", "Sandstorms are announced two minutes ahead instead of one, Sensor Masts see through the dust", new Cost(0, 120, 120), 60f),
        };

        public static ResearchType Get(ResearchKind kind) => All[(int)kind];

        public static IEnumerable<ResearchType> InBranch(ResearchBranch branch)
        {
            foreach (ResearchType type in All)
            {
                if (type.Branch == branch) yield return type;
            }
        }

        public static string Describe(ResearchBranch branch) => branch switch
        {
            ResearchBranch.Supply => "Supply",
            ResearchBranch.Industry => "Industry",
            ResearchBranch.Military => "Military",
            _ => "Terraforming",
        };
    }
}
