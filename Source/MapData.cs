using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Xna.Framework;

namespace PineappleMadhouse
{
    public enum PieceType { Box, Ramp, Pad, Spawn, Decor, Pickup, Barrel }

    /// <summary>How the pieces you place are copied around the centre of the arena.</summary>
    public enum Symmetry { None, Mirror, Mirror4, Rotate2, Rotate4 }

    /// <summary>
    /// One thing placed in a map. Boxes and ramps use Min and Max. Pads, spawns, decor and pickups are points and use Pos.
    /// A ramp is a solid wedge whose top rises toward Dir (0 +X, 1 +Z, 2 -X, 3 -Z) from Min.Y to Max.Y.
    /// </summary>
    public class Piece
    {
        public PieceType Type;
        public Vector3 Min, Max;
        public int Tile = Tiles.Crate, Dir, Kind;
        public float Size = 1.3f, Boost = 14.5f, Yaw;
        /// <summary>Spawns without a yaw face the centre of the arena.</summary>
        public bool HasYaw;

        public Vector3 Pos { get => Min; set { Min = value; Max = value; } }
        public Piece Clone() => (Piece)MemberwiseClone();

        /// <summary>Mirror across X = 0 (if flip), then turn a quarter turn counterclockwise (seen from above) quarter times.</summary>
        public Piece Transformed(int quarter, bool flip)
        {
            var p = Clone();
            Vector3 a = Min, b = Max;
            float yaw = Yaw; int dir = Dir;
            if (flip)
            {
                a.X = -a.X; b.X = -b.X; yaw = -yaw;
                if (dir == 0 || dir == 2) dir = 2 - dir;
            }
            for (int i = 0; i < quarter; i++)
            {
                a = new Vector3(-a.Z, a.Y, a.X); b = new Vector3(-b.Z, b.Y, b.X);
                yaw -= MathHelper.PiOver2; dir = (dir + 1) % 4;
            }
            // Adding zero turns -0 into 0, so copies that land on each other compare equal.
            p.Min = Vector3.Min(a, b) + Vector3.Zero; p.Max = Vector3.Max(a, b) + Vector3.Zero;
            p.Yaw = MathHelper.WrapAngle(yaw); p.Dir = dir;
            return p;
        }

        public string Key()
        {
            var c = CultureInfo.InvariantCulture;
            return string.Format(c, "{0}|{1:0.###}|{2:0.###}|{3:0.###}|{4:0.###}|{5:0.###}|{6:0.###}|{7}|{8}|{9}",
                Type, Min.X, Min.Y, Min.Z, Max.X, Max.Y, Max.Z, Tile, Type == PieceType.Ramp ? Dir : 0, Kind);
        }
    }

    /// <summary>A whole map: arena size, symmetry and the pieces as placed (before symmetry copies them).</summary>
    public class MapData
    {
        public string Name = "UNTITLED";
        public Symmetry Symmetry = Symmetry.Rotate4;
        /// <summary>Half the width of the square arena, in metres. The floor and outer walls are made from it.</summary>
        public float Size = 24f;
        public float WallHeight = 7f;
        public List<Piece> Pieces = new List<Piece>();

        /// <summary>
        /// The most pieces a map may have (before symmetry copies them). Keeps the level fast to build and
        /// small to send, and stops a broken or hostile map from swamping a guest. The editor enforces it too.
        /// </summary>
        public const int MaxPieces = 1000;
        /// <summary>How far outside the arena walls a solid piece may sit before it is pulled back in.</summary>
        public const float Slack = 20f;

        public MapData Clone()
        {
            var m = (MapData)MemberwiseClone();
            m.Pieces = new List<Piece>();
            foreach (var p in Pieces) m.Pieces.Add(p.Clone());
            return m;
        }

        public static (int quarter, bool flip)[] Copies(Symmetry s)
        {
            switch (s)
            {
                case Symmetry.Mirror: return new[] { (0, false), (0, true) };
                case Symmetry.Mirror4: return new[] { (0, false), (0, true), (2, false), (2, true) };
                case Symmetry.Rotate2: return new[] { (0, false), (2, false) };
                case Symmetry.Rotate4: return new[] { (0, false), (1, false), (2, false), (3, false) };
                default: return new[] { (0, false) };
            }
        }

        public static string SymmetryLabel(Symmetry s)
        {
            switch (s)
            {
                case Symmetry.Mirror: return "MIRROR LEFT-RIGHT";
                case Symmetry.Mirror4: return "MIRROR BOTH WAYS";
                case Symmetry.Rotate2: return "ROTATE 2 WAYS";
                case Symmetry.Rotate4: return "ROTATE 4 WAYS";
                default: return "NONE";
            }
        }

        // ------------------------------------------------------------ names used in the JSON files

        public static readonly string[] TileNames =
            { "white", "floor", "brick", "crate", "hazard", "pineapple", "leaf", "metal", "barrel", "disco", "pad", "wood", "cow", "face", "shirt", "sun", "wall", "tunnel" };
        public static readonly string[] DecorNames = { "flamingo", "cone", "duck", "pineapple" };
        /// <summary>What a pickup hands out, by Kind (see Tuning.PickupSmg, PickupBoots, PickupRocket and PickupArmor).</summary>
        public static readonly string[] PickupNames = { "smg", "boots", "rocket", "armor" };
        public static readonly string[] DirNames = { "+x", "+z", "-x", "-z" };
        static readonly string[] SymNames = { "none", "mirror", "mirror4", "rotate2", "rotate4" };

        static int IndexOf(string[] names, string s, int fallback)
        {
            int i = Array.IndexOf(names, (s ?? "").Trim().ToLowerInvariant());
            return i < 0 ? fallback : i;
        }

        // ------------------------------------------------------------ JSON

        static JsonArray V(Vector3 v) => new JsonArray(R(v.X), R(v.Y), R(v.Z));
        static double R(float f) => Math.Round(f, 3);
        static Vector3 GetV(JsonNode n, Vector3 fallback)
        {
            if (n is JsonArray a && a.Count == 3) return new Vector3(a[0].GetValue<float>(), a[1].GetValue<float>(), a[2].GetValue<float>());
            return fallback;
        }
        static float GetF(JsonNode n, float fallback) => n == null ? fallback : n.GetValue<float>();
        static string GetS(JsonNode n) => n == null ? null : n.GetValue<string>();

        public string ToJson()
        {
            var pieces = new JsonArray();
            foreach (var p in Pieces)
            {
                var o = new JsonObject { ["type"] = p.Type.ToString().ToLowerInvariant() };
                switch (p.Type)
                {
                    case PieceType.Box:
                        o["min"] = V(p.Min); o["max"] = V(p.Max); o["tile"] = TileNames[p.Tile];
                        break;
                    case PieceType.Ramp:
                        o["min"] = V(p.Min); o["max"] = V(p.Max); o["rises"] = DirNames[p.Dir]; o["tile"] = TileNames[p.Tile];
                        break;
                    case PieceType.Pad:
                        o["pos"] = V(p.Pos); o["size"] = R(p.Size); o["boost"] = R(p.Boost);
                        break;
                    case PieceType.Spawn:
                        o["pos"] = V(p.Pos); if (p.HasYaw) o["yaw"] = R(p.Yaw);
                        break;
                    case PieceType.Decor:
                        o["kind"] = DecorNames[p.Kind]; o["pos"] = V(p.Pos); o["yaw"] = R(p.Yaw);
                        break;
                    case PieceType.Pickup:
                        o["kind"] = PickupNames[p.Kind]; o["pos"] = V(p.Pos);
                        break;
                    case PieceType.Barrel:
                        o["pos"] = V(p.Pos);
                        break;
                }
                pieces.Add(o);
            }
            var root = new JsonObject
            {
                ["name"] = Name,
                ["symmetry"] = SymNames[(int)Symmetry],
                ["size"] = R(Size),
                ["wallHeight"] = R(WallHeight),
                ["pieces"] = pieces,
            };
            // One piece per line keeps the files short and easy to diff.
            var sb = new StringBuilder();
            sb.Append("{\n");
            foreach (var kv in root)
            {
                if (kv.Key == "pieces") continue;
                sb.Append("  \"").Append(kv.Key).Append("\": ").Append(kv.Value.ToJsonString()).Append(",\n");
            }
            sb.Append("  \"pieces\": [\n");
            for (int i = 0; i < pieces.Count; i++) sb.Append("    ").Append(pieces[i].ToJsonString()).Append(i + 1 < pieces.Count ? ",\n" : "\n");
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        /// <summary>Reads a map. Throws on JSON that is not a map at all; skips pieces it does not understand.</summary>
        public static MapData FromJson(string json)
        {
            var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }) as JsonObject;
            if (root == null) throw new FormatException("not a map");
            var m = new MapData
            {
                Name = NetX.CleanMapName(GetS(root["name"])),
                Symmetry = (Symmetry)IndexOf(SymNames, GetS(root["symmetry"]), 0),
                Size = MathHelper.Clamp(GetF(root["size"], 24), 8, 120),
                WallHeight = MathHelper.Clamp(GetF(root["wallHeight"], 7), 1, 60),
            };
            if (root["pieces"] is JsonArray arr)
                foreach (var n in arr)
                {
                    if (m.Pieces.Count >= MaxPieces) break;
                    if (!(n is JsonObject o)) continue;
                    try
                    {
                        var p = new Piece();
                        switch (GetS(o["type"])?.ToLowerInvariant())
                        {
                            case "box":
                            case "ramp":
                                p.Type = GetS(o["type"]).ToLowerInvariant() == "box" ? PieceType.Box : PieceType.Ramp;
                                Vector3 a = GetV(o["min"], Vector3.Zero), b = GetV(o["max"], Vector3.One);
                                // Adding zero turns -0 into 0, so copies that land on each other compare equal.
            p.Min = Vector3.Min(a, b) + Vector3.Zero; p.Max = Vector3.Max(a, b) + Vector3.Zero;
                                p.Tile = IndexOf(TileNames, GetS(o["tile"]), Tiles.Crate);
                                p.Dir = IndexOf(DirNames, GetS(o["rises"]), 0);
                                if (p.Max.X - p.Min.X < 0.01f || p.Max.Z - p.Min.Z < 0.01f || p.Max.Y - p.Min.Y < 0.01f) continue;
                                break;
                            case "pad":
                                p.Type = PieceType.Pad; p.Pos = GetV(o["pos"], Vector3.Zero);
                                p.Size = MathHelper.Clamp(GetF(o["size"], 1.3f), 0.3f, 10f); p.Boost = MathHelper.Clamp(GetF(o["boost"], 14.5f), 1f, 60f);
                                break;
                            case "spawn":
                                p.Type = PieceType.Spawn; p.Pos = GetV(o["pos"], Vector3.Zero);
                                p.HasYaw = o["yaw"] != null; p.Yaw = GetF(o["yaw"], 0);
                                break;
                            case "decor":
                                p.Type = PieceType.Decor; p.Pos = GetV(o["pos"], Vector3.Zero);
                                p.Kind = IndexOf(DecorNames, GetS(o["kind"]), 0); p.Yaw = GetF(o["yaw"], 0);
                                break;
                            case "pickup":
                                // A pickup this version does not know is left out rather than turned into an SMG.
                                p.Type = PieceType.Pickup; p.Pos = GetV(o["pos"], Vector3.Zero);
                                p.Kind = IndexOf(PickupNames, GetS(o["kind"]), -1);
                                if (p.Kind < 0) continue;
                                break;
                            case "barrel":
                                p.Type = PieceType.Barrel; p.Pos = GetV(o["pos"], Vector3.Zero);
                                break;
                            default: continue;
                        }
                        if (!NetX.Finite(p.Min) || !NetX.Finite(p.Max) || !float.IsFinite(p.Yaw)) continue;
                        m.Keep(p);
                        m.Pieces.Add(p);
                    }
                    catch (Exception) { }
                }
            return m;
        }

        /// <summary>
        /// Pulls a piece back to where it can do no harm: solids stay near the arena, and spawns, pads and
        /// decor stay inside its walls so nobody spawns into the void.
        /// </summary>
        void Keep(Piece p)
        {
            if (p.Type == PieceType.Box || p.Type == PieceType.Ramp)
            {
                float r = Size + Slack, top = WallHeight + 60;
                Vector3 lo = new Vector3(-r, -20, -r), hi = new Vector3(r, top, r);
                Vector3 a = Vector3.Clamp(p.Min, lo, hi), b = Vector3.Clamp(p.Max, lo, hi);
                // A piece squeezed flat by the clamp keeps a sliver of size instead of vanishing.
                b = Vector3.Max(b, a + new Vector3(0.05f));
                p.Min = a; p.Max = b;
            }
            else
            {
                float r = Size - 0.5f;
                p.Pos = Vector3.Clamp(p.Pos, new Vector3(-r, -20, -r), new Vector3(r, WallHeight + 60, r));
            }
        }

        /// <summary>Compressed form sent from the host to each player who joins.</summary>
        public byte[] Pack()
        {
            using (var ms = new MemoryStream())
            {
                using (var z = new DeflateStream(ms, CompressionLevel.Optimal, true))
                {
                    var bytes = Encoding.UTF8.GetBytes(ToJson());
                    z.Write(bytes, 0, bytes.Length);
                }
                return ms.ToArray();
            }
        }

        public static MapData Unpack(byte[] data)
        {
            using (var z = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress))
            using (var r = new StreamReader(z, Encoding.UTF8))
            {
                var buf = new char[4096]; var sb = new StringBuilder(); int n;
                // A cap so a hostile host cannot make us inflate gigabytes.
                while ((n = r.Read(buf, 0, buf.Length)) > 0) { sb.Append(buf, 0, n); if (sb.Length > 1_000_000) throw new FormatException("map too big"); }
                return FromJson(sb.ToString());
            }
        }

        // ------------------------------------------------------------ the original arena

        /// <summary>The first arena, built into the game. Everything is defined for one quadrant and rotated four ways.</summary>
        public static MapData Madhouse()
        {
            var m = new MapData { Name = "MADHOUSE", Symmetry = Symmetry.Rotate4, Size = 24, WallHeight = 7 };
            void Box(float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
                m.Pieces.Add(new Piece { Type = PieceType.Box, Min = new Vector3(x0, y0, z0), Max = new Vector3(x1, y1, z1), Tile = tile });
            void Ramp(float x0, float y0, float z0, float x1, float y1, float z1, int dir, int tile) =>
                m.Pieces.Add(new Piece { Type = PieceType.Ramp, Min = new Vector3(x0, y0, z0), Max = new Vector3(x1, y1, z1), Dir = dir, Tile = tile });
            void Decor(int kind, float x, float y, float z, float yaw) =>
                m.Pieces.Add(new Piece { Type = PieceType.Decor, Kind = kind, Pos = new Vector3(x, y, z), Yaw = yaw });

            // Centre: a disco platform on four pillars, with plus-shaped tunnels underneath.
            Box(-6, 2.6f, -6, 6, 3, 6, Tiles.Disco);
            Box(2, 0, 2, 6, 2.6f, 6, Tiles.Brick);
            Ramp(6, 0, 2, 14, 3, 6, 2, Tiles.Hazard);
            // Cover.
            Box(11, 0, 11, 13, 2, 13, Tiles.Crate);
            Box(13, 0, 11.5f, 14, 1, 12.5f, Tiles.Crate);
            Box(15, 0, 8, 20, 1.4f, 8.6f, Tiles.Hazard);
            Box(17, 0, 17, 19, 4.5f, 19, Tiles.Cow);
            // Exploding barrels, in pairs so one sets off the other.
            m.Pieces.Add(new Piece { Type = PieceType.Barrel, Pos = new Vector3(9.45f, 0, 16.45f) });
            m.Pieces.Add(new Piece { Type = PieceType.Barrel, Pos = new Vector3(8.05f, 0, 16.85f) });
            // Side walkway with a tunnel beneath it, running along each outer wall.
            Box(20, 2.6f, -10, 24, 3, 10, Tiles.Metal);
            Box(20, 0, -10, 20.4f, 2.6f, -1.5f, Tiles.Tunnel);
            Box(20, 0, 1.5f, 20.4f, 2.6f, 10, Tiles.Tunnel);
            Ramp(20, 0, 10, 24, 3, 18, 3, Tiles.Hazard);
            // A submachine gun under the disco platform, right in the middle of the crossfire.
            m.Pieces.Add(new Piece { Type = PieceType.Pickup, Pos = new Vector3(0, 0, 0) });
            // Rocket boots on top of the disco platform: whoever holds the high ground gets to fly.
            m.Pieces.Add(new Piece { Type = PieceType.Pickup, Kind = Tuning.PickupBoots, Pos = new Vector3(0, 3, 0) });
            // And the rocket launcher floating high over the big pineapple: you need the boots to reach it.
            m.Pieces.Add(new Piece { Type = PieceType.Pickup, Kind = Tuning.PickupRocket, Pos = new Vector3(0, 14.5f, 0) });
            // Body armor in the middle of each side walkway, right over the tunnel entrance.
            m.Pieces.Add(new Piece { Type = PieceType.Pickup, Kind = Tuning.PickupArmor, Pos = new Vector3(22, 3, 0) });
            // Corner jump pads and spawns.
            m.Pieces.Add(new Piece { Type = PieceType.Pad, Pos = new Vector3(21.5f, 0, 21.5f), Size = 1.3f, Boost = 14.5f });
            m.Pieces.Add(new Piece { Type = PieceType.Spawn, Pos = new Vector3(15, 0, 15) });
            m.Pieces.Add(new Piece { Type = PieceType.Spawn, Pos = new Vector3(5, 0, 14) });
            // Non-colliding nonsense.
            Decor(0, 14, 0, 20.5f, 0.6f);
            Decor(0, 15.2f, 0, 21.3f, 2.2f);
            Decor(1, 7, 0, 9, 0);
            Decor(1, 16, 0, 3, 0);
            Decor(2, 22, 3, -8, 0);
            Decor(3, 0, 8, 0, 0);
            return m;
        }
    }

    /// <summary>Where maps live: the built-in one, maps shipped in the game's Maps folder, and the player's own.</summary>
    public static class MapLibrary
    {
        public class Entry { public string Name, Path; public bool BuiltIn, User; }

        public static string UserDir => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PineappleMadhouse", "Maps");
        public static string BundledDir => System.IO.Path.Combine(AppContext.BaseDirectory, "Maps");

        public static List<Entry> List()
        {
            var list = new List<Entry> { new Entry { Name = "MADHOUSE", BuiltIn = true } };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (dir, user) in new[] { (UserDir, true), (BundledDir, false) })
            {
                string[] files;
                try { files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json") : new string[0]; } catch (Exception) { continue; }
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (var f in files)
                {
                    if (!seen.Add(System.IO.Path.GetFileName(f))) continue; // the player's copy wins over a shipped one
                    string name = System.IO.Path.GetFileNameWithoutExtension(f).ToUpperInvariant();
                    try { name = NetX.CleanMapName(JsonNode.Parse(File.ReadAllText(f))?["name"]?.GetValue<string>() ?? name); } catch (Exception) { }
                    list.Add(new Entry { Name = name, Path = f, User = user });
                }
            }
            return list;
        }

        public static MapData Load(Entry e) => e.BuiltIn ? MapData.Madhouse() : MapData.FromJson(File.ReadAllText(e.Path));

        public static string FileNameFor(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in name.ToLowerInvariant())
                if (char.IsLetterOrDigit(c)) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
            string s = sb.ToString().Trim('-');
            return (s.Length == 0 ? "untitled" : s) + ".json";
        }

        /// <summary>Saves to the player's map folder and returns the path.</summary>
        public static string Save(MapData m)
        {
            Directory.CreateDirectory(UserDir);
            string path = System.IO.Path.Combine(UserDir, FileNameFor(m.Name));
            File.WriteAllText(path, m.ToJson());
            return path;
        }
    }
}
