#if DEVELOPMENT_BUILD || UNITY_EDITOR || GALLERY
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// Nothing of the display may swallow clicks meant for the map where nothing is shown. Found while playing
    /// on 18.12.2026: iron in the upper right of the view could not be clicked.
    /// </summary>
    public sealed partial class PlayTest
    {
        IEnumerator OpenView(string when)
        {
            game.Selection.Clear();
            // The help is a panel of its own; a player hides it with F1
            game.Hud.HideHelp();
            yield return null;
            yield return null;
            var blockers = new Dictionary<string, int>();
            int points = 0;
            // The middle and the upper right of the view: no panel belongs there with nothing selected
            for (float y = 0.30f; y <= 0.86f; y += 0.02f)
            {
                for (float x = 0.25f; x <= 0.84f; x += 0.02f)
                {
                    points++;
                    VisualElement picked = game.Hud.PickedAt(new Vector2(Screen.width * x, Screen.height * y));
                    if (picked == null) continue;
                    string path = PathOf(picked);
                    blockers[path] = blockers.TryGetValue(path, out int count) ? count + 1 : 1;
                }
            }
            string found = string.Join(" | ", blockers.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} ×{pair.Value}"));
            Check($"Open view takes every click ({when})", blockers.Count == 0, blockers.Count == 0 ? $"{points} points free" : found);
        }

        public static string PathOf(VisualElement element)
        {
            var parts = new List<string>();
            for (VisualElement at = element; at != null && parts.Count < 6; at = at.parent)
            {
                string label = !string.IsNullOrEmpty(at.name) ? "#" + at.name : at.GetClasses().FirstOrDefault() ?? at.GetType().Name;
                Rect bounds = at.worldBound;
                parts.Add($"{label}[{bounds.x:0},{bounds.y:0} {bounds.width:0}×{bounds.height:0} {at.resolvedStyle.display}/{at.resolvedStyle.visibility}/{at.resolvedStyle.opacity:0.##}]");
            }
            return string.Join(" < ", parts);
        }
    }
}
#endif
