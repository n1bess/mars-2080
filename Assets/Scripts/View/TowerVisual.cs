using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Terraforming Tower: rises in five stages with a pause after each, the glowing rings turn in opposite
    /// directions, the heat exchangers breathe steam and the crown sends a plume into the sky once it runs.
    /// </summary>
    public sealed class TowerVisual : GrowingView
    {
        // Top of each stage in metres, as in Art/build_terraformer.py
        static readonly float[] StageTops = { 3.2f, 12f, 19f, 26f, 31.3f };
        const float ClimbShare = 0.82f;

        ModelJoint ringLow, ringHigh, crown;
        float steamTimer, plumeTimer, spinLow, spinHigh, spinCrown;

        /// <summary>Stage the tower has reached, 0 to 5.</summary>
        public int Stage => Mathf.Min(5, Mathf.FloorToInt(Building.Progress * 5f + 0.0001f));

        protected override void SetupParts(GameAssets assets)
        {
            ringLow = Model.Joint("RingLow", transform);
            ringHigh = Model.Joint("RingHigh", transform);
            crown = Model.Joint("Crown", transform);
        }

        /// <summary>Within each fifth of the work the cut climbs to the stage top, then rests while it is fitted out.</summary>
        protected override float Grown(float progress)
        {
            float scaled = Mathf.Clamp01(progress) * 5f;
            int stage = Mathf.Min(4, Mathf.FloorToInt(scaled));
            float within = Mathf.Clamp01((scaled - stage) / ClimbShare);
            float from = stage == 0 ? -0.35f : StageTops[stage - 1];
            float height = Mathf.Lerp(from, StageTops[stage], Mathf.SmoothStep(0f, 1f, within));
            return Mathf.InverseLerp(-0.35f, StageTops[4], height);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            SkyTint.Release(this);
        }

        protected override void Animate(float dt, float power)
        {
            SkyTint.Set(this, Building.IsFinished ? Age / Match.TerraformHoldSeconds : 0f);
            float pace = Mathf.Min(1f, Age / 6f);
            spinLow += dt * 14f * pace;
            spinHigh -= dt * 23f * pace;
            spinCrown += dt * 9f * pace;
            ringLow.Rotate(Quaternion.Euler(0f, spinLow, 0f));
            ringHigh.Rotate(Quaternion.Euler(0f, spinHigh, 0f));
            crown.Rotate(Quaternion.Euler(0f, spinCrown, 0f));

            steamTimer -= dt;
            if (steamTimer <= 0f)
            {
                steamTimer = Random.Range(0.35f, 0.9f);
                float angle = (45f + Random.Range(0, 4) * 90f) * Mathf.Deg2Rad;
                Vector3 vent = transform.TransformPoint(new Vector3(Mathf.Cos(angle) * 3.4f, 2.7f, Mathf.Sin(angle) * 3.4f));
                Effects.Steam(vent, Vector3.up * 1.6f + Random.insideUnitSphere * 0.3f, 1.4f);
            }
            plumeTimer -= dt;
            if (plumeTimer <= 0f)
            {
                plumeTimer = 0.45f;
                Vector3 top = transform.TransformPoint(new Vector3(0f, 29.3f, 0f));
                Effects.Steam(top, Vector3.up * 3.5f + Random.insideUnitSphere * 0.6f, 3.2f);
            }
        }
    }
}
