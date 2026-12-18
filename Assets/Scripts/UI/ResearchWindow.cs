using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// The research tree: five columns of cards. Left click queues an entry and pays for it,
    /// right click takes it back with a full refund. The next free Command Center picks it up.
    /// </summary>
    public sealed class ResearchWindow
    {
        sealed class Card
        {
            public ResearchType Type;
            public Button Button;
            public Label State;
            public VisualElement Price;
            public VisualElement Fill;
        }

        static readonly (string title, System.Func<ResearchType, bool> holds)[] Columns =
        {
            ("Supply", type => type.Branch == ResearchBranch.Supply),
            ("Industry", type => type.Branch == ResearchBranch.Industry),
            ("Military", type => type.Branch == ResearchBranch.Military),
            ("Terraforming", type => type.Branch == ResearchBranch.Terraforming)
        };

        readonly Colony colony;
        readonly VisualElement window;
        readonly Label labs, footer;
        readonly List<Card> cards = new List<Card>();
        Card hovered;

        // Kept as a field: the resolved style only changes after the next layout pass, so Esc right after opening missed it
        public bool IsOpen { get; private set; }

        public ResearchWindow(VisualElement root, Colony owner)
        {
            colony = owner;
            window = Ui.Add(root, "research", true);
            VisualElement head = Ui.Add(window, "research-head");
            Ui.AddLabel(head, "Research", "research-title");
            Ui.AddLabel(head, MatchSettings.Describe(colony.Faction) + (colony.Faction == Faction.Tharsis ? " · 15 % cheaper" : ""), "research-faction");
            labs = Ui.AddLabel(head, "", "research-labs");
            Ui.AddButton(head, "research-close", "×", "research-close", () => Show(false));

            VisualElement columns = Ui.Add(window, "research-columns");
            foreach ((string title, System.Func<ResearchType, bool> holds) in Columns)
            {
                VisualElement column = Ui.Add(columns, "research-column");
                Ui.AddLabel(column, title, "research-branch");
                var entries = new List<ResearchType>();
                foreach (ResearchType type in ResearchType.All)
                {
                    if (holds(type)) entries.Add(type);
                }
                entries.Sort((a, b) => a.Row.CompareTo(b.Row));
                foreach (ResearchType type in entries) cards.Add(MakeCard(column, type));
            }
            footer = Ui.AddLabel(window, "", "research-footer");
            Show(false);
        }

        Card MakeCard(VisualElement column, ResearchType type)
        {
            var card = new Card { Type = type };
            card.Button = Ui.AddButton(column, $"research-{type.Kind}", "", "research-card", () => Order(card));
            VisualElement top = Ui.Add(card.Button, "research-card-top");
            Ui.AddLabel(top, type.NameFor(colony.Faction), "research-name");
            card.Price = Ui.Add(top, "price");
            ShowPrice(card);
            card.State = Ui.AddLabel(card.Button, "", "research-state");
            card.Fill = Ui.Add(Ui.Add(card.Button, "research-gauge"), "research-gauge-fill");
            card.Button.RegisterCallback<PointerEnterEvent>(_ => hovered = card);
            card.Button.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (hovered == card) hovered = null;
            });
            // Right click takes a queued or running entry back
            card.Button.RegisterCallback<PointerDownEvent>(down =>
            {
                if (down.button != 1) return;
                Orders.Issue(new Order { Kind = OrderKind.CancelResearch, A = (int)type.Kind });
                down.StopPropagation();
            }, TrickleDown.TrickleDown);
            return card;
        }

        void ShowPrice(Card card)
        {
            card.Price.Clear();
            Cost cost = colony.Research.CostOf(card.Type);
            for (int i = 0; i < Cost.Kinds; i++)
            {
                var kind = (ResourceKind)i;
                if (cost[kind] == 0) continue;
                card.Price.Add(new Glyph(Glyph.Of(kind)));
                Ui.AddLabel(card.Price, cost[kind].ToString(), "price-text");
            }
        }

        void Order(Card card)
        {
            ResearchKind kind = card.Type.Kind;
            if (colony.Research.StateOf(kind) != ResearchState.Available) return;
            string reason = colony.Research.WhyNot(kind);
            if (reason != null)
            {
                colony.Notify(reason, AlertKind.Warning, null, 1f);
                return;
            }
            Orders.Issue(new Order { Kind = OrderKind.Research, A = (int)kind });
        }

        public void Toggle() => Show(!IsOpen);

        public void Show(bool visible)
        {
            Ui.Show(window, visible);
            IsOpen = visible;
            hovered = null;
            if (visible) Tick();
        }

        public void Tick()
        {
            if (!IsOpen) return;
            ResearchBook book = colony.Research;
            int working = 0, total = 0;
            foreach (Building building in colony.Buildings)
            {
                if (building.Type.Kind != BuildingKind.CommandCenter || !building.IsFinished || !building.Alive) continue;
                total++;
                working += book.WorkOf(building).HasValue ? 1 : 0;
            }
            Ui.SetText(labs, total == 0
                ? "No Command Center: research waits until one stands"
                : $"Command Centers at work {working} / {total} · each researches one entry at a time");
            labs.EnableInClassList("research-labs-warning", total == 0);

            foreach (Card card in cards)
            {
                ResearchKind kind = card.Type.Kind;
                ResearchState state = book.StateOf(kind);
                card.Button.EnableInClassList("research-available", state == ResearchState.Available);
                card.Button.EnableInClassList("research-queued", state == ResearchState.Queued);
                card.Button.EnableInClassList("research-running", state == ResearchState.Running);
                card.Button.EnableInClassList("research-done", state == ResearchState.Done);
                card.Button.EnableInClassList("research-short", state == ResearchState.Available && !colony.CanAfford(book.CostOf(card.Type)));
                float share = state == ResearchState.Done ? 1f : book.Progress(kind);
                card.Fill.style.width = Length.Percent(Mathf.Round(share * 100f));
                Ui.SetText(card.State, StateText(card.Type, state));
            }
            Ui.SetText(footer, hovered != null ? Explain(hovered.Type) : "Left click: research · Right click: cancel with full refund · F2 or Esc: close");
        }

        string StateText(ResearchType type, ResearchState state)
        {
            ResearchBook book = colony.Research;
            switch (state)
            {
                case ResearchState.Done:
                    return "Done";
                case ResearchState.Running:
                    return $"Researching {book.Progress(type.Kind) * 100f:0} %";
                case ResearchState.Queued:
                    int place = 1;
                    foreach (ResearchKind kind in book.Queue)
                    {
                        if (kind == type.Kind) break;
                        place++;
                    }
                    return $"Queued, place {place}";
                default:
                    return $"{book.SecondsOf(type):0} s";
            }
        }

        string Explain(ResearchType type)
        {
            string text = type.DescribeFor(colony.Faction);
            ResearchState state = colony.Research.StateOf(type.Kind);
            if (state == ResearchState.Available && colony.Research.WhyNot(type.Kind) is string reason) text += $". {reason}";
            return text;
        }
    }
}
