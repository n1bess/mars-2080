using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// "Same shape, own skin": Tharsis paint is a glossy pearl white, Solar Union paint a matt sand khaki.
    /// The team colour (blue for you, red for the enemy) stays on top of either.
    /// </summary>
    public static class FactionLook
    {
        static readonly int TintId = Shader.PropertyToID("_SkinTint");
        static readonly int GlossId = Shader.PropertyToID("_SkinGloss");

        public static Color Tint(Faction faction) => faction == Faction.Tharsis ? new Color(1f, 0.975f, 0.94f) : new Color(0.74f, 0.70f, 0.53f);

        public static float Gloss(Faction faction) => faction == Faction.Tharsis ? 1.35f : 0.55f;

        public static void Apply(Material material, Faction faction)
        {
            if (material == null || !material.HasProperty(TintId)) return;
            material.SetColor(TintId, Tint(faction));
            material.SetFloat(GlossId, Gloss(faction));
        }
    }
}
