using UnityEngine;

namespace MarsGame
{
    /// <summary>Electrolyzer: bubbles rise in the glass towers, the pumps pound, the drain steams.</summary>
    public sealed class ElectrolyzerVisual : GrowingView
    {
        const float TowerBottom = 0.95f;
        const float TowerTop = 3.2f;

        static readonly Color BubbleColor = new Color(0.16f, 0.3f, 0.34f, 0.5f);

        ParticleSystem bubbles;
        ModelJoint pump1, pump2;
        float stroke, steam, bubbleDebt;

        protected override void SetupParts(GameAssets assets)
        {
            pump1 = Model.Joint("Pump1", transform);
            pump2 = Model.Joint("Pump2", transform);
            bubbles = Effects.CreateSystem("Bubbles", transform, assets.SparkMaterial, 160, true);
            bubbles.Play();
        }

        protected override void Animate(float dt, float power)
        {
            stroke += dt * 4.5f * power;
            pump1.Move(Vector3.up * (Mathf.Sin(stroke) * 0.14f));
            pump2.Move(Vector3.up * (Mathf.Sin(stroke + Mathf.PI) * 0.14f));

            bubbleDebt += dt * 34f * power;
            while (bubbleDebt >= 1f)
            {
                bubbleDebt -= 1f;
                Bubble();
            }

            steam -= dt * power;
            if (steam > 0f) return;
            steam = Random.Range(0.08f, 0.3f);
            if (Mathf.Repeat(Time.time, 7f) < 2.2f) Effects.Steam(transform.TransformPoint(new Vector3(0f, 3.8f, -0.6f)), new Vector3(0.5f, 2f, 0.2f), 0.6f);
        }

        void Bubble()
        {
            float tower = Random.value < 0.5f ? -1.1f : 1.1f;
            float angle = Random.value * Mathf.PI * 2f;
            float radius = Random.Range(0.34f, 0.6f);
            float speed = Random.Range(0.6f, 1.2f);
            bubbles.Emit(new ParticleSystem.EmitParams
            {
                position = transform.TransformPoint(new Vector3(tower + Mathf.Cos(angle) * radius, TowerBottom, 1.75f + Mathf.Sin(angle) * radius)),
                velocity = Vector3.up * speed,
                startLifetime = (TowerTop - TowerBottom) / speed,
                startSize = Random.Range(0.05f, 0.14f),
                startColor = BubbleColor
            }, 1);
        }
    }
}
