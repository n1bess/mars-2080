using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// LAN chat (stage 11): Enter opens a line to the allies, Shift+Enter one to everyone; Enter sends, Esc closes.
    /// The last lines show above the selection panel for a few seconds, all recent ones while the line is open.
    /// Map pings show here, too: a click on one moves the camera there.
    /// </summary>
    public sealed class ChatPanel
    {
        const int ShownLines = 6;
        const int OpenLines = 10;
        const int KeptLines = 40;
        const float LineSeconds = 15f;

        sealed class Line
        {
            public VisualElement Row;
            public float Ends;
        }

        /// <summary>The keyboard belongs to the chat line: while it is open and in the frame it closes.</summary>
        public static bool Typing => open || closedFrame == Time.frameCount;

        static bool open;
        static int closedFrame = -1;

        readonly GameBootstrap game;
        readonly VisualElement box, log, input;
        readonly Label to;
        readonly TextField field;
        readonly List<Line> lines = new List<Line>();
        bool toAll;

        /// <summary>Tests: lines and pings received so far, and the last one.</summary>
        public int Received { get; private set; }
        public TalkLine? Last { get; private set; }

        public bool IsOpen => open;

        public ChatPanel(VisualElement root, GameBootstrap owner)
        {
            game = owner;
            open = false;
            closedFrame = -1;
            box = Ui.Add(root, "chat");
            box.name = "chat";
            box.pickingMode = PickingMode.Ignore;
            log = Ui.Add(box, "chat-log");
            log.pickingMode = PickingMode.Ignore;
            input = Ui.Add(box, "chat-input", true);
            to = Ui.AddLabel(input, "", "chat-to");
            field = new TextField { name = "chat-field", maxLength = LanMatch.ChatLength };
            field.AddToClassList("chat-field");
            input.Add(field);
            // A click elsewhere in the display ends typing; the Enter that sends may blur the field first
            field.RegisterCallback<FocusOutEvent>(_ =>
            {
                Keyboard keyboard = Keyboard.current;
                if (open && (keyboard == null || !(keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed))) Close();
            });
            Ui.Show(input, false);
            LanMatch.Heard += Hear;
        }

        public void Dispose()
        {
            LanMatch.Heard -= Hear;
            open = false;
        }

        /// <summary>Opens, sends and closes the chat line. Called before anything else reads the keyboard.</summary>
        public void TickKeys(Keyboard keyboard, bool allowed)
        {
            if (open && !allowed)
            {
                Close();
                return;
            }
            if (keyboard == null) return;
            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            if (open)
            {
                if (enter)
                {
                    LanMatch.Current?.Say(field.value, toAll);
                    Close();
                }
                else if (keyboard.escapeKey.wasPressedThisFrame) Close();
                return;
            }
            if (enter && allowed && closedFrame != Time.frameCount) Open(keyboard.shiftKey.isPressed);
        }

        public void Open(bool all)
        {
            open = true;
            toAll = all;
            to.text = Addressee();
            field.value = "";
            Ui.Show(input, true);
            box.BringToFront();
            // The field takes the keys once it is laid out
            field.schedule.Execute(() => { if (open) field.Focus(); });
            Arrange();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            closedFrame = Time.frameCount;
            field.value = "";
            Ui.Show(input, false);
            field.Blur();
            Arrange();
        }

        /// <summary>Tests: types and sends a line as a player would.</summary>
        public void SendForTest(string text, bool all)
        {
            Open(all);
            field.value = text;
            LanMatch.Current?.Say(field.value, toAll);
            Close();
        }

        /// <summary>Whom the open line goes to, as its label says.</summary>
        public string Addressee()
        {
            Colony me = game.Colony;
            if (me.Defeated) return "To others who are out:";
            if (toAll) return "To everyone:";
            foreach (Colony other in game.Colonies)
            {
                if (other != me && Diplomacy.Allied(me, other) && MatchSettings.Seats[other.Seat].Kind == SeatKind.Human) return "To allies:";
            }
            return "To allies (none of them human):";
        }

        void Hear(TalkLine heard)
        {
            Received++;
            Last = heard;
            Colony from = heard.From;
            VisualElement row = Ui.Add(log, "chat-line", heard.Place.HasValue);
            if (heard.All) Plain(row, "[All]", "chat-all");
            Label name = Plain(row, heard.Place.HasValue ? from.Name : from.Name + ":", "chat-name");
            name.style.color = NameColor(from);
            Plain(row, heard.Place.HasValue ? "marks a place" : heard.Text, heard.Place.HasValue ? "chat-text chat-mark" : "chat-text");
            if (heard.Place.HasValue)
            {
                Vector3 place = heard.Place.Value;
                row.RegisterCallback<ClickEvent>(_ => game.Camera.JumpTo(place));
                game.Pings.Show(place, NameColor(from));
                Sound.Flat(SoundKind.Marker, 0.7f);
            }
            else if (from != game.Colony) Sound.Flat(SoundKind.Chat, 0.5f);
            lines.Add(new Line { Row = row, Ends = Time.unscaledTime + LineSeconds });
            while (lines.Count > KeptLines)
            {
                lines[0].Row.RemoveFromHierarchy();
                lines.RemoveAt(0);
            }
            Arrange();
        }

        /// <summary>Text exactly as typed: tags show as written instead of changing the look.</summary>
        static Label Plain(VisualElement parent, string text, string classes)
        {
            Label label = Ui.AddLabel(parent, "", "chat-part");
            foreach (string name in classes.Split(' ')) label.AddToClassList(name);
            label.enableRichText = false;
            label.text = text;
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        /// <summary>The sender's colour, a little lighter so it reads on the dark background.</summary>
        public static Color NameColor(Colony colony) => Color.Lerp(colony.Color, Color.white, 0.3f);

        void Arrange()
        {
            float now = Time.unscaledTime;
            int first = Mathf.Max(0, lines.Count - (open ? OpenLines : ShownLines));
            for (int i = 0; i < lines.Count; i++)
            {
                Line line = lines[i];
                bool visible = i >= first && (open || line.Ends > now);
                Ui.Show(line.Row, visible);
                line.Row.style.opacity = open ? 1f : Mathf.Clamp01((line.Ends - now) / 1.5f);
            }
        }

        public void Tick()
        {
            if (lines.Count > 0) Arrange();
        }
    }
}
