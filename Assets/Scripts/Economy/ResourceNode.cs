using UnityEngine;
using UnityEngine.AI;

namespace MarsGame
{
    /// <summary>A deposit that empties while being mined.</summary>
    public sealed class ResourceNode : MonoBehaviour
    {
        public const float Radius = 3.5f;
        const float SpotRadius = 4.7f;

        GameObject ring;

        public ResourceKind Kind { get; private set; }
        public int Capacity { get; private set; }
        public int Amount { get; private set; }
        public WorkSpots Spots { get; private set; }
        public bool Exhausted => Amount <= 0;
        public float Fullness => (float)Amount / Capacity;
        public Vector3 Position => transform.position;
        public string Name => $"{Kind} Field";

        public bool Selected
        {
            set => ring.SetActive(value);
        }

        public void Initialize(ResourceKind kind, int capacity, GameObject selectionRing)
        {
            Kind = kind;
            Capacity = Amount = capacity;
            ring = selectionRing;
            ring.SetActive(false);
            Spots = WorkSpots.Circle(transform.position, SpotRadius, 12);

            var obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.radius = 3.1f;
            obstacle.height = 8f;
            obstacle.carving = true;
        }

        /// <summary>LAN guest: what is left, as the host has it.</summary>
        public void NetAmount(int amount)
        {
            Amount = Mathf.Max(0, amount);
            if (Exhausted) GetComponent<NavMeshObstacle>().enabled = false;
        }

        public int Take(int wanted)
        {
            // The guest's workers mine for show; the host counts
            if (NetSession.Shadow) return Mathf.Min(wanted, Amount);
            int taken = Mathf.Min(wanted, Amount);
            Amount -= taken;
            // Only rubble remains on the empty field, one can walk over it
            if (Exhausted) GetComponent<NavMeshObstacle>().enabled = false;
            return taken;
        }
    }
}
