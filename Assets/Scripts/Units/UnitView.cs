using UnityEngine;

namespace MarsGame
{
    /// <summary>Visible side of a unit: sticks to the terrain and carries the selection ring.</summary>
    public abstract class UnitView : MonoBehaviour
    {
        Transform ring;
        Vector3 groundNormal = Vector3.up;

        protected Unit Unit { get; private set; }
        protected MapData Map { get; private set; }

        /// <summary>Seconds since death, negative before.</summary>
        protected float DeathAge { get; private set; } = -1f;

        /// <summary>Counts the time after death; false as soon as the unit has fallen.</summary>
        protected bool StillAlive()
        {
            if (Unit.Alive) return true;
            if (DeathAge < 0f)
            {
                DeathAge = 0f;
                ring.gameObject.SetActive(false);
                OnDeath();
            }
            else DeathAge += Time.deltaTime;
            return false;
        }

        protected virtual void OnDeath() { }

        /// <summary>The fallen and wrecks sink into the sand after a while and then disappear.</summary>
        protected void Sink(float after, float depth, float seconds)
        {
            if (DeathAge < after) return;
            transform.position -= Vector3.up * (depth * Time.deltaTime / seconds);
            if (DeathAge > after + seconds) Destroy(Unit.gameObject);
        }

        /// <summary>Tips a person over backwards, the feet stay on the ground.</summary>
        protected void FallOver(Vector3 forward, float seconds)
        {
            float t = Mathf.Clamp01(DeathAge / seconds);
            float tilt = t * t * 84f;
            forward.y = 0f;
            transform.rotation = Quaternion.LookRotation(forward.sqrMagnitude > 0.001f ? forward : Vector3.forward) * Quaternion.Euler(-tilt, 0f, 0f);
        }

        protected void Bind(Unit unit, MapData map, Transform selectionRing)
        {
            Unit = unit;
            Map = map;
            ring = selectionRing;
            groundNormal = map.NormalAt(transform.position.x, transform.position.z);
        }

        /// <summary>Puts the model on the ground. Vehicles tilt with the slope, people stay upright.</summary>
        protected void FollowGround(bool tilt, Vector3 forward, float lift)
        {
            Vector3 position = Unit.Position;
            groundNormal = Vector3.Slerp(groundNormal, Map.NormalAt(position.x, position.z), 1f - Mathf.Exp(-9f * Time.deltaTime));
            Vector3 up = tilt ? groundNormal : Vector3.up;
            transform.SetPositionAndRotation(position + Vector3.up * lift, Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, up), up));
            ring.SetPositionAndRotation(position + groundNormal * 0.12f, Quaternion.FromToRotation(Vector3.up, groundNormal));
        }
    }
}
