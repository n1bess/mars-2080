using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MarsGame
{
    /// <summary>Selection by click, box, double click and Ctrl+number.</summary>
    public sealed class SelectionController
    {
        const float DragThreshold = 7f;
        const float DoubleClickSeconds = 0.32f;
        const float MinPickPixels = 16f;

        static readonly Key[] GroupKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
        };

        readonly UnitManager units;
        readonly BuildingManager buildings;
        readonly RtsCamera camera;
        readonly List<Unit> selected = new List<Unit>();
        readonly List<Unit>[] groups = new List<Unit>[GroupKeys.Length];
        Vector2? pressedAt;
        float lastClickTime = -1f;
        Unit lastClicked;
        float lastGroupTime = -1f;
        int lastGroup = -1;

        public IReadOnlyList<Unit> Selected => selected;
        public Building SelectedBuilding { get; private set; }
        public ResourceNode SelectedNode { get; private set; }
        public event Action Changed;

        /// <summary>Selection box in screen pixels, or null.</summary>
        public Rect? DragBox { get; private set; }

        public SelectionController(UnitManager unitManager, BuildingManager buildingManager, RtsCamera rtsCamera)
        {
            unitManager.Died += Forget;
            units = unitManager;
            buildings = buildingManager;
            camera = rtsCamera;
        }

        public void Tick(bool pointerOverUi)
        {
            Keyboard keyboard = ChatPanel.Typing ? null : Keyboard.current;
            bool add = keyboard != null && keyboard.shiftKey.isPressed;
            if (Mouse.current != null) TickMouse(Mouse.current, add, pointerOverUi);
            if (keyboard != null) TickKeyboard(keyboard);
        }

        public void Cancel()
        {
            pressedAt = null;
            DragBox = null;
        }

        void TickMouse(Mouse mouse, bool add, bool pointerOverUi)
        {
            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame && !pointerOverUi) pressedAt = pointer;
            if (pressedAt == null) return;

            Vector2 start = pressedAt.Value;
            if (DragBox != null || Vector2.Distance(start, pointer) > DragThreshold)
            {
                Vector2 min = Vector2.Min(start, pointer);
                Vector2 max = Vector2.Max(start, pointer);
                DragBox = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }

            if (mouse.leftButton.isPressed) return;
            if (DragBox != null) SelectInBox(DragBox.Value, add);
            else Click(pointer, add);
            Cancel();
        }

        void TickKeyboard(Keyboard keyboard)
        {
            for (int i = 0; i < GroupKeys.Length; i++)
            {
                if (!keyboard[GroupKeys[i]].wasPressedThisFrame) continue;
                if (keyboard.ctrlKey.isPressed) groups[i] = new List<Unit>(selected);
                else if (groups[i] != null && groups[i].Count > 0) RecallGroup(i);
            }
            if (keyboard.tabKey.wasPressedThisFrame) NextIdleWorker();
            if (!keyboard.spaceKey.wasPressedThisFrame) return;
            if (selected.Count > 0) camera.JumpTo(Middle(selected));
            else if (SelectedBuilding != null) camera.JumpTo(SelectedBuilding.Position);
            else if (SelectedNode != null) camera.JumpTo(SelectedNode.Position);
        }

        /// <summary>Cycles through workers without a task.</summary>
        public void NextIdleWorker()
        {
            int count = units.Units.Count;
            int from = selected.Count == 1 ? IndexOf(selected[0]) + 1 : 0;
            for (int i = 0; i < count; i++)
            {
                Unit unit = units.Units[(from + i) % count];
                if (unit.Worker == null || !unit.Worker.IsIdle || !unit.Owner.IsPlayer || unit.Inside != null) continue;
                Replace(new[] { unit });
                camera.JumpTo(unit.Position);
                return;
            }
        }

        int IndexOf(Unit wanted)
        {
            for (int i = 0; i < units.Units.Count; i++)
            {
                if (units.Units[i] == wanted) return i;
            }
            return -1;
        }

        void RecallGroup(int index)
        {
            Replace(groups[index]);
            if (lastGroup == index && Time.unscaledTime - lastGroupTime < DoubleClickSeconds) camera.JumpTo(Middle(selected));
            lastGroup = index;
            lastGroupTime = Time.unscaledTime;
        }

        void Click(Vector2 pointer, bool add)
        {
            Unit unit = Pick(pointer);
            bool doubleClick = unit != null && unit == lastClicked && Time.unscaledTime - lastClickTime < DoubleClickSeconds;
            lastClicked = unit;
            lastClickTime = Time.unscaledTime;

            if (doubleClick)
            {
                SelectInView(unit.Type, add);
            }
            else if (unit == null)
            {
                if (!add) SelectObject(pointer);
            }
            else if (!add) Replace(new[] { unit });
            else if (unit.Selected) Remove(unit);
            else Add(new[] { unit });
        }

        void SelectObject(Vector2 pointer)
        {
            Replace(Array.Empty<Unit>());
            buildings.Pick(camera.View.ScreenPointToRay(pointer), out Building building, out ResourceNode node);
            if (building != null) Select(building);
            else if (node != null)
            {
                SelectedNode = node;
                node.Selected = true;
                Changed?.Invoke();
            }
        }

        public void Clear() => Replace(Array.Empty<Unit>());

        public void Select(Building building)
        {
            Replace(Array.Empty<Unit>());
            SelectedBuilding = building;
            building.Selected = true;
            Changed?.Invoke();
        }

        void ReleaseObjects()
        {
            if (SelectedBuilding != null) SelectedBuilding.Selected = false;
            if (SelectedNode != null) SelectedNode.Selected = false;
            SelectedBuilding = null;
            SelectedNode = null;
        }

        void SelectInBox(Rect box, bool add) => SelectWhere(unit => IsInside(unit, box), add);

        void SelectInView(UnitType type, bool add)
        {
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            SelectWhere(unit => unit.Type == type && IsInside(unit, screen), add);
        }

        void SelectWhere(Predicate<Unit> matches, bool add)
        {
            var found = new List<Unit>();
            foreach (Unit unit in units.Units)
            {
                if (unit.Owner.IsPlayer && unit.Inside == null && matches(unit)) found.Add(unit);
            }
            if (add) Add(found);
            else Replace(found);
        }

        bool IsInside(Unit unit, Rect area) => TryProject(unit.Center, out Vector2 screen) && area.Contains(screen);

        /// <summary>Nearest unit at the mouse cursor, generous when drawn small.</summary>
        Unit Pick(Vector2 pointer) => Pick(pointer, unit => unit.Owner.IsPlayer && unit.Inside == null);

        /// <summary>Own Transport Rover at the mouse cursor, or null.</summary>
        public Unit CarrierAt(Vector2 pointer) => Pick(pointer, unit => unit.Owner.IsPlayer && unit.Type.Seats > 0 && !unit.Selected);

        /// <summary>Visible enemy at the mouse cursor, or null.</summary>
        public Unit EnemyAt(Vector2 pointer) => Pick(pointer, unit => Diplomacy.HostileToPlayer(unit.Owner) && unit.Shown);

        Unit Pick(Vector2 pointer, Predicate<Unit> allowed)
        {
            Unit best = null;
            float bestScore = 1f;
            foreach (Unit unit in units.Units)
            {
                if (!allowed(unit)) continue;
                if (!TryProject(unit.Center, out Vector2 screen)) continue;
                TryProject(unit.Center + camera.transform.up * Mathf.Max(unit.Type.Radius, unit.Type.Height * 0.5f), out Vector2 edge);
                float reach = Mathf.Max(MinPickPixels, Vector2.Distance(screen, edge) * 1.1f);
                float score = Vector2.Distance(screen, pointer) / reach;
                if (score >= bestScore) continue;
                bestScore = score;
                best = unit;
            }
            return best;
        }

        bool TryProject(Vector3 world, out Vector2 screen)
        {
            Vector3 point = camera.View.WorldToScreenPoint(world);
            screen = point;
            return point.z > 0f;
        }

        public void Select(IEnumerable<Unit> newUnits) => Replace(newUnits);

        void Replace(IEnumerable<Unit> newUnits)
        {
            var next = new List<Unit>(newUnits);
            foreach (Unit unit in selected) unit.Selected = false;
            selected.Clear();
            ReleaseObjects();
            Add(next);
        }

        void Add(IEnumerable<Unit> newUnits)
        {
            foreach (Unit unit in newUnits)
            {
                if (selected.Count == 0) ReleaseObjects();
                if (unit.Selected) continue;
                unit.Selected = true;
                selected.Add(unit);
            }
            Changed?.Invoke();
        }

        /// <summary>The fallen leave the selection and groups.</summary>
        void Forget(Unit unit)
        {
            foreach (List<Unit> group in groups) group?.Remove(unit);
            if (selected.Remove(unit)) Changed?.Invoke();
        }

        void Remove(Unit unit)
        {
            unit.Selected = false;
            selected.Remove(unit);
            Changed?.Invoke();
        }

        static Vector3 Middle(List<Unit> list)
        {
            Vector3 sum = Vector3.zero;
            foreach (Unit unit in list) sum += unit.Position;
            return sum / list.Count;
        }
    }
}
