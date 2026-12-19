using System.Collections.Generic;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// F3: every other player with their colour, faction and standing. Here alliances are offered, answered
    /// and ended (stage 9). Allies never attack each other, share their view and win together.
    /// </summary>
    public sealed class DiplomacyWindow
    {
        sealed class Row
        {
            public Colony Colony;
            public Label State;
            public Button Offer, Accept, Decline, End;
        }

        readonly GameBootstrap game;
        readonly VisualElement window;
        readonly List<Row> rows = new List<Row>();

        public bool IsOpen { get; private set; }

        public DiplomacyWindow(VisualElement root, GameBootstrap game)
        {
            this.game = game;
            window = Ui.Add(root, "diplomacy", true);
            window.name = "diplomacy";
            VisualElement head = Ui.Add(window, "research-head");
            Ui.AddLabel(head, "Diplomacy", "research-title");
            Ui.AddLabel(head, "Allies never attack each other, share their view and win together", "research-faction");
            Ui.AddButton(head, "diplomacy-close", "×", "research-close", () => Show(false));
            if (game.Colonies.Count <= 2)
            {
                Ui.AddLabel(window, "Alliances need three to eight players. Open more seats in the settings before the match", "diplomacy-note");
            }
            foreach (Colony colony in game.Colonies)
            {
                if (colony == game.Colony) continue;
                VisualElement line = Ui.Add(window, "diplomacy-row");
                VisualElement swatch = Ui.Add(line, "seat-swatch");
                swatch.style.backgroundColor = colony.Color;
                Ui.AddLabel(line, colony.Name, "diplomacy-name");
                Ui.AddLabel(line, MatchSettings.Describe(colony.Faction), "diplomacy-faction");
                var row = new Row { Colony = colony, State = Ui.AddLabel(line, "", "diplomacy-state") };
                Colony other = colony;
                row.Offer = Ui.AddButton(line, $"diplomacy-offer-{colony.Seat}", "Offer alliance", "diplomacy-button", () => Act(other, DiplomacyStep.Offer));
                row.Accept = Ui.AddButton(line, $"diplomacy-accept-{colony.Seat}", "Accept", "diplomacy-button", () => Act(other, DiplomacyStep.Accept));
                row.Decline = Ui.AddButton(line, $"diplomacy-decline-{colony.Seat}", "Decline", "diplomacy-button", () => Act(other, DiplomacyStep.Decline));
                row.End = Ui.AddButton(line, $"diplomacy-end-{colony.Seat}", "End alliance", "diplomacy-button", () => Act(other, DiplomacyStep.End));
                row.End.AddToClassList("diplomacy-danger");
                rows.Add(row);
            }
            Ui.AddLabel(window, $"An offer waits {Diplomacy.OfferSeconds:0} seconds for an answer. An alliance ends {Diplomacy.EndSeconds:0} seconds after it is cancelled, with a warning to both",
                "diplomacy-note");
            Show(false);
        }

        /// <summary>Through the orders, so a LAN guest's step is decided on the host like everything else.</summary>
        void Act(Colony other, DiplomacyStep step)
        {
            if (game.Match.State != MatchState.Running || game.Colony.Defeated) return;
            Orders.Issue(new Order { Kind = OrderKind.Diplomacy, A = other.Team, B = (int)step });
            Tick();
        }

        public void Toggle() => Show(!IsOpen);

        public void Show(bool visible)
        {
            IsOpen = visible;
            Ui.Show(window, visible);
            if (visible)
            {
                window.BringToFront();
                Tick();
            }
        }

        public void Tick()
        {
            if (!IsOpen) return;
            Colony me = game.Colony;
            foreach (Row row in rows)
            {
                Colony other = row.Colony;
                bool allied = Diplomacy.Allied(me, other);
                float ending = Diplomacy.EndingIn(me, other);
                bool incoming = Diplomacy.Offered(other, me), outgoing = Diplomacy.Offered(me, other);
                string state = other.Defeated ? "Out of the match"
                    : ending > 0f ? $"Allied · ends in {ending:0} s"
                    : allied ? "Allied"
                    : incoming ? $"Offers an alliance · {Diplomacy.OfferLeft(other, me):0} s"
                    : outgoing ? $"Offer sent · {Diplomacy.OfferLeft(me, other):0} s"
                    : "Hostile";
                Ui.SetText(row.State, state);
                row.State.EnableInClassList("diplomacy-allied", allied && !other.Defeated);
                row.State.EnableInClassList("diplomacy-hostile", !allied && !other.Defeated);
                bool out_ = other.Defeated || me.Defeated;
                string why = Diplomacy.WhyNotOffer(me, other);
                Ui.Show(row.Offer, !out_ && !allied && !incoming);
                row.Offer.SetEnabled(why == null);
                row.Offer.tooltip = why ?? "";
                Ui.Show(row.Accept, !out_ && incoming);
                Ui.Show(row.Decline, !out_ && incoming);
                Ui.Show(row.End, !out_ && allied && ending <= 0f);
            }
        }
    }
}
