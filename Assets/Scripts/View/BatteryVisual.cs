using UnityEngine;

namespace MarsGame
{
    /// <summary>Battery: five bars show the charge, while charging a light pulse runs upwards.</summary>
    public sealed class BatteryVisual : GrowingView
    {
        const int Bars = 5;

        readonly Material[] bars = new Material[Bars];
        ModelJoint fan;
        float fanAngle, fanSpeed, lastCharge, flow;

        protected override void SetupParts(GameAssets assets)
        {
            for (int i = 0; i < Bars; i++)
            {
                bars[i] = Own(assets.ArtMaterial);
                bars[i].SetFloat(GlowId, 0.03f);
                Renderer bar = Model.Renderer($"Bar{i + 1}");
                bar.sharedMaterial = bars[i];
                bar.enabled = Building.IsFinished;
            }
            fan = Model.Joint("Fan", transform);
        }

        protected override void Animate(float dt, float power)
        {
            float change = (Building.Charge - lastCharge) / dt;
            lastCharge = Building.Charge;
            flow = Mathf.Lerp(flow, change, 1f - Mathf.Exp(-4f * dt));

            float level = Building.Charge / Building.Type.Storage * Bars;
            for (int i = 0; i < Bars; i++)
            {
                Model.Renderer($"Bar{i + 1}").enabled = true;
                float glow = Mathf.Lerp(0.04f, 0.9f, Mathf.Clamp01(level - i));
                // Charging: the pulse rises. Discharging: the pulse sinks.
                float wave = Mathf.Repeat(Time.time * 1.1f * Mathf.Sign(flow) - i * 0.18f, 1f);
                if (Mathf.Abs(flow) > 0.2f && wave < 0.18f) glow += 0.55f;
                bars[i].SetFloat(GlowId, glow);
            }
            fanSpeed = Mathf.MoveTowards(fanSpeed, Mathf.Abs(flow) > 0.2f ? 700f : 60f, dt * 300f);
            fanAngle = Mathf.Repeat(fanAngle + fanSpeed * dt, 360f);
            fan.Rotate(Quaternion.Euler(0f, fanAngle, 0f));
        }
    }
}
