using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// Notifications on the left edge, like on a phone. Warnings stay until clicked away, information fades after a
    /// few seconds. A click on the text jumps to the place; the cross or a right click dismisses it. Idle colonists get their own entry.
    /// </summary>
    public sealed class AlertFeed
    {
        const int MaxEntries = 6;
        const float InfoSeconds = 6f;

        sealed class Entry
        {
            public VisualElement Box;
            public Label Text;
            public string Message;
            public Vector3? Place;
            public bool Sticky;
            public float Ends;
            public int Repeats = 1;
        }

        readonly GameBootstrap game;
        readonly VisualElement list;
        readonly List<Entry> entries = new List<Entry>();
        Entry idle;
        int idleCount, idleDismissedAt = -1;
        float nextIdleCheck;

        /// <summary>Location of the last message; the minimap shows a pulse there.</summary>
        public Vector3? LastPlace { get; private set; }
        public float LastTime { get; private set; } = -100f;

        /// <summary>Hidden while the settings screen is open: nothing there to act on yet.</summary>
        public void Hide(bool hidden) => list.style.display = hidden ? DisplayStyle.None : DisplayStyle.Flex;

        /// <summary>Tests: whether the notifications show.</summary>
        public bool Shown => list.resolvedStyle.display != DisplayStyle.None;

        /// <summary>Tests: number of notifications on screen.</summary>
        public int Count => entries.Count + (idle != null ? 1 : 0);

        public AlertFeed(VisualElement root, GameBootstrap owner)
        {
            game = owner;
            list = Ui.Add(root, "notes");
            list.pickingMode = PickingMode.Ignore;
            game.Colony.Alert += Show;
        }

        void Show(string text, AlertKind kind, Vector3? where)
        {
            if (where != null)
            {
                LastPlace = where;
                LastTime = Time.unscaledTime;
            }
            // The same message again updates the one on screen instead of piling up
            Entry same = entries.Find(entry => entry.Message == text);
            if (same != null)
            {
                same.Repeats++;
                same.Place = where ?? same.Place;
                same.Ends = Time.unscaledTime + InfoSeconds;
                Ui.SetText(same.Text, $"{text} ×{same.Repeats}");
                same.Box.BringToFront();
                return;
            }
            Entry fresh = Make(text, kind == AlertKind.Warning, where);
            entries.Add(fresh);
            while (entries.Count > MaxEntries) Remove(Oldest());
        }

        Entry Make(string text, bool sticky, Vector3? where)
        {
            var entry = new Entry { Message = text, Place = where, Sticky = sticky, Ends = Time.unscaledTime + InfoSeconds };
            entry.Box = Ui.Add(list, "note", true);
            entry.Box.AddToClassList(sticky ? "note-warning" : "note-info");
            entry.Text = Ui.AddLabel(entry.Box, text, "note-text");
            entry.Box.RegisterCallback<ClickEvent>(_ => Open(entry));
            Button close = Ui.AddButton(entry.Box, "", "×", "note-close", () => Dismiss(entry));
            close.RegisterCallback<ClickEvent>(click => click.StopPropagation());
            entry.Box.BringToFront();
            return entry;
        }

        void Open(Entry entry)
        {
            if (entry == idle)
            {
                game.Selection.NextIdleWorker();
                return;
            }
            if (entry.Place.HasValue) game.Camera.JumpTo(entry.Place.Value);
        }

        /// <summary>A right click on a note throws it away, like the cross.</summary>
        void DismissOnRightClick()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.rightButton.wasPressedThisFrame || list.panel == null) return;
            Vector2 screen = mouse.position.ReadValue();
            Vector2 point = RuntimePanelUtils.ScreenToPanel(list.panel, new Vector2(screen.x, Screen.height - screen.y));
            VisualElement picked = list.panel.Pick(point);
            if (picked == null) return;
            if (idle != null && (idle.Box == picked || idle.Box.Contains(picked)))
            {
                Dismiss(idle);
                return;
            }
            Entry hit = entries.Find(entry => entry.Box == picked || entry.Box.Contains(picked));
            if (hit != null) Dismiss(hit);
        }

        void Dismiss(Entry entry)
        {
            if (entry == idle)
            {
                idleDismissedAt = idleCount;
                idle.Box.RemoveFromHierarchy();
                idle = null;
                return;
            }
            Remove(entry);
        }

        // Information goes first, then the oldest warning
        Entry Oldest() => entries.Find(entry => !entry.Sticky) ?? entries[0];

        void Remove(Entry entry)
        {
            entry.Box.RemoveFromHierarchy();
            entries.Remove(entry);
        }

        public void Tick()
        {
            DismissOnRightClick();
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                Entry entry = entries[i];
                if (entry.Sticky) continue;
                float left = entry.Ends - Time.unscaledTime;
                if (left <= 0f) Remove(entry);
                else entry.Box.style.opacity = Mathf.Clamp01(left / 0.6f);
            }
            if (Time.unscaledTime >= nextIdleCheck)
            {
                nextIdleCheck = Time.unscaledTime + 1f;
                ShowIdle();
            }
        }

        /// <summary>One entry for all colonists without a task; dismissed, it comes back when more fall idle.</summary>
        void ShowIdle()
        {
            int count = 0;
            foreach (Unit unit in game.Units.Units)
            {
                if (unit.Alive && unit.Owner == game.Colony && unit.Worker != null && unit.Worker.IsIdle && unit.Inside == null) count++;
            }
            idleCount = count;
            if (count <= idleDismissedAt && count > 0) return;
            idleDismissedAt = count == 0 ? -1 : idleDismissedAt;
            if (count == 0)
            {
                if (idle != null) idle.Box.RemoveFromHierarchy();
                idle = null;
                return;
            }
            string text = count == 1 ? "1 colonist is idle. Click or press Tab" : $"{count} colonists are idle. Click or press Tab";
            if (idle == null) idle = Make(text, true, null);
            else Ui.SetText(idle.Text, text);
            idle.Box.AddToClassList("note-idle");
        }
    }
}
