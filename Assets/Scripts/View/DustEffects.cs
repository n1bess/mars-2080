using UnityEngine;

namespace MarsGame
{
    /// <summary>Drifting dust over the plain and dust trails behind moving units.</summary>
    public sealed class DustEffects : MonoBehaviour
    {
        static readonly Color DustColor = new Color(0.8f, 0.5f, 0.32f);

        UnitManager units;
        RtsCamera rtsCamera;
        ParticleSystem wind;
        ParticleSystem trails;

        public void Initialize(UnitManager unitManager, RtsCamera camera, Material material)
        {
            units = unitManager;
            rtsCamera = camera;
            wind = Effects.CreateSystem("Wind", transform, material, 260, true);
            ConfigureWind();
            trails = Effects.CreateSystem("Dust trails", transform, material, 1500, true);
            trails.Play();
        }

        void ConfigureWind()
        {
            ParticleSystem.EmissionModule emission = wind.emission;
            emission.enabled = true;
            emission.rateOverTime = 15f;

            ParticleSystem.ShapeModule shape = wind.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(130f, 2f, 110f);

            ParticleSystem.MainModule main = wind.main;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSize = new ParticleSystem.MinMaxCurve(7f, 18f);
            main.startColor = new ParticleSystem.MinMaxGradient(WithAlpha(0.05f), WithAlpha(0.11f));
            main.prewarm = true;

            ParticleSystem.VelocityOverLifetimeModule velocity = wind.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            velocity.y = new ParticleSystem.MinMaxCurve(0f, 0.15f);
            velocity.z = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);

            FollowCamera();
            wind.Play();
        }

        // The wind blows to the north-east, so the dust starts a little south-west
        void FollowCamera() => wind.transform.position = rtsCamera.Focus + new Vector3(-25f, 3f, -8f);

        void Update()
        {
            FollowCamera();
            if (Time.deltaTime <= 0f) return;

            foreach (Unit unit in units.Units)
            {
                float speed = unit.Velocity.magnitude;
                if (speed < 1.5f) continue;
                bool vehicle = unit.Type.IsVehicle;
                float rate = vehicle ? speed * 5f : speed * 0.6f;
                if (Random.value < rate * Time.deltaTime) EmitTrail(unit, vehicle);
            }
        }

        void EmitTrail(Unit unit, bool vehicle)
        {
            Transform body = unit.transform;
            float side = (Random.value < 0.5f ? -1f : 1f) * unit.Type.Radius * 0.65f;
            var particle = new ParticleSystem.EmitParams
            {
                position = unit.Position - body.forward * unit.Type.Radius + body.right * side + Vector3.up * 0.25f,
                velocity = -unit.Velocity * 0.08f + new Vector3(0.7f, Random.Range(0.4f, 1f), 0.3f),
                startLifetime = vehicle ? Random.Range(1.4f, 2.6f) : Random.Range(0.6f, 1.1f),
                startSize = vehicle ? Random.Range(1.6f, 3.8f) : Random.Range(0.5f, 0.9f),
                startColor = WithAlpha(vehicle ? 0.5f : 0.3f)
            };
            trails.Emit(particle, 1);
        }

        static Color WithAlpha(float alpha)
        {
            Color color = DustColor;
            color.a = alpha;
            return color;
        }
    }
}
