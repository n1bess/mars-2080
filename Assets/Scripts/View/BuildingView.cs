using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Visible side of a building.</summary>
    public abstract class BuildingView : MonoBehaviour
    {
        protected const float Uncut = 100000f;

        protected static readonly int GlowId = Shader.PropertyToID("_Glow");
        protected static readonly int CutId = Shader.PropertyToID("_Cut");
        protected static readonly int CullId = Shader.PropertyToID("_Cull");
        protected static readonly int GrimeId = Shader.PropertyToID("_WorldGrime");
        protected static readonly int TeamId = Shader.PropertyToID("_TeamColor");

        readonly List<Material> ownMaterials = new List<Material>();

        protected Building Building { get; private set; }
        protected Effects Effects { get; private set; }

        public void Initialize(Building building, GameAssets assets, Effects effects, UnitManager units)
        {
            Building = building;
            Effects = effects;
            Setup(assets, units);
        }

        protected abstract void Setup(GameAssets assets, UnitManager units);

        /// <summary>After a faction change on the settings screen: new skin, the other faction's add-ons.</summary>
        public void RefreshFaction()
        {
            Faction faction = Building.Colony.Faction;
            foreach (Material material in ownMaterials) FactionLook.Apply(material, faction);
            foreach (Transform part in GetComponentsInChildren<Transform>(true))
            {
                if (part.name.StartsWith("Tharsis_")) part.gameObject.SetActive(faction == Faction.Tharsis);
                else if (part.name.StartsWith("Union_")) part.gameObject.SetActive(faction == Faction.SolarUnion);
            }
        }

        /// <summary>Own material, so light and build height are right for each building.</summary>
        protected Material Own(Material template)
        {
            var material = new Material(template);
            if (material.HasProperty(GrimeId)) material.SetFloat(GrimeId, 1f);
            if (material.HasProperty(TeamId)) material.SetColor(TeamId, Building.Colony.Color);
            FactionLook.Apply(material, Building.Colony.Faction);
            ownMaterials.Add(material);
            return material;
        }

        protected virtual void OnDestroy()
        {
            foreach (Material material in ownMaterials) Destroy(material);
        }
    }

    /// <summary>
    /// Building that grows from a hologram from bottom to top, with scaffolding and welding sparks.
    /// </summary>
    public abstract class GrowingView : BuildingView
    {
        const float SiteFadeSeconds = 1.2f;
        public const float CollapseSeconds = 3.5f;

        Renderer[] glass;
        GameObject hologram;
        GameObject site;
        Material ghostMaterial, siteMaterial;
        float height;
        float sparkTimer;
        float siteHeight;
        bool growing;
        float collapse = -1f;
        Vector3 collapseAxis;
        float smokeTimer;

        GameAssets siteAssets;

        protected ArtModel Model { get; private set; }
        protected Material Skin { get; private set; }

        /// <summary>Seconds since completion; very large if the building stood from the start.</summary>
        protected float Age { get; private set; } = 1000f;

        /// <summary>Scaffold towers at the corners; narrow buildings do without.</summary>
        protected virtual bool HasScaffold => true;

        protected override void Setup(GameAssets assets, UnitManager units)
        {
            Skin = Own(assets.ArtMaterial);
            Model = new ArtModel(assets.ModelOf(Building.Type.Kind), transform, Skin, assets.GlassMaterial, Building.Colony.Faction);
            glass = System.Array.FindAll(Model.Root.GetComponentsInChildren<Renderer>(), r => r.name.EndsWith("Glass"));
            SetupParts(assets);
            siteAssets = assets;
            if (!Building.IsFinished) BeginSite(assets);
        }

        protected abstract void SetupParts(GameAssets assets);

        /// <summary>Motion in operation; power is the work speed from 0 to 1.</summary>
        protected abstract void Animate(float dt, float power);

        void BeginSite(GameAssets assets)
        {
            growing = true;
            Age = 0f;
            height = Building.Type.Height + 0.3f;
            foreach (Renderer pane in glass) pane.enabled = false;
            Skin.SetFloat(CullId, 0f);

            ghostMaterial = Own(assets.GhostMaterial);
            hologram = new GameObject("Hologram");
            hologram.transform.SetParent(transform, false);
            new ArtModel(assets.ModelOf(Building.Type.Kind), hologram.transform, ghostMaterial, ghostMaterial, Building.Colony.Faction);
            foreach (Renderer renderer in hologram.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (HasScaffold && site == null) BuildScaffold(assets);
            Effects.Dust(Building.Position, 1.6f, 14, Building.Type.OuterRadius * 1.2f);
            Grow();
        }

        void BuildScaffold(GameAssets assets)
        {
            siteMaterial = Own(assets.ArtMaterial);
            site = new GameObject("Scaffold");
            site.transform.SetParent(transform, false);
            Vector2 half = Building.Type.Size * 0.5f;
            int levels = Mathf.Max(1, Mathf.RoundToInt((Building.Type.Height - 0.6f) / 2f));
            for (int corner = 0; corner < 4; corner++)
            {
                // Two towers on each long side, staggered so the front looks clear
                float x = (corner % 2 == 0 ? -1f : 1f) * (half.x - 1.1f);
                float z = (corner < 2 ? -1f : 1f) * (half.y + 0.15f);
                for (int level = 0; level < levels; level++)
                {
                    var tower = new GameObject("Turret");
                    tower.transform.SetParent(site.transform, false);
                    tower.transform.localPosition = new Vector3(x, level * 2f - 0.15f, z);
                    new ArtModel(assets.ScaffoldModel, tower.transform, siteMaterial, siteMaterial);
                }
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (!Building.Alive)
            {
                Collapse(dt);
                return;
            }
            if (!growing && !Building.IsFinished) BeginSite(siteAssets);
            Smolder(dt);
            if (growing)
            {
                // During demolition there is no blueprint to show any more
                if (hologram.activeSelf == Building.Demolishing) hologram.SetActive(!Building.Demolishing);
                Grow();
                if (Building.BuilderCount > 0) ThrowSparks(dt);
                if (Building.IsFinished) Complete();
            }
            else if (site != null) FoldSite(dt);
            if (!growing) Age += dt;
            Skin.SetFloat(GlowId, Mathf.Max(0.02f, Building.Light));
            if (!growing) Animate(dt, Building.Efficiency);
        }

        float CutHeight => Building.Position.y + Mathf.Lerp(-0.35f, height, Grown(Building.Progress));

        /// <summary>Share of the height that stands at this construction progress.</summary>
        protected virtual float Grown(float progress) => progress;

        void Grow()
        {
            Skin.SetFloat(CutId, CutHeight);
            ghostMaterial.SetFloat(CutId, CutHeight);
            if (site == null) return;
            // The scaffold runs a little ahead of the construction
            float target = Mathf.Clamp01(Building.Progress * 1.3f + (Building.BuilderCount > 0 ? 0.25f : 0f));
            siteHeight = Mathf.MoveTowards(siteHeight, target, Time.deltaTime * 0.8f);
            siteMaterial.SetFloat(CutId, Building.Position.y + siteHeight * (height + 1.2f) - 0.2f);
        }

        void ThrowSparks(float dt)
        {
            sparkTimer -= dt;
            if (sparkTimer > 0f) return;
            sparkTimer = 0.07f;
            // The welding point travels around the building along the glowing edge
            float angle = Time.time * 0.9f;
            Vector2 half = Building.Type.Size * 0.42f;
            var edge = new Vector3(Mathf.Clamp(Mathf.Cos(angle) * 1.4f, -1f, 1f) * half.x, 0f, Mathf.Clamp(Mathf.Sin(angle) * 1.4f, -1f, 1f) * half.y);
            Vector3 point = transform.TransformPoint(edge);
            point.y = CutHeight;
            Effects.Sparks(point, transform.TransformDirection(edge).normalized + Vector3.up * 0.4f, 2);
        }

        void Complete()
        {
            growing = false;
            Destroy(hologram);
            Skin.SetFloat(CutId, Uncut);
            Skin.SetFloat(CullId, 2f);
            foreach (Renderer pane in glass) pane.enabled = true;
            Effects.Dust(Building.Position, 1.8f, 18, Building.Type.OuterRadius * 1.5f, 0.22f);
        }

        /// <summary>Damaged buildings smoke, badly hit ones glow.</summary>
        void Smolder(float dt)
        {
            float share = Building.Health / Building.MaxHealth;
            if (share > 0.5f || !Building.IsFinished) return;
            smokeTimer -= dt * (share < 0.25f ? 9f : 4f);
            if (smokeTimer > 0f) return;
            smokeTimer = 1f;
            Vector2 spot = Random.insideUnitCircle * Building.Type.OuterRadius * 0.4f;
            Vector3 roof = Building.Position + new Vector3(spot.x, Building.Type.Height * Random.Range(0.6f, 0.95f), spot.y);
            Effects.Smoke(roof, 1.1f, share < 0.25f ? 0.6f : 0.4f);
            if (share < 0.25f) Effects.Embers(roof);
        }

        /// <summary>Destroyed: the building collapses into itself in a cloud of dust.</summary>
        void Collapse(float dt)
        {
            if (collapse < 0f)
            {
                collapse = 0f;
                collapseAxis = Random.onUnitSphere;
                collapseAxis.y = 0f;
                if (hologram != null) Destroy(hologram);
                if (site != null) Destroy(site);
                foreach (Renderer pane in glass) pane.enabled = false;
                if (Skin != null) Skin.SetFloat(GlowId, 0f);
            }
            collapse += dt;
            float t = Mathf.Clamp01(collapse / CollapseSeconds);
            float drop = t * t * (Building.Type.Height + 0.5f);
            transform.localPosition = Vector3.down * drop;
            transform.localRotation = Quaternion.AngleAxis(t * 9f, collapseAxis);
            if (Random.value < dt * 14f)
            {
                Vector2 spot = Random.insideUnitCircle * Building.Type.OuterRadius * 0.7f;
                Vector3 point = Building.Position + new Vector3(spot.x, 0.4f, spot.y);
                Effects.Dust(point, 1.6f, 2, Building.Type.OuterRadius, 0.4f);
                Effects.Smoke(point + Vector3.up * 1.5f, 1.6f, 0.5f);
            }
        }

        void FoldSite(float dt)
        {
            siteHeight = Mathf.MoveTowards(siteHeight, 0f, dt / SiteFadeSeconds);
            siteMaterial.SetFloat(CutId, Building.Position.y + siteHeight * (height + 1.2f) - 0.2f);
            if (siteHeight > 0f) return;
            Destroy(site);
            site = null;
        }
    }
}
