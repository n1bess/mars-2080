using UnityEngine;

namespace MarsGame
{
    /// <summary>Solar array: unfolds its wings after construction and tracks the sun with its surface.</summary>
    public sealed class SolarVisual : GrowingView
    {
        const float UnfoldSeconds = 2.6f;
        const float FoldedAngle = 86f;
        const float MaxYaw = 28f;
        const float MaxTilt = 42f;

        ModelJoint turn, panel, left, right;
        float yaw, tilt, trim, nextTrim, rest;

        protected override void SetupParts(GameAssets assets)
        {
            Transform panelPart = Model.Part("Panel");
            Model.Part("WingL").SetParent(panelPart, true);
            Model.Part("WingR").SetParent(panelPart, true);
            panelPart.SetParent(Model.Part("Turn"), true);
            turn = Model.Joint("Turn", transform);
            panel = Model.Joint("Panel", transform);
            left = Model.Joint("WingL", transform);
            right = Model.Joint("WingR", transform);
            nextTrim = Time.time + Random.Range(2f, 9f);
            Fold(Building.IsFinished ? 0f : 1f);
            if (Building.IsFinished) FollowSun(1000f);
        }

        protected override void Animate(float dt, float power)
        {
            if (Age < UnfoldSeconds + 0.5f) Fold(1f - Mathf.SmoothStep(0f, 1f, Age / UnfoldSeconds));
            if (Age <= UnfoldSeconds) return;
            // At night and in thick dust the array parks level and folds its wings; afterwards it opens again
            bool shut = DayCycle.Sunlight < 0.25f || Weather.SandAt(Building.Position) > 0.3f;
            rest = Mathf.MoveTowards(rest, shut ? 1f : 0f, dt / 7f);
            if (Age > UnfoldSeconds + 0.5f) Fold(Mathf.SmoothStep(0f, 1f, rest) * 0.92f);
            FollowSun(dt);
        }

        void Fold(float amount)
        {
            left.Rotate(Quaternion.Euler(0f, 0f, FoldedAngle * amount));
            right.Rotate(Quaternion.Euler(0f, 0f, -FoldedAngle * amount));
        }

        void FollowSun(float dt)
        {
            if (Time.time > nextTrim)
            {
                // Small tracking steps so the array looks alive
                trim = Random.Range(-3f, 3f);
                nextTrim = Time.time + Random.Range(6f, 14f);
            }
            Light sun = RenderSettings.sun;
            Vector3 toSun = transform.InverseTransformDirection(sun != null ? -sun.transform.forward : Vector3.up);
            float side = toSun.z >= 0f ? 1f : -1f;
            float wantedYaw = Mathf.Clamp(Mathf.Atan2(toSun.x * side, toSun.z * side) * Mathf.Rad2Deg, -MaxYaw, MaxYaw);
            float lean = Mathf.Atan2(new Vector2(toSun.x, toSun.z).magnitude, Mathf.Max(0.05f, toSun.y)) * Mathf.Rad2Deg;
            float wantedTilt = side * Mathf.Min(MaxTilt, lean) + trim;
            if (rest > 0f)
            {
                wantedYaw *= 1f - rest;
                wantedTilt *= 1f - rest;
            }
            yaw = Mathf.MoveTowards(yaw, wantedYaw, dt * 12f);
            tilt = Mathf.MoveTowards(tilt, wantedTilt, dt * 14f);
            turn.Rotate(Quaternion.Euler(0f, yaw, 0f));
            panel.Rotate(Quaternion.Euler(tilt, 0f, 0f));
        }
    }
}
