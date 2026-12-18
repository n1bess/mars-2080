using UnityEngine;

namespace MarsGame
{
    public enum DamageKind { Pistol, Rifle, Cannon, Rocket, Sniper, Shell, Missile }

    public enum ArmorKind { Person, Vehicle, Building, Drone }

    /// <summary>Weapon of a unit or turret. All values are starting points for tuning.</summary>
    public sealed class Weapon
    {
        // Counter principle: share of damage per weapon class (row) against people, vehicles, buildings and drones.
        // 0 means the weapon cannot aim at that kind at all, like artillery at drones
        static readonly float[,] Factors =
        {
            { 1f, 0.25f, 0.15f, 0.5f },
            { 1f, 0.3f, 0.2f, 1.2f },
            { 1.25f, 0.6f, 0.45f, 0.4f },
            { 0.25f, 1.5f, 0.8f, 0.35f },
            { 2.2f, 0.2f, 0.1f, 0.6f },
            { 0.9f, 0.7f, 2.2f, 0f },
            { 0.3f, 1.2f, 0.6f, 1.6f },
        };

        public string Name;
        public DamageKind Kind;
        public float Damage;
        public float Range;
        public float Cooldown;

        /// <summary>Projectile flight speed; 0 hits instantly.</summary>
        public float ProjectileSpeed;

        /// <summary>Radius in which an explosion also hits neighbours.</summary>
        public float Splash;

        /// <summary>Closest distance it can shoot at; artillery cannot hit what stands next to it.</summary>
        public float MinRange;

        /// <summary>Seconds of spinning up or bracing before the first shot.</summary>
        public float Windup;

        /// <summary>Extra factor against buildings, for the Siege Tank.</summary>
        public float BuildingBonus = 1f;

        /// <summary>Extra factor against drones, for the Gun Turret (cannons are otherwise poor against them).</summary>
        public float DroneBonus = 1f;

        /// <summary>Factor against people, for the Siege Tank (its shell is made for walls, not for soldiers).</summary>
        public float PersonBonus = 1f;

        public float Against(ArmorKind armor) => Damage * Factors[(int)Kind, (int)armor]
            * (armor == ArmorKind.Building ? BuildingBonus : armor == ArmorKind.Drone ? DroneBonus : armor == ArmorKind.Person ? PersonBonus : 1f);

        public bool CanHit(ArmorKind armor) => Factors[(int)Kind, (int)armor] > 0f;

        public Color TracerColor => Kind switch
        {
            DamageKind.Pistol => new Color(0.55f, 0.85f, 1.6f, 1f),
            DamageKind.Rifle or DamageKind.Sniper => new Color(0.6f, 0.9f, 1.7f, 1f),
            _ => new Color(1.7f, 0.85f, 0.35f, 1f)
        };

        public static readonly Weapon Pistol = new Weapon { Name = "Rail pistol", Kind = DamageKind.Pistol, Damage = 3f, Range = 9f, Cooldown = 1.3f };
        public static readonly Weapon Rifle = new Weapon { Name = "Rail rifle", Kind = DamageKind.Rifle, Damage = 7f, Range = 14f, Cooldown = 0.9f };
        public static readonly Weapon Rockets = new Weapon { Name = "Rocket launcher", Kind = DamageKind.Rocket, Damage = 45f, Range = 16f, Cooldown = 3.4f, ProjectileSpeed = 24f, Splash = 1.2f };
        public static readonly Weapon LightGun = new Weapon { Name = "Light gun", Kind = DamageKind.Cannon, Damage = 3f, Range = 13f, Cooldown = 0.55f };
        public static readonly Weapon Autocannon = new Weapon { Name = "Twin autocannon", Kind = DamageKind.Cannon, Damage = 9f, Range = 16f, Cooldown = 0.65f };
        public static readonly Weapon TurretGun = new Weapon { Name = "Turret gun", Kind = DamageKind.Cannon, Damage = 8f, Range = 19f, Cooldown = 0.5f, DroneBonus = 1.75f };
        public static readonly Weapon SniperRifle = new Weapon { Name = "Long rail rifle", Kind = DamageKind.Sniper, Damage = 24f, Range = 26f, Cooldown = 3.2f };
        public static readonly Weapon Howitzer = new Weapon { Name = "Howitzer", Kind = DamageKind.Shell, Damage = 40f, Range = 34f, MinRange = 9f, Cooldown = 4.5f, ProjectileSpeed = 30f, Splash = 3f, Windup = 2.5f };
        public static readonly Weapon TurretMissiles = new Weapon { Name = "Missile pod", Kind = DamageKind.Missile, Damage = 30f, Range = 28f, Cooldown = 2.6f, ProjectileSpeed = 32f, Splash = 1f };
        public static readonly Weapon DroneMissiles = new Weapon { Name = "Micro missiles", Kind = DamageKind.Missile, Damage = 18f, Range = 12f, Cooldown = 2.2f, ProjectileSpeed = 36f };
        public static readonly Weapon SwarmZappers = new Weapon { Name = "Arc zappers", Kind = DamageKind.Missile, Damage = 7f, Range = 9f, Cooldown = 0.4f };
        public static readonly Weapon RotaryGun = new Weapon { Name = "Rotary gun", Kind = DamageKind.Cannon, Damage = 4f, Range = 15f, Cooldown = 0.18f, Windup = 0.8f };
        public static readonly Weapon SiegeCannon = new Weapon { Name = "Siege cannon", Kind = DamageKind.Shell, Damage = 70f, Range = 30f, MinRange = 10f, Cooldown = 5f, ProjectileSpeed = 26f, Splash = 2.5f, BuildingBonus = 2f, PersonBonus = 0.5f };
    }

    /// <summary>Anything that can be shot at: units and buildings.</summary>
    public interface ITarget
    {
        Colony Owner { get; }
        Vector3 Position { get; }

        /// <summary>Aim point for shots.</summary>
        Vector3 Center { get; }
        ArmorKind Armor { get; }
        bool Alive { get; }

        /// <summary>Teams that currently see the target, as a bit mask by team.</summary>
        int SeenBy { get; set; }

        /// <summary>Distance from a point to the target's edge.</summary>
        float EdgeDistance(Vector3 point);

        void Hit(float damage, Colony from, Vector3 source);
    }

    public static class Targets
    {
        /// <summary>Gone, destroyed or dead; also catches destroyed Unity objects.</summary>
        public static bool Gone(ITarget target) => target == null || (target as Object) == null || !target.Alive;

        /// <summary>Own and allied things, and whatever the colony or its allies see (allies share their view, stage 9).</summary>
        public static bool Visible(ITarget target, Colony viewer) =>
            Diplomacy.Allied(target.Owner, viewer) || (target.SeenBy & Diplomacy.SightMask(viewer)) != 0;
    }
}
