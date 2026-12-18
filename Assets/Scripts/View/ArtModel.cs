using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>A model from Blender: creates it, sets materials and finds parts by name.</summary>
    public sealed class ArtModel
    {
        readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();

        public Transform Root { get; }

        /// <summary>Faction add-ons are parts named Tharsis_* or Union_*; only the owner's own stay visible.</summary>
        public ArtModel(GameObject prefab, Transform parent, Material opaque, Material glass, Faction? faction = null)
        {
            GameObject instance = Object.Instantiate(prefab, parent, false);
            instance.name = prefab.name;
            Root = instance.transform;
            Root.localPosition = Vector3.zero;
            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true)) parts[child.name] = child;
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                bool isGlass = renderer.name.EndsWith("Glass");
                renderer.sharedMaterial = isGlass ? glass : opaque;
                if (isGlass) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (KeyValuePair<string, Transform> part in parts)
            {
                if (part.Key.StartsWith("Tharsis_")) part.Value.gameObject.SetActive(faction == Faction.Tharsis);
                else if (part.Key.StartsWith("Union_")) part.Value.gameObject.SetActive(faction == Faction.SolarUnion);
            }
        }

        public Transform Part(string name)
        {
            if (parts.TryGetValue(name, out Transform part)) return part;
            throw new KeyNotFoundException($"Model {Root.name} has no part {name}");
        }

        public bool Has(string name) => parts.ContainsKey(name);

        public Renderer Renderer(string name) => Part(name).GetComponent<Renderer>();

        public ModelJoint Joint(string name, Transform space) => new ModelJoint(Part(name), space);
    }

    /// <summary>Moving part. Rotations and offsets apply in the model's axes (x right, y up, z forward).</summary>
    public sealed class ModelJoint
    {
        readonly Quaternion restRotation;
        readonly Vector3 restPosition;
        readonly Vector3 restScale;
        readonly Quaternion toParent;
        readonly float unitsToParent;

        public Transform Transform { get; }

        public ModelJoint(Transform part, Transform space)
        {
            Transform = part;
            restRotation = part.localRotation;
            restPosition = part.localPosition;
            restScale = part.localScale;
            toParent = Quaternion.Inverse(part.parent.rotation) * space.rotation;
            unitsToParent = space.lossyScale.x / part.parent.lossyScale.x;
        }

        /// <summary>Turns the part starting from its rest pose.</summary>
        public void Rotate(Quaternion rotation) =>
            Transform.localRotation = toParent * rotation * Quaternion.Inverse(toParent) * restRotation;

        public void Move(Vector3 offset) => Transform.localPosition = restPosition + toParent * offset * unitsToParent;

        /// <summary>Stretches the part along the model's height, the pivot stays in place.</summary>
        public void StretchUp(float factor)
        {
            Vector3 up = Quaternion.Inverse(restRotation) * toParent * Vector3.up;
            Transform.localScale = new Vector3(Along(restScale.x, up.x, factor), Along(restScale.y, up.y, factor), Along(restScale.z, up.z, factor));
        }

        static float Along(float scale, float share, float factor) => scale * Mathf.Lerp(1f, factor, Mathf.Abs(share) > 0.5f ? 1f : 0f);

        public void Scale(float factor)
        {
            bool visible = factor > 0.001f;
            if (Transform.gameObject.activeSelf != visible) Transform.gameObject.SetActive(visible);
            if (visible) Transform.localScale = restScale * factor;
        }
    }

    /// <summary>Damped spring for follow-through.</summary>
    public struct Spring
    {
        public float Value;
        public float Velocity;

        public float Step(float target, float stiffness, float damping, float dt)
        {
            // In small steps, so even stiff springs stay calm at a low frame rate
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 12);
            float h = Mathf.Min(dt, 0.1f) / steps;
            for (int i = 0; i < steps; i++)
            {
                Velocity += ((target - Value) * stiffness - Velocity * damping) * h;
                Value += Velocity * h;
            }
            return Value;
        }
    }
}
