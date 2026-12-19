using UnityEngine;
using UnityEngine.InputSystem;

namespace MarsGame
{
    /// <summary>
    /// Strategy camera: WASD, arrow keys or screen edge to pan, mouse wheel to zoom,
    /// Q/E to rotate, middle mouse button to drag.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class RtsCamera : MonoBehaviour
    {
        public const float MinDistance = 5.5f;
        public const float MaxDistance = 82f;
        const float EdgePixels = 6f;
        // Below this the camera lowers to eye level
        const float CloseDistance = 13f;

        MapData map;
        Vector3 focus;
        Vector3 targetFocus;
        float distance = 40f;
        float targetDistance = 40f;
        float yaw;
        float targetYaw;
        Vector3? dragAnchor;
        Vector2? firstPointer;
        bool pointerMoved;

        public Camera View { get; private set; }
        public Vector3 Focus => focus;

        public void Initialize(MapData mapData, Vector3 start, float startYaw)
        {
            map = mapData;
            View = GetComponent<Camera>();
            focus = targetFocus = map.OnGround(start);
            yaw = targetYaw = startYaw;
            Place();
        }

        public void JumpTo(Vector3 position) => targetFocus = Clamp(position);

        public void SetZoom(float newDistance) => targetDistance = Mathf.Clamp(newDistance, MinDistance, MaxDistance);

        public bool ZoomLocked { get; set; }

        /// <summary>Camera flight at the end of a match: no input, slow glide and a gentle orbit.</summary>
        public bool Cinematic { get; private set; }

        public void StopFlight() => Cinematic = false;

        public void FlyTo(Vector3 position, float newDistance)
        {
            Cinematic = true;
            targetFocus = Clamp(position);
            targetDistance = Mathf.Clamp(newDistance, MinDistance, MaxDistance);
        }

        /// <summary>Current heading in degrees; the minimap turns with it.</summary>
        public float Yaw => yaw;

        /// <summary>Turns the camera smoothly to the heading yaw.</summary>
        public void TurnTo(float newYaw) => targetYaw = yaw + Mathf.DeltaAngle(yaw, newYaw);

        public void Tick(bool pointerOverUi)
        {
            float dt = Time.unscaledDeltaTime;
            Vector2 pan = Vector2.zero;

            Keyboard keyboard = Cinematic || ChatPanel.Typing ? null : Keyboard.current;
            if (keyboard != null && !keyboard.ctrlKey.isPressed)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) pan.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) pan.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) pan.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) pan.x -= 1f;
                if (keyboard.qKey.isPressed) targetYaw += 95f * dt;
                if (keyboard.eKey.isPressed) targetYaw -= 95f * dt;
            }

            Mouse mouse = Cinematic ? null : Mouse.current;
            if (Cinematic) targetYaw += 7f * dt;
            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();
                // Before the first movement Windows often reports the corner (0, 0)
                firstPointer ??= pointer;
                pointerMoved |= pointer != firstPointer.Value;
                if (pointerMoved && Application.isFocused && IsInsideWindow(pointer) && !mouse.leftButton.isPressed) pan += EdgePan(pointer);

                float scroll = mouse.scroll.ReadValue().y;
                if (!pointerOverUi && !ZoomLocked && Mathf.Abs(scroll) > 0.01f) SetZoom(targetDistance * Mathf.Pow(0.87f, Mathf.Sign(scroll)));
                Drag(mouse, pointer, pointerOverUi);
            }

            pan = Vector2.ClampMagnitude(pan, 1f);
            targetFocus += Quaternion.Euler(0f, yaw, 0f) * new Vector3(pan.x, 0f, pan.y) * ((targetDistance * 1.05f + 12f) * dt);
            targetFocus = Clamp(targetFocus);

            float follow = 1f - Mathf.Exp((Cinematic ? -1.6f : -13f) * dt);
            focus = Vector3.Lerp(focus, targetFocus, follow);
            distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp((Cinematic ? -1.2f : -10f) * dt));
            yaw = Mathf.Lerp(yaw, targetYaw, follow);
            Place();
        }

        void Drag(Mouse mouse, Vector2 pointer, bool pointerOverUi)
        {
            if (mouse.middleButton.wasPressedThisFrame && !pointerOverUi) dragAnchor = OnFocusPlane(pointer);
            if (!mouse.middleButton.isPressed) dragAnchor = null;
            if (dragAnchor == null) return;

            Vector3? current = OnFocusPlane(pointer);
            if (current == null) return;
            Vector3 shift = dragAnchor.Value - current.Value;
            shift.y = 0f;
            targetFocus = Clamp(focus + shift);
            focus = new Vector3(targetFocus.x, focus.y, targetFocus.z);
        }

        Vector3? OnFocusPlane(Vector2 pointer)
        {
            Ray ray = View.ScreenPointToRay(pointer);
            if (new Plane(Vector3.up, focus).Raycast(ray, out float enter) && enter < 400f) return ray.GetPoint(enter);
            return null;
        }

        static bool IsInsideWindow(Vector2 pointer) =>
            pointer.x >= 0f && pointer.y >= 0f && pointer.x <= Screen.width && pointer.y <= Screen.height;

        static Vector2 EdgePan(Vector2 pointer)
        {
            Vector2 pan = Vector2.zero;
            if (pointer.x < EdgePixels) pan.x = -1f;
            else if (pointer.x > Screen.width - EdgePixels) pan.x = 1f;
            if (pointer.y < EdgePixels) pan.y = -1f;
            else if (pointer.y > Screen.height - EdgePixels) pan.y = 1f;
            return pan;
        }

        Vector3 Clamp(Vector3 position) => map.OnGround(MapData.ClampToPlayArea(position, 10f));

        void Place()
        {
            // Flatter up close, steeper far away
            float close = Mathf.InverseLerp(CloseDistance, MinDistance, distance);
            float pitch = Mathf.Lerp(36f, 60f, Mathf.InverseLerp(CloseDistance, MaxDistance * 0.75f, distance)) - close * 18f;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 position = focus + Vector3.up * 1.2f - rotation * Vector3.forward * distance;
            position.y = Mathf.Max(position.y, map.HeightAt(position.x, position.z) + Mathf.Lerp(3f, 0.9f, close));
            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
