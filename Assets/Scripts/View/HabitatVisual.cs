using UnityEngine;

namespace MarsGame
{
    /// <summary>
    /// Habitat: behind the window two residents sit at the table. One drinks from a mug now and then,
    /// they take turns talking and sometimes look outside. On the roof the fan turns and steams.
    /// </summary>
    public sealed class HabitatVisual : GrowingView
    {
        // Elbow relative to the shoulder, in model axes (x right, y up, z forward)
        static readonly Vector3 Elbow = new Vector3(-0.03f, -0.17f, 0.005f);
        const float SipSeconds = 3.4f;

        ModelJoint headA, armA, handA, headB, armB, fan;
        float fanAngle, steam;
        float sipTimer, talkTimer, lookTimer, gesture;
        float lookA, lookB, lookTargetA, lookTargetB;
        bool aTalks;

        protected override void SetupParts(GameAssets assets)
        {
            headA = Model.Joint("HeadA", transform);
            armA = Model.Joint("ArmA", transform);
            handA = Model.Joint("HandA", transform);
            headB = Model.Joint("HeadB", transform);
            armB = Model.Joint("ArmB", transform);
            fan = Model.Joint("Fan", transform);
            sipTimer = Random.Range(1f, 5f);
            talkTimer = Random.Range(1f, 4f);
            lookTimer = Random.Range(2f, 5f);
            steam = Random.Range(2f, 6f);
        }

        protected override void Animate(float dt, float power)
        {
            Chat(dt);
            fanAngle = Mathf.Repeat(fanAngle + dt * 380f * power, 360f);
            fan.Rotate(Quaternion.Euler(0f, fanAngle, 0f));

            steam -= dt * power;
            if (steam < 0f)
            {
                Effects.Steam(transform.TransformPoint(new Vector3(2.35f, 3.4f, -0.55f)), new Vector3(0.4f, 1.2f, 0.2f), 0.5f);
                if (steam < -0.9f) steam = Random.Range(3f, 8f);
            }
        }

        void Chat(float dt)
        {
            float time = Time.time;

            // A sip: raise the arm, drink briefly, put the mug down again
            sipTimer -= dt;
            float sip = 0f;
            if (sipTimer < 0f)
            {
                float t = -sipTimer;
                sip = t < 0.9f ? Smooth(t / 0.9f) : t < 2.5f ? 1f : 1f - Smooth(Mathf.Clamp01((t - 2.5f) / 0.9f));
                if (t >= SipSeconds) sipTimer = Random.Range(5f, 12f);
            }
            Quaternion upper = Quaternion.Euler(0f, 0f, -62f * sip);
            armA.Rotate(upper);
            handA.Move(upper * Elbow - Elbow);
            handA.Rotate(Quaternion.Euler(0f, 0f, -100f * sip));

            // Taking turns: whoever speaks nods; the one on the right explains with a hand
            talkTimer -= dt;
            if (talkTimer < 0f)
            {
                aTalks = !aTalks;
                talkTimer = Random.Range(2.5f, 6f);
            }
            gesture = Mathf.MoveTowards(gesture, aTalks ? 0f : 1f, dt * 1.6f);
            float wave = 16f + Mathf.Sin(time * 4.3f) * 11f + Mathf.Sin(time * 7.1f) * 4f;
            armB.Rotate(Quaternion.Euler(0f, 0f, gesture * wave));

            // Mostly they look at each other, sometimes out of the window at the player
            lookTimer -= dt;
            if (lookTimer < 0f)
            {
                lookTargetA = Random.value < 0.25f ? 60f : 0f;
                lookTargetB = Random.value < 0.25f ? -60f : 0f;
                lookTimer = Random.Range(2f, 5f);
            }
            lookA = Mathf.MoveTowards(lookA, sip > 0f ? 0f : lookTargetA, dt * 110f);
            lookB = Mathf.MoveTowards(lookB, lookTargetB, dt * 110f);
            float nodA = aTalks ? Mathf.Sin(time * 5.2f) * 4f * (1f - sip) : 0f;
            float nodB = aTalks ? 0f : Mathf.Sin(time * 4.7f + 1f) * 4f;
            headA.Rotate(Quaternion.Euler(0f, lookA, 0f) * Quaternion.Euler(0f, 0f, nodA - 14f * sip));
            headB.Rotate(Quaternion.Euler(0f, lookB, 0f) * Quaternion.Euler(0f, 0f, nodB));
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);
    }
}
