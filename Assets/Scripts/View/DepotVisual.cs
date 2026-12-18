using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Depot: the gantry crane picks up every delivery from the roller conveyor and stacks it.
    /// When the stack is full, the crates go down into the store below the ground.
    /// </summary>
    public sealed class DepotVisual : GrowingView
    {
        const int Crates = 8;
        const float CarrySeconds = 7f;
        const float SinkSeconds = 1.6f;
        const float Lift = 2f;

        // Position of the roller conveyor and the stacks as in Art/build_economy.py, here in Unity axes
        static readonly Vector3 Intake = new Vector3(-1.6f, 0.66f, 1.45f);

        readonly ModelJoint[] crates = new ModelJoint[Crates];
        readonly Vector3[] places = new Vector3[Crates];
        ModelJoint gantry, trolley, hook, cable;
        int stored;
        int waiting;
        float carry = -1f;
        float sink = -1f;

        protected override void SetupParts(GameAssets assets)
        {
            Model.Part("Trolley").SetParent(Model.Part("Gantry"), true);
            Model.Part("Hook").SetParent(Model.Part("Trolley"), true);
            Model.Part("Cable").SetParent(Model.Part("Trolley"), true);
            gantry = Model.Joint("Gantry", transform);
            trolley = Model.Joint("Trolley", transform);
            hook = Model.Joint("Hook", transform);
            cable = Model.Joint("Cable", transform);
            Model.Part("Cargo").gameObject.SetActive(false);
            for (int i = 0; i < Crates; i++)
            {
                crates[i] = Model.Joint($"Crate{i + 1}", transform);
                places[i] = new Vector3(1.1f - i % 4 * 1.12f, 0.35f + i / 4 * 0.67f, -0.95f);
                crates[i].Scale(0f);
            }
            SetHook(Lift);
        }

        /// <summary>A Colonist has delivered a crate.</summary>
        public void Receive(ResourceKind kind)
        {
            if (Building.IsFinished) waiting = Mathf.Min(waiting + 1, 3);
        }

        protected override void Animate(float dt, float power)
        {
            float pace = Mathf.Max(0.15f, power);
            if (sink >= 0f) Sink(dt * pace);
            else if (carry >= 0f) Carry(dt * pace);
            else if (waiting > 0)
            {
                waiting--;
                if (stored == Crates) sink = 0f;
                else Begin();
            }
        }

        void Begin()
        {
            carry = 0f;
            crates[stored].Scale(1f);
            crates[stored].Move(Intake - places[stored]);
            Effects.Dust(transform.TransformPoint(Intake), 0.5f, 4, 0.8f);
        }

        void Carry(float dt)
        {
            carry = Mathf.Min(1f, carry + dt / CarrySeconds);
            Vector3 way = places[stored] - Intake;

            // Lower the hook, grab, lift, travel, set down, return
            float down = Phase(0f, 0.14f), up = Phase(0.17f, 0.32f), drive = Phase(0.3f, 0.55f), lower = Phase(0.55f, 0.7f);
            float release = Phase(0.73f, 0.84f), home = Phase(0.82f, 1f);
            float held = Mathf.Lerp(Mathf.Lerp(0f, Lift, up), way.y, lower);
            float hookHeight = carry < 0.17f ? Mathf.Lerp(Lift, 0f, down) : carry < 0.73f ? held : Mathf.Lerp(way.y, Lift, release);
            float travel = drive * (1f - home);

            gantry.Move(new Vector3(way.x * travel, 0f, 0f));
            trolley.Move(new Vector3(0f, 0f, way.z * travel));
            SetHook(hookHeight);
            if (carry < 0.72f) crates[stored].Move(new Vector3(way.x * drive, held, way.z * drive) - way);
            else crates[stored].Move(Vector3.zero);

            if (carry < 1f) return;
            carry = -1f;
            stored++;
        }

        float Phase(float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, carry));

        void SetHook(float height)
        {
            hook.Move(Vector3.up * height);
            cable.StretchUp(Mathf.Max(0.05f, (2.8f - height) / 2.8f));
        }

        void Sink(float dt)
        {
            sink += dt / SinkSeconds;
            foreach (ModelJoint crate in crates) crate.Move(Vector3.down * Mathf.SmoothStep(0f, 1.5f, sink));
            if (sink < 1f) return;
            foreach (ModelJoint crate in crates) crate.Scale(0f);
            stored = 0;
            sink = -1f;
            Begin();
        }
    }
}
