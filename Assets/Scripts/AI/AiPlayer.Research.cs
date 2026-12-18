using UnityEngine;

namespace MarsGame
{
    /// <summary>The opponent's research in its Command Center, entries picked by personality.</summary>
    public sealed partial class AiPlayer
    {
        static readonly ResearchKind[] AggressiveOrder =
        {
            ResearchKind.WeaponCalibration, ResearchKind.InfantryArmour, ResearchKind.Speciality1, ResearchKind.VehiclePlating,
            ResearchKind.DrillBits, ResearchKind.Speciality2,
        };

        static readonly ResearchKind[] EconomicOrder =
        {
            ResearchKind.DrillBits, ResearchKind.EfficientElectrolysis, ResearchKind.CarryingFrames, ResearchKind.AtmosphereProcessing,
            ResearchKind.PrefabModules, ResearchKind.RootStock, ResearchKind.BatteryChemistry,
            ResearchKind.WeaponCalibration, ResearchKind.InfantryArmour, ResearchKind.Speciality1,
        };

        static readonly ResearchKind[] DefensiveOrder =
        {
            ResearchKind.InfantryArmour, ResearchKind.BatteryChemistry, ResearchKind.DrillBits,
            ResearchKind.VehiclePlating, ResearchKind.Speciality2, ResearchKind.WeaponCalibration, ResearchKind.Speciality1,
        };

        /// <summary>Match time of the next look at the research plan.</summary>
        float nextStudy;

        /// <summary>What the next research costs while the opponent saves for it; troops leave that much in stock.</summary>
        Cost? researchReserve;

        /// <summary>Since when the opponent saves for research; it gives up after ReserveSeconds (no silicon coming in).</summary>
        float reserveSince = -1f;

        const float ReserveSeconds = 120f;

        /// <summary>Research starts once the first military buildings stand.</summary>
        bool ResearchReady => Find(BuildingKind.VehicleFactory, true) != null && match.Clock > profile.FirstAttack * 0.55f;

        /// <summary>Keeps every Command Center busy: orders the next entry of its plan, or any open entry once the plan is through.</summary>
        void Study()
        {
            if (!profile.Researches || !ResearchReady || threat != null)
            {
                researchReserve = null;
                if (threat == null || me.Stock(ResourceKind.Iron) < 300 || !profile.Researches || !ResearchReady) return;
            }
            // Study runs once per think, not every frame: the pause is measured on the match clock
            if (match.Clock < nextStudy) return;
            ResearchBook book = me.Research;
            int busy = book.Queue.Count;
            foreach (Building building in me.Buildings)
            {
                if (building.Type.Kind == BuildingKind.CommandCenter && building.IsFinished && book.WorkOf(building) != null) busy++;
            }
            if (busy >= FinishedLabs())
            {
                researchReserve = null;
                return;
            }
            nextStudy = match.Clock + profile.Hesitation * 2f + 3f;
            ResearchKind? next = NextEntry(book);
            if (next == null)
            {
                // Saves for the planned entry instead of spending everything on troops, but not forever
                ResearchKind? wanted = Wanted(book);
                if (wanted == null || (reserveSince >= 0f && match.Clock - reserveSince > ReserveSeconds))
                {
                    // Waited long enough for the planned entry: something it can pay for now instead
                    researchReserve = null;
                    reserveSince = -1f;
                    nextStudy = match.Clock + ReserveSeconds;
                    ResearchKind? any = Affordable(book);
                    if (any.HasValue && book.Order(any.Value)) Plan = $"Researching {ResearchType.Get(any.Value).NameFor(me.Faction)}";
                    return;
                }
                if (researchReserve == null) reserveSince = match.Clock;
                researchReserve = book.CostOf(ResearchType.Get(wanted.Value));
                return;
            }
            researchReserve = null;
            reserveSince = -1f;
            Cost cost = book.CostOf(ResearchType.Get(next.Value));
            // Research must not delay the next building the opponent is saving for
            if (savingFor != null && me.Stock(ResourceKind.Iron) - cost.Iron < savingFor.Cost.Iron) return;
            if (book.Order(next.Value)) Plan = $"Researching {ResearchType.Get(next.Value).NameFor(me.Faction)}";
        }

        int FinishedLabs()
        {
            int labs = 0;
            foreach (Building building in me.Buildings) labs += building.Type.Kind == BuildingKind.CommandCenter && building.IsFinished ? 1 : 0;
            return labs;
        }

        /// <summary>Any open entry it can pay for, cheapest first.</summary>
        ResearchKind? Affordable(ResearchBook book)
        {
            ResearchKind? best = null;
            int cheapest = int.MaxValue;
            foreach (ResearchType type in ResearchType.All)
            {
                if (type.Kind == ResearchKind.AtmosphereProcessing && !MatchSettings.IsOn(VictoryPath.Terraforming)) continue;
                Cost cost = book.CostOf(type);
                if (book.StateOf(type.Kind) != ResearchState.Available || !me.CanAfford(cost) || cost.Total >= cheapest) continue;
                cheapest = cost.Total;
                best = type.Kind;
            }
            return best;
        }

        /// <summary>The entry the plan wants next, affordable or not.</summary>
        ResearchKind? Wanted(ResearchBook book)
        {
            foreach (ResearchKind kind in PlanOrder())
            {
                if (kind == ResearchKind.AtmosphereProcessing && !MatchSettings.IsOn(VictoryPath.Terraforming)) continue;
                if (book.StateOf(kind) == ResearchState.Available) return kind;
            }
            return null;
        }

        ResearchKind[] PlanOrder() => profile.Personality switch
        {
            Personality.Aggressive => AggressiveOrder,
            Personality.Economic => EconomicOrder,
            _ => DefensiveOrder,
        };

        ResearchKind? NextEntry(ResearchBook book)
        {
            ResearchKind[] order = profile.Personality switch
            {
                Personality.Aggressive => AggressiveOrder,
                Personality.Economic => EconomicOrder,
                _ => DefensiveOrder,
            };
            foreach (ResearchKind kind in order)
            {
                if (kind == ResearchKind.AtmosphereProcessing && !MatchSettings.IsOn(VictoryPath.Terraforming)) continue;
                ResearchState state = book.StateOf(kind);
                if (state == ResearchState.Available) return me.CanAfford(book.CostOf(ResearchType.Get(kind))) ? kind : (ResearchKind?)null;
            }
            foreach (ResearchType type in ResearchType.All)
            {
                if (book.StateOf(type.Kind) == ResearchState.Available && me.CanAfford(book.CostOf(type))) return type.Kind;
            }
            return null;
        }

        /// <summary>Researched heavy units join the mix; the speciality stays one at a time per factory anyway.</summary>
        UnitKind? HeavyChoice()
        {
            ResearchBook book = me.Research;
            float roll = Random.value;
            if (me.Faction == Faction.SolarUnion && book.Unlocked(UnitKind.SiegeTank) && roll < 0.25f) return UnitKind.SiegeTank;
            if (me.Faction == Faction.Tharsis && book.Unlocked(UnitKind.SecurityMech) && roll < 0.3f && seenKinds[0] >= seenKinds[2]) return UnitKind.SecurityMech;
            if (book.Unlocked(UnitKind.ArtilleryRover) && Random.value < (profile.Personality == Personality.Fortress ? 0.2f : 0.3f)) return UnitKind.ArtilleryRover;
            return null;
        }

        /// <summary>The Drone Hangar: swarms against vehicles for the Tharsis, strike drones otherwise.</summary>
        UnitKind DroneChoice()
        {
            ResearchBook book = me.Research;
            if (me.Faction == Faction.Tharsis && book.Unlocked(UnitKind.DroneSwarm) && (seenKinds[2] > 0f || Random.value < 0.4f)) return UnitKind.DroneSwarm;
            return book.Unlocked(UnitKind.StrikeDrone) ? UnitKind.StrikeDrone : UnitKind.ReconDrone;
        }

        /// <summary>Barracks extras: a Sniper now and then against infantry.</summary>
        UnitKind? InfantryExtra()
        {
            if (seenKinds[0] > seenKinds[2] && Random.value < 0.15f) return UnitKind.Sniper;
            return null;
        }

        /// <summary>A hangar for strike drones once the army has a factory and the first attack draws near.</summary>
        bool WantsHangar() => Count(BuildingKind.DroneHangar) == 0 && Find(BuildingKind.VehicleFactory, true) != null && match.Clock > profile.FirstAttack * 0.8f;
    }
}
