using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    public enum GlyphKind { Ice, Iron, Silicon, Power, Oxygen, Units }

    /// <summary>Small drawn symbols of the resource bar, sharp at any resolution.</summary>
    public sealed class Glyph : VisualElement
    {
        static readonly Color IceColor = new Color(0.62f, 0.89f, 1f);
        static readonly Color IronColor = new Color(0.93f, 0.5f, 0.28f);
        static readonly Color SiliconColor = new Color(0.82f, 0.69f, 1f);
        static readonly Color PowerColor = new Color(1f, 0.83f, 0.32f);
        static readonly Color OxygenColor = new Color(0.5f, 0.95f, 0.82f);
        static readonly Color UnitColor = new Color(0.96f, 0.9f, 0.84f);

        readonly GlyphKind kind;

        public Glyph(GlyphKind glyph)
        {
            kind = glyph;
            pickingMode = PickingMode.Ignore;
            AddToClassList("glyph");
            generateVisualContent += Draw;
        }

        public static GlyphKind Of(ResourceKind resource) => (GlyphKind)(int)resource;

        void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            float s = Mathf.Min(contentRect.width, contentRect.height);
            if (s <= 0f) return;
            switch (kind)
            {
                case GlyphKind.Ice:
                    Shape(p, s, IceColor, 0.5f, 0.02f, 0.78f, 0.3f, 0.68f, 0.96f, 0.32f, 0.96f, 0.22f, 0.3f);
                    Shape(p, s, Color.Lerp(IceColor, Color.black, 0.28f), 0.5f, 0.02f, 0.78f, 0.3f, 0.68f, 0.96f, 0.5f, 0.96f);
                    break;
                case GlyphKind.Iron:
                    Shape(p, s, IronColor, 0.26f, 0.14f, 0.74f, 0.1f, 0.97f, 0.46f, 0.8f, 0.9f, 0.22f, 0.92f, 0.03f, 0.5f);
                    Shape(p, s, Color.Lerp(IronColor, Color.white, 0.35f), 0.26f, 0.14f, 0.74f, 0.1f, 0.6f, 0.42f, 0.3f, 0.46f);
                    break;
                case GlyphKind.Silicon:
                    Shape(p, s, SiliconColor, 0.4f, 0.04f, 0.56f, 0.26f, 0.56f, 0.95f, 0.24f, 0.95f, 0.24f, 0.26f);
                    Shape(p, s, Color.Lerp(SiliconColor, Color.black, 0.25f), 0.74f, 0.36f, 0.9f, 0.52f, 0.86f, 0.95f, 0.6f, 0.95f, 0.6f, 0.52f);
                    break;
                case GlyphKind.Power:
                    Shape(p, s, PowerColor, 0.62f, 0.02f, 0.2f, 0.56f, 0.46f, 0.56f, 0.36f, 0.98f, 0.82f, 0.4f, 0.54f, 0.4f);
                    break;
                case GlyphKind.Oxygen:
                    Ring(p, s, OxygenColor, 0.36f, 0.5f, 0.27f, 0.14f);
                    Ring(p, s, OxygenColor, 0.79f, 0.72f, 0.12f, 0.1f);
                    break;
                case GlyphKind.Units:
                    p.fillColor = UnitColor;
                    p.BeginPath();
                    p.Arc(new Vector2(0.5f, 0.27f) * s, 0.22f * s, 0f, 360f);
                    p.Fill();
                    Shape(p, s, UnitColor, 0.16f, 0.96f, 0.22f, 0.64f, 0.36f, 0.54f, 0.64f, 0.54f, 0.78f, 0.64f, 0.84f, 0.96f);
                    break;
            }
        }

        static void Shape(Painter2D p, float size, Color color, params float[] points)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(new Vector2(points[0], points[1]) * size);
            for (int i = 2; i < points.Length; i += 2) p.LineTo(new Vector2(points[i], points[i + 1]) * size);
            p.ClosePath();
            p.Fill();
        }

        static void Ring(Painter2D p, float size, Color color, float x, float y, float radius, float width)
        {
            p.strokeColor = color;
            p.lineWidth = width * size;
            p.BeginPath();
            p.Arc(new Vector2(x, y) * size, radius * size, 0f, 360f);
            p.Stroke();
        }
    }
}
