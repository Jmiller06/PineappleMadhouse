using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace PineappleMadhouse
{
    public struct Box
    {
        public Vector3 Min, Max;
        public int Tile;
        public Color Tint;
        public Box(float x0, float y0, float z0, float x1, float y1, float z1, int tile, Color? tint = null)
        {
            Min = new Vector3(x0, y0, z0); Max = new Vector3(x1, y1, z1); Tile = tile; Tint = tint ?? Color.White;
        }
    }

    /// <summary>A solid wedge. Dir: 0 rises toward +X, 1 toward +Z, 2 toward -X, 3 toward -Z.</summary>
    public struct Ramp
    {
        public float MinX, MaxX, MinZ, MaxZ, BaseY, TopY;
        public int Dir, Tile;
        public bool Contains(float x, float z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
        public float HeightAt(float x, float z)
        {
            float t;
            switch (Dir)
            {
                case 0: t = (x - MinX) / (MaxX - MinX); break;
                case 1: t = (z - MinZ) / (MaxZ - MinZ); break;
                case 2: t = (MaxX - x) / (MaxX - MinX); break;
                default: t = (MaxZ - z) / (MaxZ - MinZ); break;
            }
            return BaseY + MathHelper.Clamp(t, 0, 1) * (TopY - BaseY);
        }
    }

    public struct Pad { public float X, Y, Z, Half, Boost; }
    public struct Decor { public int Kind; public Vector3 Pos; public float Yaw; }
    public struct SpawnPoint { public Vector3 Pos; public float Yaw; }

    /// <summary>The arena. Everything is defined for one quadrant and rotated four ways about the centre.</summary>
    public class Level
    {
        public const float Half = 24f, WallH = 7f;
        public readonly List<Box> Boxes = new List<Box>();
        public readonly List<Ramp> Ramps = new List<Ramp>();
        public readonly List<Pad> Pads = new List<Pad>();
        public readonly List<Decor> Decor = new List<Decor>();
        public readonly List<SpawnPoint> Spawns = new List<SpawnPoint>();

        public Level() { Build(); }

        static Vector3 Rot(Vector3 p) => new Vector3(-p.Z, p.Y, p.X);

        void Quad(Box b)
        {
            for (int i = 0; i < 4; i++)
            {
                Boxes.Add(b);
                b = new Box(-b.Max.Z, b.Min.Y, b.Min.X, -b.Min.Z, b.Max.Y, b.Max.X, b.Tile, b.Tint);
            }
        }

        void Quad(Ramp r)
        {
            for (int i = 0; i < 4; i++)
            {
                Ramps.Add(r);
                r = new Ramp { MinX = -r.MaxZ, MaxX = -r.MinZ, MinZ = r.MinX, MaxZ = r.MaxX, BaseY = r.BaseY, TopY = r.TopY, Dir = (r.Dir + 1) % 4, Tile = r.Tile };
            }
        }

        void QuadDecor(int kind, Vector3 p, float yaw)
        {
            for (int i = 0; i < 4; i++) { Decor.Add(new Decor { Kind = kind, Pos = p, Yaw = yaw }); p = Rot(p); yaw -= MathHelper.PiOver2; }
        }

        void Build()
        {
            const float H = Half;
            // Floor and boundary walls.
            Boxes.Add(new Box(-H, -1, -H, H, 0, H, Tiles.Floor));
            Boxes.Add(new Box(-H - 1, 0, -H - 1, -H, WallH, H + 1, Tiles.Wall));
            Boxes.Add(new Box(H, 0, -H - 1, H + 1, WallH, H + 1, Tiles.Wall));
            Boxes.Add(new Box(-H, 0, -H - 1, H, WallH, -H, Tiles.Wall));
            Boxes.Add(new Box(-H, 0, H, H, WallH, H + 1, Tiles.Wall));

            // Centre: a disco platform on four pillars, with plus-shaped tunnels underneath.
            Boxes.Add(new Box(-6, 2.6f, -6, 6, 3, 6, Tiles.Disco));
            Quad(new Box(2, 0, 2, 6, 2.6f, 6, Tiles.Brick));
            Quad(new Ramp { MinX = 6, MaxX = 14, MinZ = 2, MaxZ = 6, BaseY = 0, TopY = 3, Dir = 2, Tile = Tiles.Hazard });

            // Cover.
            Quad(new Box(11, 0, 11, 13, 2, 13, Tiles.Crate));
            Quad(new Box(13, 0, 11.5f, 14, 1, 12.5f, Tiles.Crate));
            Quad(new Box(15, 0, 8, 20, 1.4f, 8.6f, Tiles.Hazard));
            Quad(new Box(17, 0, 17, 19, 4.5f, 19, Tiles.Cow));
            Quad(new Box(9, 0, 16, 9.9f, 1.2f, 16.9f, Tiles.Barrel));
            Quad(new Box(7.6f, 0, 16.4f, 8.5f, 1.2f, 17.3f, Tiles.Barrel));

            // Side walkway with a tunnel beneath it, running along each outer wall.
            Quad(new Box(20, 2.6f, -10, 24, 3, 10, Tiles.Metal));
            Quad(new Box(20, 0, -10, 20.4f, 2.6f, -1.5f, Tiles.Tunnel));
            Quad(new Box(20, 0, 1.5f, 20.4f, 2.6f, 10, Tiles.Tunnel));
            Quad(new Ramp { MinX = 20, MaxX = 24, MinZ = 10, MaxZ = 18, BaseY = 0, TopY = 3, Dir = 3, Tile = Tiles.Hazard });

            // Corner jump pads.
            Vector3 pad = new Vector3(21.5f, 0, 21.5f);
            for (int i = 0; i < 4; i++) { Pads.Add(new Pad { X = pad.X, Y = 0, Z = pad.Z, Half = 1.3f, Boost = 14.5f }); pad = Rot(pad); }

            // Spawns, facing the centre.
            foreach (var s in new[] { new Vector3(15, 0, 15), new Vector3(5, 0, 14) })
            {
                Vector3 p = s;
                for (int i = 0; i < 4; i++) { Spawns.Add(new SpawnPoint { Pos = p, Yaw = (float)Math.Atan2(p.X, p.Z) }); p = Rot(p); }
            }

            // Non-colliding nonsense.
            QuadDecor(0, new Vector3(14, 0, 20.5f), 0.6f);     // flamingo
            QuadDecor(0, new Vector3(15.2f, 0, 21.3f), 2.2f);
            QuadDecor(1, new Vector3(7, 0, 9), 0);             // traffic cone
            QuadDecor(1, new Vector3(16, 0, 3), 0);
            QuadDecor(2, new Vector3(22, 3, -8), 0);           // rubber duck on the walkway
            Decor.Add(new Decor { Kind = 3, Pos = new Vector3(0, 8, 0) }); // giant spinning pineapple
        }

        public bool Collide(Vector3 feet, out Box hit)
        {
            const float e = 1e-4f;
            float x0 = feet.X - Tuning.HalfW, x1 = feet.X + Tuning.HalfW;
            float z0 = feet.Z - Tuning.HalfW, z1 = feet.Z + Tuning.HalfW;
            float y0 = feet.Y, y1 = feet.Y + Tuning.Height;
            for (int i = 0; i < Boxes.Count; i++)
            {
                Box b = Boxes[i];
                if (x1 > b.Min.X + e && x0 < b.Max.X - e && z1 > b.Min.Z + e && z0 < b.Max.Z - e && y1 > b.Min.Y + e && y0 < b.Max.Y - e)
                { hit = b; return true; }
            }
            hit = default; return false;
        }

        public bool Collides(Vector3 feet) => Collide(feet, out _);

        /// <summary>Height of the ramp surface under a point, or -infinity if there is no ramp there.</summary>
        public float RampHeight(float x, float z, float feetY)
        {
            float best = float.NegativeInfinity;
            for (int i = 0; i < Ramps.Count; i++)
            {
                Ramp r = Ramps[i];
                if (r.Contains(x, z) && feetY + Tuning.Height > r.BaseY) best = Math.Max(best, r.HeightAt(x, z));
            }
            return best;
        }

        /// <summary>Highest walkable surface at or below the feet.</summary>
        public float FloorBelow(Vector3 feet)
        {
            const float tol = 0.02f;
            float best = float.NegativeInfinity;
            float x0 = feet.X - Tuning.HalfW, x1 = feet.X + Tuning.HalfW, z0 = feet.Z - Tuning.HalfW, z1 = feet.Z + Tuning.HalfW;
            for (int i = 0; i < Boxes.Count; i++)
            {
                Box b = Boxes[i];
                if (x1 > b.Min.X && x0 < b.Max.X && z1 > b.Min.Z && z0 < b.Max.Z && b.Max.Y <= feet.Y + tol) best = Math.Max(best, b.Max.Y);
            }
            float rh = RampHeight(feet.X, feet.Z, feet.Y);
            if (rh <= feet.Y + tol) best = Math.Max(best, rh);
            return best;
        }

        public static bool RayBox(Vector3 o, Vector3 d, Vector3 min, Vector3 max, out float tNear, out float tFar)
        {
            tNear = 0; tFar = float.MaxValue;
            for (int a = 0; a < 3; a++)
            {
                float oa = a == 0 ? o.X : a == 1 ? o.Y : o.Z, da = a == 0 ? d.X : a == 1 ? d.Y : d.Z;
                float mn = a == 0 ? min.X : a == 1 ? min.Y : min.Z, mx = a == 0 ? max.X : a == 1 ? max.Y : max.Z;
                if (Math.Abs(da) < 1e-8f) { if (oa < mn || oa > mx) return false; continue; }
                float t1 = (mn - oa) / da, t2 = (mx - oa) / da;
                if (t1 > t2) { float s = t1; t1 = t2; t2 = s; }
                if (t1 > tNear) tNear = t1;
                if (t2 < tFar) tFar = t2;
                if (tNear > tFar) return false;
            }
            return true;
        }

        /// <summary>Distance along a ray to the first piece of level geometry, capped at maxDist.</summary>
        public bool Raycast(Vector3 o, Vector3 d, float maxDist, out float t)
        {
            t = maxDist; bool hit = false;
            for (int i = 0; i < Boxes.Count; i++)
                if (RayBox(o, d, Boxes[i].Min, Boxes[i].Max, out float tn, out _) && tn < t) { t = tn; hit = true; }
            for (int i = 0; i < Ramps.Count; i++)
            {
                Ramp r = Ramps[i];
                if (!RayBox(o, d, new Vector3(r.MinX, r.BaseY, r.MinZ), new Vector3(r.MaxX, r.TopY, r.MaxZ), out float tn, out float tf) || tn >= t) continue;
                tf = Math.Min(tf, t);
                const int steps = 24;
                float prev = tn;
                for (int s = 0; s <= steps; s++)
                {
                    float ts = tn + (tf - tn) * s / steps;
                    Vector3 p = o + d * ts;
                    if (p.Y <= r.HeightAt(p.X, p.Z) + 1e-3f)
                    {
                        float lo = prev, hi = ts;
                        for (int k = 0; k < 8; k++)
                        {
                            float mid = (lo + hi) * 0.5f; Vector3 q = o + d * mid;
                            if (q.Y <= r.HeightAt(q.X, q.Z)) hi = mid; else lo = mid;
                        }
                        if (hi < t) { t = hi; hit = true; }
                        break;
                    }
                    prev = ts;
                }
            }
            return hit;
        }

        public bool LineOfSight(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float len = d.Length();
            if (len < 1e-4f) return true;
            return !Raycast(a, d / len, len, out _);
        }
    }
}
