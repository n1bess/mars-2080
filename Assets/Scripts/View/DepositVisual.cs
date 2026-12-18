using UnityEngine;

namespace MarsGame
{
    /// <summary>Deposit that disappears from the outside in while being mined, until only rubble remains.</summary>
    public sealed class DepositVisual : MonoBehaviour
    {
        const int Groups = 6;

        readonly ModelJoint[] groups = new ModelJoint[Groups];
        readonly float[] depth = new float[Groups];
        ResourceNode node;
        float tallest;
        float tremble;
        int lastAmount;

        public void Initialize(ResourceNode resourceNode, MapData map, GameAssets assets)
        {
            node = resourceNode;
            lastAmount = node.Amount;
            tallest = node.Kind == ResourceKind.Ice ? 3.2f : 2.1f;

            var holder = new GameObject("Model");
            holder.transform.SetParent(transform, false);
            holder.transform.localRotation = Quaternion.Euler(0f, node.Position.x * 37f + node.Position.z * 11f, 0f);
            var model = new ArtModel(assets.DepositsModel, holder.transform, assets.ArtMaterial, assets.GlassMaterial);
            string prefix = node.Kind.ToString();
            foreach (MeshRenderer part in holder.GetComponentsInChildren<MeshRenderer>())
            {
                if (!part.name.StartsWith(prefix)) Destroy(part.gameObject);
            }
            for (int i = 0; i < Groups; i++) groups[i] = model.Joint($"{prefix}{i + 1}", holder.transform);
        }

        void Update()
        {
            if (node.Amount != lastAmount)
            {
                lastAmount = node.Amount;
                tremble = 1f;
            }
            else if (tremble <= 0f) return;

            tremble -= Time.deltaTime * 0.6f;
            float left = node.Fullness * Groups;
            for (int i = 0; i < Groups; i++)
            {
                float target = 1f - Mathf.Clamp01(left - (Groups - 1 - i));
                depth[i] = Mathf.MoveTowards(depth[i], target, Time.deltaTime * 0.35f);
                bool gone = depth[i] >= 0.999f;
                groups[i].Transform.gameObject.SetActive(!gone);
                if (gone) continue;
                float shake = depth[i] > 0f && depth[i] < 1f ? Mathf.Sin(Time.time * 40f + i) * 0.012f * Mathf.Clamp01(tremble) : 0f;
                groups[i].Move(new Vector3(shake, -depth[i] * tallest, -shake));
            }
        }
    }
}
