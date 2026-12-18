using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>Collects all materials, models and UI files so they safely end up in the finished game.</summary>
    [CreateAssetMenu(menuName = "Mars/Game Assets")]
    public sealed class GameAssets : ScriptableObject
    {
        public Material TerrainMaterial;
        public Material ModelMaterial;
        public Material RockMaterial;
        public Material SelectionMaterial;
        public Material MarkerMaterial;
        public Material DustMaterial;
        public Material ArtMaterial;
        public Material GlassMaterial;
        public Material GhostMaterial;
        public Material SparkMaterial;
        public Material ChipMaterial;
        public Material GroundMarkMaterial;
        public GameObject ColonistModel;
        public GameObject RiflemanModel;
        public GameObject RocketTrooperModel;
        public GameObject RoverModel;
        public GameObject CombatRoverModel;
        public GameObject ScaffoldModel;
        public GameObject DepositsModel;
        public GameObject[] BuildingModels;
        public Texture2D[] BuildingIcons;
        public Texture2D[] UnitIcons;

        /// <summary>Models of the stage 5 units, indexed by UnitKind; the older units keep their own fields.</summary>
        public GameObject[] UnitModels;
        public PanelSettings PanelSettings;

        [System.NonSerialized] System.Collections.Generic.Dictionary<Colony, Material> colonyArt;
        [System.NonSerialized] Material wreckArt;

        /// <summary>Surface in the team colour and the faction skin of a colony.</summary>
        public Material ArtFor(Colony owner)
        {
            if (owner == null) return ArtMaterial;
            colonyArt ??= new System.Collections.Generic.Dictionary<Colony, Material>();
            if (!colonyArt.TryGetValue(owner, out Material art) || art == null)
            {
                art = new Material(ArtMaterial) { name = owner.IsPlayer ? "Art Player" : "Art Enemy" };
                art.SetColor("_TeamColor", owner.Color);
                FactionLook.Apply(art, owner.Faction);
                colonyArt[owner] = art;
            }
            return art;
        }

        /// <summary>Puts a colony's shared surface into its current faction skin.</summary>
        public void RefreshLook(Colony owner) => FactionLook.Apply(ArtFor(owner), owner.Faction);

        /// <summary>Burnt-out surface for wrecks.</summary>
        public Material WreckMaterial
        {
            get
            {
                if (wreckArt == null)
                {
                    wreckArt = new Material(ArtMaterial) { name = "Wreck" };
                    wreckArt.SetFloat("_Char", 0.82f);
                }
                return wreckArt;
            }
        }

        public GameObject ModelOf(BuildingKind kind) => BuildingModels[(int)kind];

        /// <summary>Image for buttons, or null if there is none.</summary>
        public Texture2D IconOf(BuildingKind kind) => BuildingIcons[(int)kind];

        public Texture2D IconOf(UnitKind kind) => UnitIcons[(int)kind];

        public GameObject ModelOf(UnitKind kind) => UnitModels[(int)kind];
    }
}
