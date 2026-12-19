using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>Bar at the top: stock, power, oxygen and units.</summary>
    public sealed class ResourceBar
    {
        readonly Colony colony;
        readonly Label[] stock = new Label[Cost.Kinds];
        readonly float[] shown = new float[Cost.Kinds];
        readonly Label power, oxygen, units, iceName;
        readonly VisualElement powerItem, oxygenItem, unitItem, powerFill, oxygenFill;

        readonly Button research;
        readonly VisualElement element;

        /// <summary>Hidden while the settings screen is open, so nothing distracts from setting up the match.</summary>
        public void Hide(bool hidden) => element.style.display = hidden ? DisplayStyle.None : DisplayStyle.Flex;

        /// <summary>Tests: whether the bar shows.</summary>
        public bool Shown => element.resolvedStyle.display != DisplayStyle.None;

        public ResourceBar(VisualElement root, Colony owner, System.Action openResearch, System.Action toggleHelp, System.Action toggleDiplomacy = null)
        {
            colony = owner;
            VisualElement bar = element = Ui.Add(root, "bar", true);
            for (int i = 0; i < Cost.Kinds; i++)
            {
                var kind = (ResourceKind)i;
                stock[i] = Item(bar, Glyph.Of(kind), kind.ToString(), out VisualElement item, out _);
                if (kind == ResourceKind.Ice) iceName = item.Q<Label>(className: "bar-name");
                shown[i] = colony.Stock(kind);
            }
            Ui.Add(bar, "bar-line");
            power = Item(bar, GlyphKind.Power, "Power", out powerItem, out powerFill);
            oxygen = Item(bar, GlyphKind.Oxygen, "Oxygen", out oxygenItem, out oxygenFill);
            units = Item(bar, GlyphKind.Units, "Units", out unitItem, out _);
            Ui.Add(bar, "bar-line");
            Ui.AddButton(bar, "help-button", "Controls  F1", "bar-button", toggleHelp);
            research = Ui.AddButton(bar, "research-button", "Research  F2", "bar-button", openResearch);
            if (toggleDiplomacy != null) Ui.AddButton(bar, "diplomacy-button", "Diplomacy  F3", "bar-button", toggleDiplomacy);
        }

        static Label Item(VisualElement bar, GlyphKind kind, string name, out VisualElement item, out VisualElement fill)
        {
            item = Ui.Add(bar, "bar-item");
            item.Add(new Glyph(kind));
            VisualElement text = Ui.Add(item, "bar-text");
            Label value = Ui.AddLabel(text, "", "bar-value");
            Ui.AddLabel(text, name, "bar-name");
            fill = null;
            if (kind != GlyphKind.Power && kind != GlyphKind.Oxygen) return value;
            fill = Ui.Add(Ui.Add(item, "bar-gauge"), "bar-gauge-fill");
            return value;
        }

        public void Tick()
        {
            for (int i = 0; i < Cost.Kinds; i++)
            {
                // Numbers roll smoothly to the new value
                float target = colony.Stock((ResourceKind)i);
                shown[i] = Mathf.Abs(target - shown[i]) < 0.6f ? target : Mathf.Lerp(shown[i], target, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
                Ui.SetText(stock[i], Mathf.RoundToInt(shown[i]).ToString());
            }
            // The electrolyzers' appetite always shows under the ice stock, also when it is nothing yet
            float drain = colony.IcePerMinute;
            Ui.SetText(iceName, $"Ice  -{drain:0}/min");
            iceName.EnableInClassList("bar-name-drain", drain >= 0.5f);
            Ui.SetText(power, $"{colony.PowerDemand:0} / {colony.PowerSupply:0}");
            Ui.SetText(oxygen, $"{colony.Persons} / {colony.OxygenSupply:0}");
            Ui.SetText(units, $"{colony.UnitCount} / {colony.UnitLimit}");
            powerItem.EnableInClassList("bar-warning", colony.PowerShort);
            oxygenItem.EnableInClassList("bar-warning", colony.Persons > colony.OxygenSupply + 0.01f);
            unitItem.EnableInClassList("bar-warning", colony.UnitCount >= colony.UnitLimit);
            Fill(powerFill, colony.StorageCapacity > 0f ? colony.StoredPower / colony.StorageCapacity : 0f);
            Fill(oxygenFill, colony.OxygenReserve);
            // Glows while a lab stands idle and nothing is queued
            research.EnableInClassList("bar-button-idle", false);
        }

        static void Fill(VisualElement fill, float share) => fill.style.height = Length.Percent(Mathf.Round(share * 100f));
    }
}
