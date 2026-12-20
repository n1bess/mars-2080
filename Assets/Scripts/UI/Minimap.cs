using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarsGame
{
    /// <summary>
    /// Minimap: terrain, deposits, buildings, units and camera area. Left click jumps, right click commands.
    /// The map turns with the camera, so the view direction always points up; a round frame holds it at every angle.
    /// </summary>
    public sealed class Minimap
    {
        const int Resolution = 192;
        const float RefreshSeconds = 0.1f;

        static readonly Color PlayerDot = new Color(0.36f, 0.68f, 1f);

        static readonly Color EnemyDot = new Color(0.95f, 0.22f, 0.15f);
        static readonly Color SelectedDot = new Color(0.85f, 1f, 1f);

        readonly GameBootstrap game;
        readonly AlertFeed alerts;
        readonly VisualElement frame, view;
        readonly VisualElement overlay;
        readonly Texture2D texture;
        readonly Vector2[] corners = new Vector2[4];
        float refresh;
        bool dragging;

        public Minimap(VisualElement root, GameBootstrap owner, AlertFeed feed)
        {
            game = owner;
            alerts = feed;
            texture = Paint(game.Map);
            frame = Ui.Add(root, "minimap", true);
            frame.name = "minimap";
            view = Ui.Add(frame, "minimap-map", true);
            view.style.backgroundImage = texture;
            overlay = Ui.Add(view, "minimap-overlay");
            overlay.generateVisualContent += Draw;

            view.RegisterCallback<PointerDownEvent>(e =>
            {
                // LAN: Alt+click marks the place for the allies (stage 11)
                if (e.button == 0 && e.altKey && LanMatch.Current != null && LanMatch.Current.CanMark)
                {
                    LanMatch.Current.Mark(ToWorld(e.localPosition));
                    return;
                }
                if (e.button == 1) game.Commands.CommandTo(ToWorld(e.localPosition), e.shiftKey);
                if (e.button != 0) return;
                dragging = true;
                view.CapturePointer(e.pointerId);
                game.Camera.JumpTo(ToWorld(e.localPosition));
            });
            view.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (dragging) game.Camera.JumpTo(ToWorld(e.localPosition));
            });
            view.RegisterCallback<PointerUpEvent>(e =>
            {
                dragging = false;
                view.ReleasePointer(e.pointerId);
            });
        }

        public void Dispose() => Object.Destroy(texture);

        const float ContourStep = 3f;

        static Texture2D Paint(MapData map)
        {
            // A modern, cool look: dark slate with a soft hill shade and thin contour lines (user wish after stage 7)
            var pixels = new Color32[Resolution * Resolution];
            var low = new Color(0.075f, 0.085f, 0.105f);
            var high = new Color(0.25f, 0.265f, 0.30f);
            var contour = new Color(0.52f, 0.56f, 0.62f);
            var rim = new Color(0.82f, 0.86f, 0.92f);
            for (int y = 0; y < Resolution; y++)
            {
                for (int x = 0; x < Resolution; x++)
                {
                    float wx = ((x + 0.5f) / Resolution - 0.5f) * MapData.PlaySize;
                    float wz = ((y + 0.5f) / Resolution - 0.5f) * MapData.PlaySize;
                    Vector3 normal = map.NormalAt(wx, wz);
                    // Light from the top left, steep slopes dark
                    float light = Mathf.Clamp01(0.55f + normal.x * -0.8f + normal.z * 0.5f);
                    float cliff = Mathf.InverseLerp(0.9f, 0.7f, normal.y);
                    float height = map.HeightAt(wx, wz);
                    Color color = Color.Lerp(low, high, Mathf.Clamp01(height / 16f * 0.45f + light * 0.55f));
                    // A thin line every few metres of height, brighter at cliff edges
                    float band = Mathf.Abs(Mathf.Repeat(height / ContourStep + 0.5f, 1f) - 0.5f);
                    float line = Mathf.InverseLerp(0.12f, 0.03f, band) * Mathf.InverseLerp(0.999f, 0.97f, normal.y);
                    color = Color.Lerp(color, contour, line * 0.55f);
                    pixels[y * Resolution + x] = Color.Lerp(color, rim, cliff * 0.45f);
                }
            }
            var result = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false) { name = "Minimap", wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < pixels.Length; i++) pixels[i].a = 255;
            result.SetPixels32(pixels);
            result.Apply();
            return result;
        }

        Vector3 ToWorld(Vector2 local)
        {
            Rect rect = view.contentRect;
            return game.Map.OnGround((local.x / rect.width - 0.5f) * MapData.PlaySize, (0.5f - local.y / rect.height) * MapData.PlaySize);
        }

        Vector2 ToMap(Vector3 world)
        {
            Rect rect = overlay.contentRect;
            return new Vector2((world.x / MapData.PlaySize + 0.5f) * rect.width, (0.5f - world.z / MapData.PlaySize) * rect.height);
        }

        /// <summary>Hidden on the settings screen, where the map preview takes its place (1.1).</summary>
        public void Hide(bool hide) => Ui.Show(frame, !hide);

        public void Tick()
        {
            view.style.rotate = new Rotate(new Angle(-game.Camera.Yaw, AngleUnit.Degree));
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0f) return;
            refresh = RefreshSeconds;
            overlay.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            foreach (ResourceNode node in game.Buildings.Nodes)
            {
                if (node == null || node.Exhausted) continue;
                Color kind = node.Kind switch
                {
                    ResourceKind.Ice => new Color(0.55f, 0.92f, 1f),
                    ResourceKind.Iron => new Color(1f, 0.62f, 0.3f),
                    _ => new Color(0.82f, 0.6f, 1f)
                };
                // A soft glow with a bright core
                Vector2 at = ToMap(node.Position);
                Dot(p, at, 6.5f, new Color(kind.r, kind.g, kind.b, 0.22f));
                Dot(p, at, 3.2f, kind);
            }
            foreach (Building building in game.Buildings.All)
            {
                if (building == null || !building.Shown) continue;
                Color team = DotColor(building.Colony);
                Vector2 c = ToMap(building.Position);
                float half = Mathf.Max(1.8f, building.Type.OuterRadius * 0.62f);
                p.fillColor = building.IsFinished ? team : new Color(team.r, team.g, team.b, 0.5f);
                p.BeginPath();
                p.MoveTo(c + new Vector2(-half, -half));
                p.LineTo(c + new Vector2(half, -half));
                p.LineTo(c + new Vector2(half, half));
                p.LineTo(c + new Vector2(-half, half));
                p.ClosePath();
                p.Fill();
                p.strokeColor = new Color(0f, 0f, 0f, 0.55f);
                p.lineWidth = 1f;
                p.Stroke();
            }
            foreach (Unit unit in game.Units.Units)
            {
                if (!unit.Shown) continue;
                Color color = !unit.Owner.IsPlayer ? DotColor(unit.Owner) : unit.Selected ? SelectedDot : PlayerDot;
                float size = unit.Type.IsVehicle ? 2.6f : 1.8f;
                // Allies wear a light ring around their colour (stage 9)
                if (!unit.Owner.IsPlayer && Diplomacy.Allied(unit.Owner, game.Colony)) Dot(p, ToMap(unit.Position), size + 1.1f, AllyRing);
                Dot(p, ToMap(unit.Position), size, color);
            }
            DrawView(p);
            DrawAlert(p);
            DrawPings(p);
        }

        /// <summary>Map pings of the allies: rings in the sender's colour that pulse outwards.</summary>
        void DrawPings(Painter2D p)
        {
            foreach (MapPings.Ping ping in game.Pings.All)
            {
                if (!ping.Active) continue;
                float beat = Mathf.Repeat(ping.Age, 1f);
                float fade = Mathf.Clamp01((MapPings.Seconds - ping.Age) / 0.6f);
                Vector2 at = ToMap(ping.Place);
                Dot(p, at, 4f, new Color(ping.Color.r, ping.Color.g, ping.Color.b, fade));
                p.strokeColor = new Color(ping.Color.r, ping.Color.g, ping.Color.b, (1f - beat) * fade);
                p.lineWidth = 2.5f;
                p.BeginPath();
                p.Arc(at, 5f + beat * 16f, 0f, 360f);
                p.Stroke();
            }
        }

        static readonly Color AllyRing = new Color(0.92f, 0.96f, 1f, 0.75f);

        /// <summary>Two players: blue for you, red for the enemy as ever. More players: each in their seat colour.</summary>
        Color DotColor(Colony colony)
        {
            if (colony.IsPlayer) return PlayerDot;
            if (game.Colonies.Count <= 2) return EnemyDot;
            return Color.Lerp(colony.Color, Color.white, 0.25f);
        }

        static void Dot(Painter2D p, Vector2 center, float radius, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(center, radius, 0f, 360f);
            p.Fill();
        }

        void DrawView(Painter2D p)
        {
            Camera camera = game.Camera.View;
            var ground = new Plane(Vector3.up, game.Camera.Focus);
            for (int i = 0; i < 4; i++)
            {
                Ray ray = camera.ViewportPointToRay(new Vector3(i == 1 || i == 2 ? 1f : 0f, i >= 2 ? 1f : 0f, 0f));
                if (!ground.Raycast(ray, out float distance) || distance > 260f) distance = 260f;
                corners[i] = ToMap(ray.GetPoint(distance));
            }
            p.strokeColor = new Color(1f, 1f, 1f, 0.8f);
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(corners[0]);
            for (int i = 1; i < 4; i++) p.LineTo(corners[i]);
            p.ClosePath();
            p.Stroke();
        }

        void DrawAlert(Painter2D p)
        {
            float age = Time.unscaledTime - alerts.LastTime;
            if (alerts.LastPlace == null || age > 2.5f) return;
            float beat = Mathf.Repeat(age, 0.8f) / 0.8f;
            p.strokeColor = new Color(1f, 0.85f, 0.5f, 1f - beat);
            p.lineWidth = 2f;
            p.BeginPath();
            p.Arc(ToMap(alerts.LastPlace.Value), 4f + beat * 12f, 0f, 360f);
            p.Stroke();
        }
    }
}
