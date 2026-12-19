using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MarsGame
{
    /// <summary>Places a new building: hologram at the mouse cursor, power supply range on the ground.</summary>
    public sealed class BuildPlacer
    {
        const int MaxCircles = 64;
        const float WheelStep = 15f;
        // From this many pixels on, the click becomes a turn
        const float DragPixels = 14f;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int CirclesId = Shader.PropertyToID("_PowerCircles");
        static readonly int CountId = Shader.PropertyToID("_PowerCircleCount");
        static readonly int PreviewId = Shader.PropertyToID("_PowerPreview");
        static readonly int StrengthId = Shader.PropertyToID("_PowerOverlay");
        static readonly int RangeId = Shader.PropertyToID("_RangeCircle");
        Vector3 ghostPoint;
        float rangeStrength;
        static readonly Color Good = new Color(0.25f, 0.95f, 1.3f, 0.55f);
        static readonly Color Bad = new Color(1.6f, 0.22f, 0.12f, 0.6f);

        readonly MapData map;
        readonly RtsCamera camera;
        readonly SelectionController selection;
        readonly BuildingManager buildings;
        readonly Colony colony;
        readonly GameAssets assets;
        readonly Material material, refused;
        readonly List<GameObject> line = new List<GameObject>();
        readonly List<Vector3> linePoints = new List<Vector3>();
        float lineYaw;
        readonly Vector4[] circles = new Vector4[MaxCircles];
        GameObject ghost;
        float yaw;
        float overlay;
        bool pressing;
        Vector3 anchor;
        Vector2 pressedAt;
        // Direction a wall line must follow to join an existing wall, while one is suggested
        Vector3? wallDirection;
        bool gateInWall, fixedYaw;

        public BuildingType Type { get; private set; }
        public bool IsActive => Type != null;
        public float Yaw => yaw;

        /// <summary>Why the spot does not fit, or null.</summary>
        public string Problem { get; private set; }

        /// <summary>Marks the deposit an Auto Drill would mine.</summary>
        public MoveMarkers Markers { get; set; }

        /// <summary>What the placement will do (wall snapping, the deposit a drill would mine), or null.</summary>
        public string Hint { get; private set; }

        public BuildPlacer(MapData mapData, RtsCamera rtsCamera, SelectionController selectionController, BuildingManager manager, Colony owner, GameAssets gameAssets, float startYaw)
        {
            map = mapData;
            camera = rtsCamera;
            selection = selectionController;
            buildings = manager;
            colony = owner;
            assets = gameAssets;
            material = new Material(gameAssets.GhostMaterial);
            refused = new Material(gameAssets.GhostMaterial);
            refused.SetColor(ColorId, Bad);
            yaw = startYaw;
            Shader.SetGlobalFloat(StrengthId, 0f);
        }

        public void Begin(BuildingType type)
        {
            Cancel();
            if (!colony.CanAfford(type.Cost))
            {
                colony.TrySpend(type.Cost); // reports what is missing
                return;
            }
            Type = type;
            ghost = new GameObject("Blueprint");
            new ArtModel(assets.ModelOf(type.Kind), ghost.transform, material, material, colony.Faction);
            foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ghost.SetActive(false);
        }

        public void Cancel()
        {
            if (ghost != null) Object.Destroy(ghost);
            ghost = null;
            foreach (GameObject piece in line) Object.Destroy(piece);
            line.Clear();
            linePoints.Clear();
            Type = null;
            pressing = false;
            Problem = null;
            Hint = null;
        }

        /// <summary>Runs before selection and commands, because while placing it owns the mouse clicks.</summary>
        public void Tick(bool pointerOverUi)
        {
            ShowPower();
            ShowRange();
            if (!IsActive || Mouse.current == null) return;
            Keyboard keyboard = ChatPanel.Typing ? null : Keyboard.current;
            Mouse mouse = Mouse.current;
            if (mouse.rightButton.wasPressedThisFrame || !HasBuilder())
            {
                Cancel();
                return;
            }
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) yaw = Mathf.Repeat(yaw + 45f, 360f);
            float scroll = mouse.scroll.ReadValue().y;
            if (!pointerOverUi && Mathf.Abs(scroll) > 0.01f) yaw = Mathf.Repeat(yaw - Mathf.Sign(scroll) * WheelStep, 360f);

            Vector2 screen = mouse.position.ReadValue();
            bool onMap = map.Raycast(camera.View.ScreenPointToRay(screen), out Vector3 point);
            if (pressing && Type.Kind == BuildingKind.Wall)
            {
                // Walls are drawn as a line
                if (onMap && (screen - pressedAt).magnitude > DragPixels) DrawLine(anchor, point);
                if (!mouse.leftButton.isPressed)
                {
                    pressing = false;
                    PlaceLine(keyboard != null && keyboard.shiftKey.isPressed);
                }
                return;
            }
            if (pressing)
            {
                // Hold and drag: the front faces where the mouse is (not for a gate set into a wall)
                if (!fixedYaw && onMap && (screen - pressedAt).magnitude > DragPixels)
                {
                    Vector3 toward = point - anchor;
                    yaw = Mathf.Repeat(Mathf.Round(Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg / 5f) * 5f, 360f);
                }
                point = anchor;
                onMap = true;
            }
            else
            {
                onMap &= !pointerOverUi;
                wallDirection = null;
                gateInWall = false;
                if (onMap && Type.Kind == BuildingKind.Wall && buildings.WallSnap(point, colony, out Vector3 start, out Vector3 direction))
                {
                    // Suggestion: join the wall under the cursor, turned the way it would run
                    point = start;
                    yaw = Mathf.Atan2(-direction.z, direction.x) * Mathf.Rad2Deg;
                    wallDirection = direction;
                }
                else if (onMap && Type.Kind == BuildingKind.Gate && buildings.GateSnap(point, colony, out Vector3 spot, out float wallYaw))
                {
                    point = spot;
                    yaw = wallYaw;
                    gateInWall = true;
                }
            }
            ghost.SetActive(onMap);
            if (!onMap) return;

            bool fits = buildings.CanPlace(Type, point, yaw, out string reason);
            Problem = reason;
            Hint = gateInWall ? "Gate set into the wall: replaces two wall pieces, their iron comes back"
                : wallDirection.HasValue ? "Joins the wall: drag to draw it the suggested way, or move the cursor to another side" : null;
            if (Type.NeedsDeposit)
            {
                ResourceNode deposit = buildings.DepositNextTo(Type, buildings.Settle(Type, point, yaw, out _), Quaternion.Euler(0f, yaw, 0f), BuildingManager.DrillRange);
                if (deposit != null)
                {
                    Markers?.Show(deposit.Position, Vector3.up, ResourceNode.Radius);
                    Hint = $"Nearest deposit: {deposit.Kind}, {deposit.Amount} left"
                        + (fits ? $". Later it moves on to the next one within {BuildingManager.DrillRange:0} m" : ". Move closer to drill it");
                }
            }
            ghost.transform.SetPositionAndRotation(buildings.Settle(Type, point, yaw, out _), Quaternion.Euler(0f, yaw, 0f));
            material.SetColor(ColorId, fits ? Good : Bad);
            Shader.SetGlobalVector(PreviewId, new Vector4(point.x, point.z, fits ? Type.SupplyRadius : 0f, 0f));
            ghostPoint = point;
            if (!pressing && mouse.leftButton.wasPressedThisFrame)
            {
                pressing = true;
                anchor = point;
                pressedAt = screen;
                fixedYaw = gateInWall;
                linePoints.Clear();
                linePoints.Add(point);
                lineYaw = yaw;
            }
            else if (pressing && !mouse.leftButton.isPressed)
            {
                pressing = false;
                Place(anchor, keyboard != null && keyboard.shiftKey.isPressed);
            }
        }

        bool HasBuilder()
        {
            foreach (Unit unit in selection.Selected)
            {
                if (unit.Worker != null && unit.Worker.CanBuild) return true;
            }
            return false;
        }

        void Place(Vector3 point, bool keepGoing)
        {
            if (!buildings.CanPlace(Type, point, yaw, out _)) return;
            Orders.Issue(new Order
            {
                Kind = OrderKind.Place, Units = Order.For(OrderKind.Place, selection.Selected).Units,
                A = (int)Type.Kind, Point = point, Yaw = yaw, Append = keepGoing,
            });
            if (!keepGoing || !colony.CanAfford(Type.Cost)) Cancel();
        }

        /// <summary>Wall pieces from the start point to the mouse, end to end.</summary>
        void DrawLine(Vector3 from, Vector3 to)
        {
            Vector3 along = to - from;
            along.y = 0f;
            // Joining a wall: the line only runs the suggested way
            if (wallDirection is Vector3 fixedDirection) along = fixedDirection * Mathf.Max(0f, Vector3.Dot(along, fixedDirection));
            float length = along.magnitude;
            Vector3 direction = wallDirection ?? (length > 0.01f ? along / length : Vector3.right);
            lineYaw = Mathf.Atan2(-direction.z, direction.x) * Mathf.Rad2Deg;
            int count = Mathf.Clamp(Mathf.FloorToInt(length / Type.Size.x + 0.5f) + 1, 1, 40);
            linePoints.Clear();
            for (int i = 0; i < count; i++) linePoints.Add(from + direction * (i * Type.Size.x));
            while (line.Count < count - 1)
            {
                var piece = new GameObject("Wall plan");
                new ArtModel(assets.ModelOf(Type.Kind), piece.transform, material, material, colony.Faction);
                foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>()) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.Add(piece);
            }
            int affordable = Mathf.Max(1, colony.Stock(ResourceKind.Iron) / Mathf.Max(1, Type.Cost.Iron));
            Problem = count > affordable ? $"Iron for {affordable} of {count} wall pieces" : null;
            for (int i = 0; i < line.Count + 1; i++)
            {
                GameObject piece = i == 0 ? ghost : line[i - 1];
                bool used = i < count;
                piece.SetActive(used);
                if (!used) continue;
                bool fits = i < affordable && buildings.CanPlace(Type, linePoints[i], lineYaw, out _);
                piece.transform.SetPositionAndRotation(buildings.Settle(Type, linePoints[i], lineYaw, out _), Quaternion.Euler(0f, lineYaw, 0f));
                foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = fits ? material : refused;
            }
            material.SetColor(ColorId, Good);
        }

        void PlaceLine(bool keepGoing)
        {
            bool first = true;
            foreach (Vector3 point in linePoints)
            {
                if (!colony.CanAfford(Type.Cost)) break;
                if (!buildings.CanPlace(Type, point, lineYaw, out _)) continue;
                Orders.Issue(new Order
                {
                    Kind = OrderKind.Place, Units = Order.For(OrderKind.Place, selection.Selected).Units,
                    A = (int)Type.Kind, Point = point, Yaw = lineYaw, Append = keepGoing || !first,
                });
                first = false;
            }
            yaw = lineYaw;
            wallDirection = null;
            foreach (GameObject piece in line) Object.Destroy(piece);
            line.Clear();
            foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
            if (!keepGoing || !colony.CanAfford(Type.Cost)) Cancel();
        }

        /// <summary>The reach of the turret or Sensor Mast being placed, or of the selected one.</summary>
        void ShowRange()
        {
            Vector3 center = default;
            float range = 0f;
            if (IsActive && Type.ShownRange > 0f)
            {
                center = ghostPoint;
                range = Type.ShownRange;
            }
            else if (selection.SelectedBuilding is Building selected && selected.Type.ShownRange > 0f)
            {
                center = selected.Position;
                range = selected.Type.ShownRange;
            }
            rangeStrength = Mathf.MoveTowards(rangeStrength, range > 0f ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (range > 0f || rangeStrength <= 0f) lastRange = new Vector4(center.x, center.z, range, 0f);
            lastRange.w = rangeStrength;
            Shader.SetGlobalVector(RangeId, lastRange);
        }

        Vector4 lastRange;

        void ShowPower()
        {
            bool visible = IsActive || (selection.SelectedBuilding != null && selection.SelectedBuilding.Type.SpreadsPower);
            overlay = Mathf.MoveTowards(overlay, visible ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            Shader.SetGlobalFloat(StrengthId, overlay);
            if (!IsActive) Shader.SetGlobalVector(PreviewId, Vector4.zero);
            if (overlay <= 0f) return;

            int count = 0;
            foreach (Building building in colony.Buildings)
            {
                if (!building.Type.SpreadsPower || count == MaxCircles) continue;
                circles[count++] = new Vector4(building.Position.x, building.Position.z, building.Type.SupplyRadius, 0f);
            }
            Shader.SetGlobalVectorArray(CirclesId, circles);
            Shader.SetGlobalFloat(CountId, count);
        }
    }
}
