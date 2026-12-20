using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>Small helpers for building the display.</summary>
    public static class Ui
    {
        public static VisualElement Add(VisualElement parent, string className, bool clickable = false)
        {
            var element = new VisualElement { pickingMode = clickable ? PickingMode.Position : PickingMode.Ignore };
            element.AddToClassList(className);
            parent.Add(element);
            return element;
        }

        /// <summary>"MARS 2080" at the top of a menu, coloured like the start page: MARS light, 2080 orange (1.1).</summary>
        public static VisualElement AddTitle(VisualElement parent)
        {
            VisualElement row = Add(parent, "menu-title");
            row.name = "menu-title";
            AddLabel(row, "MARS", "menu-title-mars");
            AddLabel(row, "2080", "menu-title-year");
            return row;
        }

        public static Label AddLabel(VisualElement parent, string text, string className)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        /// <summary>Button without keyboard focus, otherwise the space bar would trigger it again.</summary>
        public static Button AddButton(VisualElement parent, string id, string text, string className, System.Action action)
        {
            var button = new Button(() =>
            {
                Sound.Click();
                action?.Invoke();
            }) { name = id, text = text, focusable = false };
            button.AddToClassList(className);
            parent.Add(button);
            return button;
        }

        public static void Show(VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Sets text only on change, which saves the display needless work.</summary>
        public static void SetText(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }
    }
}
