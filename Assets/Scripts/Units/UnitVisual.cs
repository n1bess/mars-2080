using System.Collections.Generic;
using UnityEngine;

namespace MarsGame
{
    /// <summary>Simple placeholder model with swinging arms and legs.</summary>
    public sealed class UnitVisual : UnitView
    {
        struct AnimatedPart
        {
            public PartKind Kind;
            public Transform Transform;
        }

        readonly List<AnimatedPart> animated = new List<AnimatedPart>();
        float stride;
        float stridePhase;

        public void Initialize(Unit unit, MapData map, List<ModelPart> parts, Material material, Transform selectionRing)
        {
            Bind(unit, map, selectionRing);
            stridePhase = Random.value * 10f;
            foreach (ModelPart part in parts)
            {
                var child = new GameObject(part.Kind.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
                child.transform.SetParent(transform, false);
                child.transform.localPosition = part.Pivot;
                child.GetComponent<MeshFilter>().sharedMesh = part.Mesh;
                child.GetComponent<MeshRenderer>().sharedMaterial = material;
                if (part.Kind != PartKind.Body) animated.Add(new AnimatedPart { Kind = part.Kind, Transform = child.transform });
            }
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!StillAlive())
            {
                FallOver(Unit.transform.forward, 0.7f);
                Sink(8f, 0.7f, 6f);
                return;
            }
            Animate(Unit.Velocity.magnitude);
            FollowGround(false, Unit.transform.forward, Mathf.Abs(Mathf.Sin(stridePhase)) * 0.09f * stride);
        }

        void Animate(float speed)
        {
            stride = Mathf.MoveTowards(stride, Mathf.Clamp01(speed / 3f), Time.deltaTime * 5f);
            stridePhase += speed * 1.55f * Time.deltaTime;
            float swing = Mathf.Sin(stridePhase) * 38f * stride;
            foreach (AnimatedPart part in animated)
            {
                float angle = part.Kind switch
                {
                    PartKind.LeftLeg => swing,
                    PartKind.RightLeg => -swing,
                    PartKind.LeftArm => -swing * 0.8f,
                    _ => swing * 0.8f
                };
                part.Transform.localRotation = Quaternion.Euler(angle, 0f, 0f);
            }
        }
    }
}
