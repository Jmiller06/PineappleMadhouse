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
    public struct PickupSpot { public int Kind; public Vector3 Pos; }
    /// <summary>An exploding barrel standing with its base centred on Pos.</summary>
    public struct BarrelSpot { public Vector3 Pos; public Vector3 Min => Pos + new Vector3(-Level.BarrelR, 0, -Level.BarrelR); public Vector3 Max => Pos + new Vector3(Level.BarrelR, Level.BarrelH, Level.BarrelR); }

    /// <summary>A map made solid: its pieces copied by its symmetry, plus the floor and outer walls.</summary>
    public class Level
    {
        public readonly float Half, WallH;
        public readonly MapData Map;
        public readonly List<Box> Boxes = new List<Box>();
        public readonly List<Ramp> Ramps = new List<Ramp>();
        public readonly List<Pad> Pads = new List<Pad>();
        public readonly List<Decor> Decor = new List<Decor>();
        public readonly List<SpawnPoint> Spawns = new List<SpawnPoint>();
        public readonly List<PickupSpot> Pickups = new List<PickupSpot>();
        /// <summary>The most pickups a level has after symmetry copies them. Their state travels as one 64-bit mask.</summary>
        public const int MaxPickups = 64;
        /// <summary>Exploding barrels. They are solid and block shots while they stand; BarrelUp says which ones do.</summary>
        public readonly List<BarrelSpot> Barrels = new List<BarrelSpot>();
        public bool[] BarrelUp = new bool[0];
        public const int MaxBarrels = 64;
        public const float BarrelR = 0.45f, BarrelH = 1.2f;
        /// <summary>For each box, ramp, pad, spawn and decor: the index in Map.Pieces it came from, or -1 for the floor and walls.</summary>
        public readonly List<int> BoxSource = new List<int>(), RampSource = new List<int>(), PadSource = new List<int>(), SpawnSource = new List<int>(), DecorSource = new List<int>(), PickupSource = new List<int>(), BarrelSource = new List<int>();

        public Level() : this(MapData.Madhouse()) { }

        public Level(MapData map)
        {
            Map = map; Half = map.Size; WallH = map.WallHeight;
            float H = Half;
            AddBox(new Box(-H, -1, -H, H, 0, H, Tiles.Floor), -1);
            AddBox(new Box(-H - 1, 0, -H - 1, -H, WallH, H + 1, Tiles.Wall), -1);
            AddBox(new Box(H, 0, -H - 1, H + 1, WallH, H + 1, Tiles.Wall), -1);
            AddBox(new Box(-H, 0, -H - 1, H, WallH, -H, Tiles.Wall), -1);
            AddBox(new Box(-H, 0, H, H, WallH, H + 1, Tiles.Wall), -1);

            var copies = MapData.Copies(map.Symmetry);
            var seen = new HashSet<string>();
            for (int i = 0; i < map.Pieces.Count; i++)
            {
                seen.Clear();
                foreach (var (q, flip) in copies)
                {
                    Piece p = map.Pieces[i].Transformed(q, flip);
                    // A piece sitting on a mirror line or at the centre would land on itself: keep one.
                    if (!seen.Add(p.Key())) continue;
                    switch (p.Type)
                    {
                        case PieceType.Box: AddBox(new Box(p.Min.X, p.Min.Y, p.Min.Z, p.Max.X, p.Max.Y, p.Max.Z, p.Tile), i); break;
                        case PieceType.Ramp:
                            Ramps.Add(new Ramp { MinX = p.Min.X, MaxX = p.Max.X, MinZ = p.Min.Z, MaxZ = p.Max.Z, BaseY = p.Min.Y, TopY = p.Max.Y, Dir = p.Dir, Tile = p.Tile });
                            RampSource.Add(i); break;
                        case PieceType.Pad: Pads.Add(new Pad { X = p.Pos.X, Y = p.Pos.Y, Z = p.Pos.Z, Half = p.Size, Boost = p.Boost }); PadSource.Add(i); break;
                        case PieceType.Spawn:
                            Spawns.Add(new SpawnPoint { Pos = p.Pos, Yaw = p.HasYaw ? p.Yaw : (float)Math.Atan2(p.Pos.X, p.Pos.Z) });
                            SpawnSource.Add(i); break;
                        case PieceType.Decor: Decor.Add(new Decor { Kind = p.Kind, Pos = p.Pos, Yaw = p.Yaw }); DecorSource.Add(i); break;
                        case PieceType.Barrel:
                            if (Barrels.Count < MaxBarrels) { Barrels.Add(new BarrelSpot { Pos = p.Pos }); BarrelSource.Add(i); }
                            break;
                        case PieceType.Pickup:
                            if (Pickups.Count < MaxPickups) { Pickups.Add(new PickupSpot { Kind = p.Kind, Pos = p.Pos }); PickupSource.Add(i); }
                            break;
                    }
                }
            }
            BarrelUp = new bool[Barrels.Count];
            for (int i = 0; i < BarrelUp.Length; i++) BarrelUp[i] = true;
            float top = WallH + 500;
            barriers.Add(new Box(-H - 1, WallH, -H - 1, -H, top, H + 1, Tiles.Wall));
            barriers.Add(new Box(H, WallH, -H - 1, H + 1, top, H + 1, Tiles.Wall));
            barriers.Add(new Box(-H, WallH, -H - 1, H, top, -H, Tiles.Wall));
            barriers.Add(new Box(-H, WallH, H, H, top, H + 1, Tiles.Wall));
            // A match needs somewhere to put people.
            if (Spawns.Count == 0) { Spawns.Add(new SpawnPoint { Pos = new Vector3(0, FloorBelow(new Vector3(0, 100, 0)), 0) }); SpawnSource.Add(-1); }
        }

        void AddBox(Box b, int source) { Boxes.Add(b); BoxSource.Add(source); }

        /// <summary>Invisible walls standing on top of the outer walls, so nobody flies out of the arena.</summary>
        readonly List<Box> barriers = new List<Box>();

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
            for (int i = 0; i < Barrels.Count; i++)
            {
                if (!BarrelUp[i]) continue;
                Vector3 mn = Barrels[i].Min, mx = Barrels[i].Max;
                if (x1 > mn.X + e && x0 < mx.X - e && z1 > mn.Z + e && z0 < mx.Z - e && y1 > mn.Y + e && y0 < mx.Y - e)
                { hit = new Box(mn.X, mn.Y, mn.Z, mx.X, mx.Y, mx.Z, Tiles.Barrel); return true; }
            }
            for (int i = 0; i < barriers.Count; i++)
            {
                Box b = barriers[i];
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
            for (int i = 0; i < Barrels.Count; i++)
            {
                if (!BarrelUp[i]) continue;
                Vector3 mn = Barrels[i].Min, mx = Barrels[i].Max;
                if (x1 > mn.X && x0 < mx.X && z1 > mn.Z && z0 < mx.Z && mx.Y <= feet.Y + tol) best = Math.Max(best, mx.Y);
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
            if (RaycastBarrels(o, d, t, out float tb) >= 0) { t = tb; hit = true; }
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

        /// <summary>The standing barrel a ray meets first within maxDist, or -1.</summary>
        public int RaycastBarrels(Vector3 o, Vector3 d, float maxDist, out float t)
        {
            t = maxDist; int best = -1;
            for (int i = 0; i < Barrels.Count; i++)
                if (BarrelUp[i] && RayBox(o, d, Barrels[i].Min, Barrels[i].Max, out float tn, out _) && tn < t) { t = tn; best = i; }
            return best;
        }

        public bool LineOfSight(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float len = d.Length();
            if (len < 1e-4f) return true;
            return !Raycast(a, d / len, len, out _);
        }
    }
}
