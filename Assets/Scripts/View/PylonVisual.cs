using UnityEngine;

namespace MarsGame
{
    /// <summary>Power pylon: the beacon runs from pylon to pylon, without power it flickers hectically.</summary>
    public sealed class PylonVisual : GrowingView
    {
        Material beacon;
        float phase;

        protected override bool HasScaffold => false;

        protected override void SetupParts(GameAssets assets)
        {
            beacon = Own(assets.ArtMaterial);
            Model.Renderer("Beacon").sharedMaterial = beacon;
            Model.Renderer("Beacon").enabled = Building.IsFinished;
            phase = Building.Position.magnitude * 0.03f;
        }

        protected override void Animate(float dt, float power)
        {
            Model.Renderer("Beacon").enabled = true;
            bool healthy = Building.Net != null && Building.Net.Satisfaction > 0.999f;
            float beat = Mathf.Repeat(Time.time * (healthy ? 0.55f : 2.2f) - phase, 1f);
            beacon.SetFloat(GlowId, beat < (healthy ? 0.14f : 0.5f) ? 1.5f : 0.1f);
        }
    }
}
