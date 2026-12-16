using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;

namespace PineappleMadhouse
{
    public static class Tiles
    {
        public const int White = 0, Floor = 1, Brick = 2, Crate = 3, Hazard = 4, Pineapple = 5, Leaf = 6, Metal = 7, Barrel = 8,
            Disco = 9, Pad = 10, Wood = 11, Cow = 12, Face = 13, Shirt = 14, Sun = 15, Wall = 16, Tunnel = 17;
        public const int PerRow = 8, Size = 32;
    }

    /// <summary>Every texture, font glyph and sound is generated in code, so there is no content pipeline to build.</summary>
    public static class Art
    {
        static Color C(int r, int g, int b) => new Color(r, g, b);
        static Color Mul(Color c, float k) => new Color((int)(c.R * k), (int)(c.G * k), (int)(c.B * k));

        static Color Hue(float h)
        {
            h = (h % 1 + 1) % 1 * 6;
            float x = 1 - Math.Abs(h % 2 - 1);
            Vector3 v = h < 1 ? new Vector3(1, x, 0) : h < 2 ? new Vector3(x, 1, 0) : h < 3 ? new Vector3(0, 1, x) : h < 4 ? new Vector3(0, x, 1) : h < 5 ? new Vector3(x, 0, 1) : new Vector3(1, 0, x);
            return new Color(v);
        }

        public static Texture2D BuildAtlas(GraphicsDevice gd)
        {
            const int S = Tiles.Size, W = S * Tiles.PerRow;
            var px = new Color[W * W];
            var rng = new Random(42);
            var noise = new float[S * S];
            for (int i = 0; i < noise.Length; i++) noise[i] = (float)rng.NextDouble();
            var disco = new Color[16];
            for (int i = 0; i < 16; i++) disco[i] = Hue((float)rng.NextDouble());
            var blobs = new Vector3[7];
            for (int i = 0; i < blobs.Length; i++) blobs[i] = new Vector3(rng.Next(S), rng.Next(S), 3 + rng.Next(5));
            var flowers = new Point[9];
            for (int i = 0; i < flowers.Length; i++) flowers[i] = new Point(2 + rng.Next(S - 4), 2 + rng.Next(S - 4));

            for (int tile = 0; tile < 24; tile++)
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float n = noise[y * S + x];
                        bool edge = x == 0 || y == 0 || x == S - 1 || y == S - 1;
                        Color c = Color.White;
                        switch (tile)
                        {
                            case Tiles.Floor:
                                c = ((x / 16 + y / 16) & 1) == 0 ? C(255, 105, 180) : C(64, 224, 208);
                                c = Mul(c, 0.92f + n * 0.08f);
                                if (x % 16 == 0 || y % 16 == 0) c = Mul(c, 0.75f);
                                break;
                            case Tiles.Brick:
                            case Tiles.Tunnel:
                            {
                                int row = y / 8, bx = (x + (row % 2) * 8) % 16;
                                bool mortar = y % 8 == 0 || bx == 0;
                                Color brick = tile == Tiles.Brick ? C(205, 92, 60) : C(40, 110, 120);
                                c = mortar ? (tile == Tiles.Brick ? C(235, 225, 200) : C(20, 50, 60)) : Mul(brick, 0.8f + n * 0.2f);
                                break;
                            }
                            case Tiles.Crate:
                                c = Mul(C(196, 148, 92), 0.88f + n * 0.12f);
                                if (x < 3 || y < 3 || x > S - 4 || y > S - 4 || Math.Abs(x - y) < 2 || Math.Abs(x + y - (S - 1)) < 2) c = C(120, 82, 45);
                                if (edge) c = C(70, 45, 25);
                                break;
                            case Tiles.Hazard:
                                c = ((x + y) / 8 & 1) == 0 ? C(255, 210, 0) : C(25, 25, 25);
                                break;
                            case Tiles.Pineapple:
                                c = Mul(C(246, 196, 40), 0.9f + n * 0.1f);
                                if ((x + y) % 8 == 0 || ((x - y) % 8 + 8) % 8 == 0) c = C(160, 100, 20);
                                break;
                            case Tiles.Leaf:
                                c = (x / 4 & 1) == 0 ? C(40, 160, 60) : C(70, 205, 85);
                                break;
                            case Tiles.Metal:
                                c = Mul(C(160, 166, 178), 0.9f + n * 0.1f);
                                if (edge) c = C(90, 94, 104);
                                if ((x == 4 || x == S - 5) && (y == 4 || y == S - 5)) c = C(60, 62, 70);
                                break;
                            case Tiles.Barrel:
                                c = Mul(C(214, 40, 40), 0.9f + n * 0.1f);
                                if ((y >= 5 && y <= 7) || (y >= 24 && y <= 26)) c = C(110, 20, 20);
                                if (y >= 12 && y <= 19) c = ((x + y) / 4 & 1) == 0 ? C(255, 210, 0) : C(25, 25, 25);
                                break;
                            case Tiles.Disco:
                                c = disco[(y / 8) * 4 + x / 8];
                                if (x % 8 == 0 || y % 8 == 0) c = C(30, 30, 40);
                                else if (x % 8 == 1 || y % 8 == 1) c = Color.Lerp(c, Color.White, 0.5f);
                                break;
                            case Tiles.Pad:
                            {
                                c = C(20, 40, 90);
                                int cx = Math.Abs(x - 16), yy = (y + cx) % 12;
                                if (yy < 4 && cx < 12) c = C(60, 240, 255);
                                if (x < 2 || y < 2 || x > S - 3 || y > S - 3) c = C(255, 60, 200);
                                break;
                            }
                            case Tiles.Wood:
                                c = Mul(C(128, 84, 44), 0.8f + noise[(y / 3) * S + (x / 9)] * 0.25f);
                                break;
                            case Tiles.Cow:
                                c = C(245, 245, 240);
                                foreach (var b in blobs) if ((x - b.X) * (x - b.X) + (y - b.Y) * (y - b.Y) < b.Z * b.Z) c = C(30, 30, 30);
                                break;
                            case Tiles.Face:
                                c = C(246, 196, 40);
                                if (y >= 9 && y <= 16 && ((x >= 3 && x <= 13) || (x >= 18 && x <= 28))) c = C(15, 15, 20);   // sunglasses
                                if (y >= 10 && y <= 11 && x >= 3 && x <= 28) c = C(15, 15, 20);
                                if ((y == 11 || y == 12) && (x == 5 || x == 6 || x == 20 || x == 21)) c = Color.White;        // glint
                                if ((y == 23 && x >= 10 && x <= 21) || (y == 22 && (x == 9 || x == 22)) || (y == 21 && (x == 8 || x == 23))) c = C(120, 50, 20); // grin
                                break;
                            case Tiles.Shirt:
                                c = C(235, 235, 235);
                                foreach (var f in flowers)
                                {
                                    int dx = Math.Abs(x - f.X), dy = Math.Abs(y - f.Y);
                                    if (dx + dy <= 2) c = C(255, 255, 255);
                                    if (dx + dy == 0) c = C(255, 220, 60);
                                    else if ((dx == 2 && dy == 0) || (dx == 0 && dy == 2) || (dx == 1 && dy == 1)) c = C(150, 150, 150);
                                }
                                break;
                            case Tiles.Sun:
                            {
                                float dx = x - 15.5f, dy = y - 15.5f;
                                c = Color.Lerp(C(255, 240, 90), C(255, 70, 150), y / 31f);
                                if (dx * dx + dy * dy > 15 * 15 || (y > 17 && y % 4 == 0)) c = Color.Transparent;
                                break;
                            }
                            case Tiles.Wall:
                                c = Color.Lerp(C(70, 30, 120), C(25, 12, 60), y / 31f);
                                if (x % 16 == 0 || y % 16 == 0) c = C(255, 60, 200);
                                break;
                        }
                        px[(tile / Tiles.PerRow * S + y) * W + tile % Tiles.PerRow * S + x] = c;
                    }
            var tex = new Texture2D(gd, W, W);
            tex.SetData(px);
            return tex;
        }

        public static Texture2D BuildSky(GraphicsDevice gd)
        {
            var px = new Color[256];
            Color[] stops = { C(20, 10, 60), C(90, 30, 140), C(255, 90, 160), C(255, 190, 90), C(255, 240, 170), C(120, 220, 230) };
            for (int i = 0; i < 256; i++)
            {
                float f = i / 255f * (stops.Length - 1); int k = Math.Min((int)f, stops.Length - 2);
                px[i] = Color.Lerp(stops[k], stops[k + 1], f - k);
            }
            var tex = new Texture2D(gd, 1, 256);
            tex.SetData(px);
            return tex;
        }

        // 5x7 glyphs for ASCII 32..95, seven rows of five bits each.
        const string Glyphs =
            /*   */ "00000000000000000000000000000000000" + /* ! */ "00100001000010000100001000000000100" + /* " */ "01010010100000000000000000000000000" +
            /* # */ "01010010101111101010111110101001010" + /* $ */ "00100011111010001110001011111000100" + /* % */ "11001110100001000100010000101110011" +
            /* & */ "01100100101010001000101011001001101" + /* ' */ "00100001000100000000000000000000000" + /* ( */ "00010001000100001000010000010000010" +
            /* ) */ "01000001000001000010000100010001000" + /* * */ "00000001001010101110101010010000000" + /* + */ "00000001000010011111001000010000000" +
            /* , */ "00000000000000000000011000010001000" + /* - */ "00000000000000011111000000000000000" + /* . */ "00000000000000000000000000110001100" +
            /* / */ "00001000010001000100010001000010000" +
            /* 0 */ "01110100011001110101110011000101110" + /* 1 */ "00100011000010000100001000010001110" + /* 2 */ "01110100010000100010001000100011111" +
            /* 3 */ "11110000010000101110000010000111110" + /* 4 */ "00010001100101010010111110001000010" + /* 5 */ "11111100001111000001000011000101110" +
            /* 6 */ "00110010001000011110100011000101110" + /* 7 */ "11111000010001000100010000100001000" + /* 8 */ "01110100011000101110100011000101110" +
            /* 9 */ "01110100011000101111000010001001100" +
            /* : */ "00000011000110000000011000110000000" + /* ; */ "00000011000110000000011000010001000" + /* < */ "00010001000100010000010000010000010" +
            /* = */ "00000000001111100000111110000000000" + /* > */ "01000001000001000001000100010001000" + /* ? */ "01110100010000100010001000000000100" +
            /* @ */ "01110100011011110101101111000001110" +
            /* A */ "01110100011000111111100011000110001" + /* B */ "11110100011000111110100011000111110" + /* C */ "01110100011000010000100001000101110" +
            /* D */ "11110100011000110001100011000111110" + /* E */ "11111100001000011110100001000011111" + /* F */ "11111100001000011110100001000010000" +
            /* G */ "01110100011000010111100011000101111" + /* H */ "10001100011000111111100011000110001" + /* I */ "01110001000010000100001000010001110" +
            /* J */ "00111000100001000010000101001001100" + /* K */ "10001100101010011000101001001010001" + /* L */ "10000100001000010000100001000011111" +
            /* M */ "10001110111010110101100011000110001" + /* N */ "10001110011010110011100011000110001" + /* O */ "01110100011000110001100011000101110" +
            /* P */ "11110100011000111110100001000010000" + /* Q */ "01110100011000110001101011001001101" + /* R */ "11110100011000111110101001001010001" +
            /* S */ "01111100001000001110000010000111110" + /* T */ "11111001000010000100001000010000100" + /* U */ "10001100011000110001100011000101110" +
            /* V */ "10001100011000110001100010101000100" + /* W */ "10001100011000110101101011101110001" + /* X */ "10001100010101000100010101000110001" +
            /* Y */ "10001100010101000100001000010000100" + /* Z */ "11111000010001000100010001000011111" +
            /* [ */ "01110010000100001000010000100001110" + /* \ */ "10000100000100000100000100000100001" + /* ] */ "01110000100001000010000100001001110" +
            /* ^ */ "00100010101000100000000000000000000" + /* _ */ "00000000000000000000000000000011111";

        public const int GlyphW = 6, GlyphH = 8;

        public static Texture2D BuildFont(GraphicsDevice gd)
        {
            const int W = 16 * GlyphW, H = 4 * GlyphH;
            var px = new Color[W * H];
            for (int g = 0; g < 64; g++)
                for (int y = 0; y < 7; y++)
                    for (int x = 0; x < 5; x++)
                        if (Glyphs[g * 35 + y * 5 + x] == '1') px[(g / 16 * GlyphH + y) * W + g % 16 * GlyphW + x] = Color.White;
            var tex = new Texture2D(gd, W, H);
            tex.SetData(px);
            return tex;
        }
    }

    /// <summary>Collects textured, vertex-shaded quads into one triangle list.</summary>
    public class Batcher
    {
        VertexPositionColorTexture[] v = new VertexPositionColorTexture[8192];
        int n;
        public int Count => n;

        public static Vector2 UV(int tile, float u, float v)
        {
            const float inset = 0.5f / Tiles.Size;
            u = inset + u * (1 - 2 * inset); v = inset + v * (1 - 2 * inset);
            return new Vector2((tile % Tiles.PerRow + u) / Tiles.PerRow, (tile / Tiles.PerRow + v) / Tiles.PerRow);
        }

        static Color Shade(Color c, float k) => new Color((int)(c.R * k), (int)(c.G * k), (int)(c.B * k), (int)c.A);

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ta, Vector2 tb, Vector2 tc, Vector2 td, Color col)
        {
            if (n + 6 > v.Length) Array.Resize(ref v, v.Length * 2);
            v[n++] = new VertexPositionColorTexture(a, col, ta); v[n++] = new VertexPositionColorTexture(b, col, tb); v[n++] = new VertexPositionColorTexture(c, col, tc);
            v[n++] = new VertexPositionColorTexture(a, col, ta); v[n++] = new VertexPositionColorTexture(c, col, tc); v[n++] = new VertexPositionColorTexture(d, col, td);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int tile, Color col)
            => Quad(a, b, c, d, UV(tile, 0, 1), UV(tile, 1, 1), UV(tile, 1, 0), UV(tile, 0, 0), col);

        // One face: origin plus U and V edges. ts > 0 repeats the tile every ts metres.
        void Face(ref Matrix m, Vector3 o, Vector3 U, Vector3 V, float ul, float vl, int tile, Color col, float ts)
        {
            if (ts <= 0)
            {
                Quad(Vector3.Transform(o, m), Vector3.Transform(o + U * ul, m), Vector3.Transform(o + U * ul + V * vl, m), Vector3.Transform(o + V * vl, m), tile, col);
                return;
            }
            for (float u = 0; u < ul - 1e-4f; u += ts)
                for (float w = 0; w < vl - 1e-4f; w += ts)
                {
                    float du = Math.Min(ts, ul - u), dv = Math.Min(ts, vl - w);
                    Vector3 p = o + U * u + V * w;
                    Quad(p, p + U * du, p + U * du + V * dv, p + V * dv,
                        UV(tile, 0, 1), UV(tile, du / ts, 1), UV(tile, du / ts, 1 - dv / ts), UV(tile, 0, 1 - dv / ts), col);
                }
        }

        public void Box(Matrix m, Vector3 min, Vector3 max, int tile, Color tint, float ts = 0, int topTile = -1)
        {
            Vector3 s = max - min, X = Vector3.UnitX, Y = Vector3.UnitY, Z = Vector3.UnitZ;
            Face(ref m, new Vector3(min.X, max.Y, min.Z), X, Z, s.X, s.Z, topTile < 0 ? tile : topTile, tint, ts);
            Face(ref m, min, X, Z, s.X, s.Z, tile, Shade(tint, 0.5f), ts);
            Face(ref m, new Vector3(max.X, min.Y, min.Z), Z, Y, s.Z, s.Y, tile, Shade(tint, 0.82f), ts);
            Face(ref m, min, Z, Y, s.Z, s.Y, tile, Shade(tint, 0.7f), ts);
            Face(ref m, new Vector3(min.X, min.Y, max.Z), X, Y, s.X, s.Y, tile, Shade(tint, 0.62f), ts);
            Face(ref m, min, X, Y, s.X, s.Y, tile, Shade(tint, 0.9f), ts);
        }

        public void Ramp(Ramp r, float ts)
        {
            // Sloped top, cut into cells so the texture can repeat.
            for (float x = r.MinX; x < r.MaxX - 1e-4f; x += ts)
                for (float z = r.MinZ; z < r.MaxZ - 1e-4f; z += ts)
                {
                    float x1 = Math.Min(x + ts, r.MaxX), z1 = Math.Min(z + ts, r.MaxZ);
                    Quad(new Vector3(x, r.HeightAt(x, z), z), new Vector3(x1, r.HeightAt(x1, z), z), new Vector3(x1, r.HeightAt(x1, z1), z1), new Vector3(x, r.HeightAt(x, z1), z1), r.Tile, Color.White);
                }
            // Sides.
            Vector3[] c = { new Vector3(r.MinX, 0, r.MinZ), new Vector3(r.MaxX, 0, r.MinZ), new Vector3(r.MaxX, 0, r.MaxZ), new Vector3(r.MinX, 0, r.MaxZ) };
            float[] shade = { 0.9f, 0.82f, 0.62f, 0.7f };
            for (int e = 0; e < 4; e++)
            {
                Vector3 a = c[e], b = c[(e + 1) % 4]; float len = Vector3.Distance(a, b);
                int segs = (int)Math.Ceiling(len / ts);
                for (int i = 0; i < segs; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / (float)segs), q = Vector3.Lerp(a, b, (i + 1) / (float)segs);
                    float hp = r.HeightAt(p.X, p.Z), hq = r.HeightAt(q.X, q.Z);
                    if (hp - r.BaseY < 1e-3f && hq - r.BaseY < 1e-3f) continue;
                    p.Y = q.Y = r.BaseY;
                    Color col = Shade(Color.White, shade[e]);
                    Quad(p, q, new Vector3(q.X, hq, q.Z), new Vector3(p.X, hp, p.Z),
                        UV(Tiles.Brick, 0, 1), UV(Tiles.Brick, 1, 1), UV(Tiles.Brick, 1, 1 - Math.Min(1, (hq - r.BaseY) / ts)), UV(Tiles.Brick, 0, 1 - Math.Min(1, (hp - r.BaseY) / ts)), col);
                }
            }
        }

        public void Flush(GraphicsDevice gd, BasicEffect fx)
        {
            if (n == 0) return;
            foreach (var pass in fx.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.TriangleList, v, 0, n / 3);
            }
            n = 0;
        }

        public VertexBuffer ToBuffer(GraphicsDevice gd, out int triangles)
        {
            var vb = new VertexBuffer(gd, typeof(VertexPositionColorTexture), n, BufferUsage.WriteOnly);
            vb.SetData(v, 0, n);
            triangles = n / 3; n = 0;
            return vb;
        }
    }

    /// <summary>Synthesised sound effects. Silently does nothing if there is no audio device.</summary>
    public class Sfx
    {
        public SoundEffect Shot, Reload, Bonk, Swing, Hit, Kill, Hurt, Jump, Pad, Dash, Death, Click, SmgShot, SmgReload, Pickup, Rocket, Launch, Boom;
        bool ok;
        /// <summary>The volume sliders. Every sound is scaled by Master and by the slider for its kind.</summary>
        public Settings Settings = new Settings();
        readonly System.Collections.Generic.Dictionary<SoundEffect, int> kind = new System.Collections.Generic.Dictionary<SoundEffect, int>();

        public Sfx()
        {
            try
            {
                var rng = new Random(7);
                Func<float> noise = () => (float)rng.NextDouble() * 2 - 1;
                float lp = 0;
                Shot = Make(0.45f, t => (noise() * (float)Math.Exp(-t * 14) + (float)Math.Sin(t * 420 * Math.Exp(-t * 9)) * (float)Math.Exp(-t * 8)) * 0.8f);
                Reload = Make(0.5f, t => { float a = t < 0.05f ? 1 : t > 0.3f && t < 0.36f ? 1 : 0; return noise() * a * 0.5f + (float)Math.Sin(t * 5200) * a * 0.3f; });
                Bonk = Make(0.3f, t => (float)Math.Sin(t * 2 * Math.PI * (160 + 300 * Math.Exp(-t * 30))) * (float)Math.Exp(-t * 12) + noise() * (float)Math.Exp(-t * 60) * 0.5f);
                Swing = Make(0.22f, t => { lp += (noise() - lp) * (0.1f + t * 1.5f); return lp * (float)Math.Sin(t / 0.22f * Math.PI) * 1.2f; });
                Hit = Make(0.07f, t => (float)Math.Sin(t * 2 * Math.PI * 1400) * (1 - t / 0.07f) * 0.6f);
                Kill = Make(0.3f, t => (float)Math.Sin(t * 2 * Math.PI * (t < 0.1f ? 660 : t < 0.2f ? 880 : 1320)) * (1 - t / 0.3f) * 0.5f);
                Hurt = Make(0.2f, t => Math.Sign(Math.Sin(t * 2 * Math.PI * 110)) * (1 - t / 0.2f) * 0.35f);
                Jump = Make(0.12f, t => (float)Math.Sin(t * 2 * Math.PI * (260 + t * 1800)) * (1 - t / 0.12f) * 0.3f);
                Pad = Make(0.5f, t => (float)Math.Sin(t * 2 * Math.PI * (180 + 500 * t + 40 * Math.Sin(t * 60))) * (1 - t / 0.5f) * 0.5f);
                Dash = Make(0.25f, t => { lp += (noise() - lp) * 0.35f; return lp * (1 - t / 0.25f); });
                Death = Make(0.6f, t => Math.Sign(Math.Sin(t * 2 * Math.PI * (440 * Math.Exp(-t * 3)))) * (1 - t / 0.6f) * 0.35f);
                // A short, snappy crack: it plays a dozen times a second.
                SmgShot = Make(0.13f, t => (noise() * (float)Math.Exp(-t * 40) + (float)Math.Sin(t * 2 * Math.PI * (900 * Math.Exp(-t * 25) + 120)) * (float)Math.Exp(-t * 30) * 0.7f) * 0.6f);
                // Magazine out, magazine in, then the cocking handle slapped forward.
                SmgReload = Make(1.0f, t => { float a = t < 0.06f ? 1 : t > 0.55f && t < 0.6f ? 1 : t > 0.82f && t < 0.87f ? 1.4f : 0; return (noise() * 0.45f + (float)Math.Sin(t * 3800) * 0.3f) * a; });
                // A happy little arpeggio.
                Pickup = Make(0.36f, t => (float)Math.Sin(t * 2 * Math.PI * (t < 0.09f ? 523 : t < 0.18f ? 659 : t < 0.27f ? 784 : 1047)) * (1 - t / 0.36f) * 0.45f);
                // A rumbling roar, played back to back while the boots fire.
                float rl = 0;
                Rocket = Make(0.3f, t => { rl += (noise() - rl) * 0.18f; float env = Math.Min(1, t / 0.03f) * Math.Min(1, (0.3f - t) / 0.06f); return (rl * 1.6f + noise() * 0.15f) * env * 0.7f; });
                // Launch: a thump and a hiss. Boom: a deep crack that rolls off.
                float ll = 0, bl = 0;
                Launch = Make(0.5f, t => { ll += (noise() - ll) * 0.3f; return ((float)Math.Sin(t * 2 * Math.PI * 70 * Math.Exp(-t * 6)) * (float)Math.Exp(-t * 18) + ll * (float)Math.Exp(-t * 4) * 0.9f) * 0.8f; });
                Boom = Make(1.1f, t => { bl += (noise() - bl) * (0.04f + 0.3f * (float)Math.Exp(-t * 20)); return (bl * 3.2f * (float)Math.Exp(-t * 3.5f) + (float)Math.Sin(t * 2 * Math.PI * 45) * (float)Math.Exp(-t * 6) * 0.6f); });
                Click = Make(0.04f, t => (float)Math.Sin(t * 2 * Math.PI * 900) * (1 - t / 0.04f) * 0.4f);
                foreach (var x in new[] { Shot, Reload, Bonk, Swing, SmgShot, SmgReload, Pickup, Launch, Boom }) kind[x] = 0;
                foreach (var x in new[] { Jump, Pad, Dash, Rocket }) kind[x] = 1;
                foreach (var x in new[] { Hit, Kill, Hurt, Death }) kind[x] = 2;
                kind[Click] = 3;
                ok = true;
            }
            catch (Exception) { ok = false; }
        }

        static SoundEffect Make(float seconds, Func<float, float> f)
        {
            const int rate = 22050;
            int count = (int)(seconds * rate);
            var data = new byte[count * 2];
            for (int i = 0; i < count; i++)
            {
                short s = (short)(MathHelper.Clamp(f(i / (float)rate), -1, 1) * 30000);
                data[i * 2] = (byte)(s & 255); data[i * 2 + 1] = (byte)(s >> 8);
            }
            return new SoundEffect(data, rate, AudioChannels.Mono);
        }

        public void Play(SoundEffect s, float volume = 1, float pitch = 0)
        {
            if (!ok || s == null) return;
            var set = Settings;
            int k = kind.TryGetValue(s, out int kk) ? kk : 0;
            volume *= set.Master * (k == 0 ? set.Weapons : k == 1 ? set.Movement : k == 2 ? set.Hits : set.Menu);
            if (volume <= 0.01f) return;
            try { s.Play(MathHelper.Clamp(volume, 0, 1), MathHelper.Clamp(pitch, -1, 1), 0); } catch (Exception) { ok = false; }
        }
    }
}
