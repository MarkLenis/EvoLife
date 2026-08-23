using UnityEngine;
using EvoLife.Common;

namespace EvoLife.UI
{
    /// <summary>
    /// Draws the small role badge shown on the creature card. Sprites are rasterized in
    /// code so the HUD needs no imported art, and cached so every selection reuses them.
    /// </summary>
    public static class CreatureIconFactory
    {
        public const int IconSize = 64;
        const int Supersample = 4;

        static Sprite herbivoreIcon;
        static Sprite predatorIcon;

        public static Sprite ForRole(CreatureRole role)
        {
            if (role == CreatureRole.Predator)
            {
                if (predatorIcon == null)
                {
                    predatorIcon = Rasterize(role);
                }

                return predatorIcon;
            }

            if (herbivoreIcon == null)
            {
                herbivoreIcon = Rasterize(role);
            }

            return herbivoreIcon;
        }

        public static Color BadgeColor(CreatureRole role) =>
            role == CreatureRole.Predator
                ? new Color(0.72f, 0.24f, 0.20f, 1f)
                : new Color(0.30f, 0.58f, 0.31f, 1f);

        static Sprite Rasterize(CreatureRole role)
        {
            var hi = IconSize * Supersample;
            var coverage = new float[hi * hi];
            var badge = new float[hi * hi];

            Disc(badge, hi, 0.5f, 0.5f, 0.5f);
            if (role == CreatureRole.Predator)
            {
                DrawPredator(coverage, hi);
            }
            else
            {
                DrawHerbivore(coverage, hi);
            }

            var body = BadgeColor(role);
            var glyph = new Color(0.97f, 0.98f, 0.95f, 1f);
            var pixels = new Color[IconSize * IconSize];
            for (var y = 0; y < IconSize; y++)
            {
                for (var x = 0; x < IconSize; x++)
                {
                    var badgeAlpha = Downsample(badge, hi, x, y);
                    var glyphAlpha = Downsample(coverage, hi, x, y) * badgeAlpha;
                    var rgb = Color.Lerp(body, glyph, glyphAlpha);
                    rgb.a = badgeAlpha;
                    pixels[(y * IconSize) + x] = rgb;
                }
            }

            var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false)
            {
                name = "EvoLifeIcon_" + CreatureRoleNames.ToWireName(role),
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels(pixels);
            texture.Apply(false, false);

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, IconSize, IconSize),
                new Vector2(0.5f, 0.5f),
                IconSize);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static void DrawHerbivore(float[] buffer, int size)
        {
            Ellipse(buffer, size, 0.44f, 0.42f, 0.21f, 0.13f);
            Quad(buffer, size, 0.58f, 0.44f, 0.68f, 0.44f, 0.74f, 0.66f, 0.64f, 0.66f);
            Ellipse(buffer, size, 0.72f, 0.68f, 0.10f, 0.075f);
            Ellipse(buffer, size, 0.81f, 0.645f, 0.055f, 0.045f);
            Triangle(buffer, size, 0.65f, 0.73f, 0.66f, 0.93f, 0.72f, 0.74f);
            Triangle(buffer, size, 0.74f, 0.73f, 0.83f, 0.90f, 0.79f, 0.72f);
            Quad(buffer, size, 0.30f, 0.14f, 0.36f, 0.14f, 0.36f, 0.44f, 0.30f, 0.44f);
            Quad(buffer, size, 0.52f, 0.14f, 0.58f, 0.14f, 0.58f, 0.44f, 0.52f, 0.44f);
            Triangle(buffer, size, 0.25f, 0.48f, 0.14f, 0.62f, 0.27f, 0.40f);
        }

        static void DrawPredator(float[] buffer, int size)
        {
            Ellipse(buffer, size, 0.43f, 0.42f, 0.24f, 0.125f);
            Ellipse(buffer, size, 0.70f, 0.56f, 0.115f, 0.095f);
            Triangle(buffer, size, 0.77f, 0.60f, 0.94f, 0.50f, 0.77f, 0.44f);
            Triangle(buffer, size, 0.61f, 0.62f, 0.63f, 0.79f, 0.70f, 0.64f);
            Triangle(buffer, size, 0.72f, 0.64f, 0.79f, 0.78f, 0.79f, 0.61f);
            Quad(buffer, size, 0.28f, 0.13f, 0.35f, 0.13f, 0.35f, 0.44f, 0.28f, 0.44f);
            Quad(buffer, size, 0.51f, 0.13f, 0.58f, 0.13f, 0.58f, 0.44f, 0.51f, 0.44f);
            Triangle(buffer, size, 0.24f, 0.48f, 0.06f, 0.68f, 0.22f, 0.36f);
        }

        static void Disc(float[] buffer, int size, float cx, float cy, float radius)
        {
            Ellipse(buffer, size, cx, cy, radius, radius);
        }

        static void Ellipse(float[] buffer, int size, float cx, float cy, float rx, float ry)
        {
            if (rx <= 0f || ry <= 0f)
            {
                return;
            }

            var minX = Index(cx - rx, size);
            var maxX = Index(cx + rx, size);
            var minY = Index(cy - ry, size);
            var maxY = Index(cy + ry, size);
            for (var y = minY; y <= maxY; y++)
            {
                for (var x = minX; x <= maxX; x++)
                {
                    var nx = (Normalized(x, size) - cx) / rx;
                    var ny = (Normalized(y, size) - cy) / ry;
                    if ((nx * nx) + (ny * ny) <= 1f)
                    {
                        buffer[(y * size) + x] = 1f;
                    }
                }
            }
        }

        static void Quad(
            float[] buffer,
            int size,
            float ax, float ay,
            float bx, float by,
            float cx, float cy,
            float dx, float dy)
        {
            Triangle(buffer, size, ax, ay, bx, by, cx, cy);
            Triangle(buffer, size, ax, ay, cx, cy, dx, dy);
        }

        static void Triangle(
            float[] buffer,
            int size,
            float ax, float ay,
            float bx, float by,
            float cx, float cy)
        {
            var minX = Index(Mathf.Min(ax, Mathf.Min(bx, cx)), size);
            var maxX = Index(Mathf.Max(ax, Mathf.Max(bx, cx)), size);
            var minY = Index(Mathf.Min(ay, Mathf.Min(by, cy)), size);
            var maxY = Index(Mathf.Max(ay, Mathf.Max(by, cy)), size);
            var area = Edge(ax, ay, bx, by, cx, cy);
            if (Mathf.Abs(area) < 1e-6f)
            {
                return;
            }

            for (var y = minY; y <= maxY; y++)
            {
                for (var x = minX; x <= maxX; x++)
                {
                    var px = Normalized(x, size);
                    var py = Normalized(y, size);
                    var w0 = Edge(bx, by, cx, cy, px, py) / area;
                    var w1 = Edge(cx, cy, ax, ay, px, py) / area;
                    var w2 = Edge(ax, ay, bx, by, px, py) / area;
                    if (w0 >= 0f && w1 >= 0f && w2 >= 0f)
                    {
                        buffer[(y * size) + x] = 1f;
                    }
                }
            }
        }

        static float Edge(float ax, float ay, float bx, float by, float px, float py) =>
            ((bx - ax) * (py - ay)) - ((by - ay) * (px - ax));

        static float Downsample(float[] buffer, int size, int x, int y)
        {
            var sum = 0f;
            var originX = x * Supersample;
            var originY = y * Supersample;
            for (var sy = 0; sy < Supersample; sy++)
            {
                for (var sx = 0; sx < Supersample; sx++)
                {
                    sum += buffer[((originY + sy) * size) + originX + sx];
                }
            }

            return sum / (Supersample * Supersample);
        }

        static float Normalized(int pixel, int size) => (pixel + 0.5f) / size;

        static int Index(float normalized, int size) =>
            Mathf.Clamp(Mathf.RoundToInt((normalized * size) - 0.5f), 0, size - 1);
    }
}
