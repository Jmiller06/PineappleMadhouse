using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace PineappleMadhouse
{
    /// <summary>
    /// The map editor: fly around the arena, draw boxes and ramps, drop pads, spawns and decor,
    /// and let the symmetry setting copy everything around the centre. F5 plays the map with bots.
    /// </summary>
    public partial class Game1
    {
        enum Tool { Select, Box, Ramp, Pad, Spawn, Decor, Pickup, Barrel }

        static readonly string[] ToolNames = { "SELECT", "BOX", "RAMP", "PAD", "SPAWN", "DECOR", "PICKUP", "BARREL" };
        static readonly int[] BlockTiles =
            { Tiles.Crate, Tiles.Brick, Tiles.Hazard, Tiles.Metal, Tiles.Wood, Tiles.Barrel, Tiles.Cow, Tiles.Disco, Tiles.Tunnel, Tiles.Wall, Tiles.Floor, Tiles.Pineapple, Tiles.Leaf, Tiles.Pad, Tiles.White };
        static readonly float[] GridSizes = { 0.25f, 0.5f, 1f, 2f };
        static readonly string[] PickupLabels = { "SUBMACHINE GUN", "ROCKET BOOTS", "ROCKET LAUNCHER", "BODY ARMOR" };
        static readonly string[] DirLabels = { "+X (EAST)", "+Z (SOUTH)", "-X (WEST)", "-Z (NORTH)" };

        MapData edMap;
        Level edLevel;
        Vector3 edCam; float edYaw, edPitch;
        Tool edTool = Tool.Box;
        int edSel = -1, edGridIx = 1, edTile = Tiles.Crate, edRampTile = Tiles.Hazard, edDir, edDecor, edPickup;
        float edHeight = 2f;
        float EdGrid => GridSizes[edGridIx];
        readonly List<string> edUndo = new List<string>(), edRedo = new List<string>();
        bool edDirty, edMenu, edNameFocus, edLooking, testingMap;
        // The action waiting for a second click because it would throw away unsaved changes ("exit", "new", "open:<file>").
        string edConfirm;
        Point edLookRestore;
        string edStatus = ""; float edStatusT;
        List<MapLibrary.Entry> edMaps = new List<MapLibrary.Entry>();
        // Mouse cursor on the level.
        bool edHasCursor; Vector3 edCursor;
        // A box or ramp being drawn, or a piece being dragged.
        bool edDrawing, edMoving, edMoved; Vector3 edDragA, edDragB; float edPlaneY; Piece edMoveOrig;

        // ---------------------------------------------------------------- entering and leaving

        void OpenEditor(MapData map)
        {
            edMap = map; edUndo.Clear(); edRedo.Clear(); edSel = -1; edDirty = false; edMenu = false; edConfirm = null;
            edCam = new Vector3(0, map.Size * 1.1f, map.Size * 1.45f); edYaw = 0; edPitch = -0.62f;
            screen = Screen.Editor; IsMouseVisible = true; zoom = 0;
            EdRebuild(false);
            if (demoPath != null) { edSel = 3; edCam = new Vector3(4, 14, 30); edPitch = -0.5f; edYaw = 0.25f; }
        }

        void ExitEditor()
        {
            // The map you were working on becomes the one the menu will host.
            menuMap = edMap.Clone();
            maps = MapLibrary.List();
            mapIndex = Math.Max(0, maps.FindIndex(e => e.Name == menuMap.Name));
            menuLevel = new Level(menuMap);
            ShowLevel(menuLevel);
            screen = Screen.Menu; menuError = "";
        }

        void TestMap()
        {
            testingMap = true;
            session = new HostSession(nameText, Tuning.Port, false, map: edMap.Clone());
            EnterGame();
            bannerText = "TESTING " + edMap.Name + " - ESC OR F5 FOR THE EDITOR"; bannerT = 4;
        }

        void BackToEditor()
        {
            testingMap = false; screen = Screen.Editor; IsMouseVisible = true; wasCaptured = false; zoom = 0;
            particles.Clear(); tracers.Clear();
            ShowLevel(edLevel);
        }

        void EdRebuild(bool changed = true)
        {
            edLevel = new Level(edMap);
            ShowLevel(edLevel);
            if (changed) { edDirty = true; edConfirm = null; }
            if (edSel >= edMap.Pieces.Count) edSel = -1;
        }

        void EdSay(string s) { edStatus = s; edStatusT = 5; }

        void EdPush()
        {
            edUndo.Add(edMap.ToJson());
            if (edUndo.Count > 200) edUndo.RemoveAt(0);
            edRedo.Clear();
        }

        void EdUndoRedo(List<string> from, List<string> to, string what)
        {
            if (from.Count == 0) { EdSay("NOTHING TO " + what); return; }
            to.Add(edMap.ToJson());
            string json = from[from.Count - 1]; from.RemoveAt(from.Count - 1);
            edMap = MapData.FromJson(json);
            EdRebuild();
            EdSay(what == "UNDO" ? "UNDONE" : "REDONE");
        }

        void EdSave()
        {
            try { string path = MapLibrary.Save(edMap); edDirty = false; edConfirm = null; EdSay("SAVED " + path); }
            catch (Exception ex) { EdSay("COULD NOT SAVE: " + ex.Message.ToUpperInvariant()); }
        }

        void EdOpenFolder()
        {
            try
            {
                System.IO.Directory.CreateDirectory(MapLibrary.UserDir);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(MapLibrary.UserDir) { UseShellExecute = true });
            }
            catch (Exception) { EdSay("YOUR MAPS ARE IN " + MapLibrary.UserDir); edMenu = false; }
        }

        /// <summary>
        /// True when an action that replaces the map may go ahead: nothing is unsaved, or this is the
        /// second click on the same button. The first click only warns.
        /// </summary>
        bool EdConfirm(string action)
        {
            if (!edDirty || edConfirm == action) { edConfirm = null; return true; }
            edConfirm = action;
            EdSay("UNSAVED CHANGES! SAVE FIRST, OR CLICK AGAIN TO THROW THEM AWAY.");
            return false;
        }

        static string OpenKey(MapLibrary.Entry e) => "open:" + (e.Path ?? e.Name);

        void EdLoad(MapLibrary.Entry e)
        {
            if (!EdConfirm(OpenKey(e))) return;
            try
            {
                var m = MapLibrary.Load(e);
                EdPush(); edMap = m; edSel = -1; EdRebuild(false); edDirty = false; edMenu = false;
                EdSay("LOADED " + m.Name + " (CTRL+Z TO GO BACK)");
            }
            catch (Exception) { EdSay("COULD NOT READ " + e.Name); }
        }

        /// <summary>Half-widths of the two arena sizes the editor offers for a new map. A large arena has about twice the floor of a normal one.</summary>
        public const float NormalSize = 24, LargeSize = 34;


        void EdNew(bool large)
        {
            if (!EdConfirm(large ? "newlarge" : "new")) return;
            EdPush();
            edMap = new MapData { Name = "UNTITLED", Symmetry = Symmetry.Rotate4, Size = large ? LargeSize : NormalSize, WallHeight = large ? 14 : 7 };
            edCam = new Vector3(0, edMap.Size * 1.1f, edMap.Size * 1.45f); edYaw = 0; edPitch = -0.62f;
            edMap.Pieces.Add(new Piece { Type = PieceType.Spawn, Pos = new Vector3(12, 0, 12) });
            edMap.Pieces.Add(new Piece { Type = PieceType.Spawn, Pos = new Vector3(4, 0, 16) });
            edSel = -1; EdRebuild(false); edDirty = false; edMenu = false;
            EdSay("NEW MAP. IT STARTS WITH 8 SPAWNS.");
        }

        /// <summary>
        /// Closing the window (the X button or Alt+F4) with unsaved map changes is stopped once, with a
        /// warning, so a stray click doesn't throw away an evening's work. Closing again quits.
        /// </summary>
        protected override void OnExiting(object sender, ExitingEventArgs args)
        {
            bool editing = edMap != null && (screen == Screen.Editor || testingMap);
            if (editing && edDirty && demoPath == null && edConfirm != "quit")
            {
                args.Cancel = true;
                if (testingMap) LeaveToMenu();
                edMenu = false; edConfirm = "quit";
                EdSay("UNSAVED CHANGES! CTRL+S SAVES. CLOSE AGAIN TO QUIT ANYWAY.");
                return;
            }
            SaveSettings();
            base.OnExiting(sender, args);
        }

        void EditorTextInput(char c)
        {
            if (!edMenu || !edNameFocus) return;
            string s = edMap.Name;
            if (c == '\b') { if (s.Length > 0) s = s.Substring(0, s.Length - 1); }
            else if (c >= 32 && c < 127 && s.Length < 24) s += char.ToUpperInvariant(c);
            else return;
            edMap.Name = s; edDirty = true;
        }

        // ---------------------------------------------------------------- update

        bool Ctrl => kb.IsKeyDown(Keys.LeftControl) || kb.IsKeyDown(Keys.RightControl);
        bool Shift => kb.IsKeyDown(Keys.LeftShift) || kb.IsKeyDown(Keys.RightShift);
        bool Alt => kb.IsKeyDown(Keys.LeftAlt) || kb.IsKeyDown(Keys.RightAlt);

        Piece EdSelected => edSel >= 0 && edSel < edMap.Pieces.Count ? edMap.Pieces[edSel] : null;

        void EdMatrices(out Matrix view, out Matrix proj)
        {
            view = Matrix.CreateLookAt(edCam, edCam + Tuning.Look(edYaw, edPitch), Vector3.Up);
            proj = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(78), VW / (float)VH, 0.05f, 400f);
        }

        Ray EdMouseRay()
        {
            EdMatrices(out Matrix view, out Matrix proj);
            Vector3 a = GraphicsDevice.Viewport.Unproject(new Vector3(ms.X, ms.Y, 0), proj, view, Matrix.Identity);
            Vector3 b = GraphicsDevice.Viewport.Unproject(new Vector3(ms.X, ms.Y, 1), proj, view, Matrix.Identity);
            return new Ray(a, Vector3.Normalize(b - a));
        }

        float Snap(float v) => (float)Math.Round(v / EdGrid) * EdGrid;

        /// <summary>The world axis nearest to a direction, so arrow keys move things the way the camera faces.</summary>
        static Vector3 NearestAxis(Vector3 d) => Math.Abs(d.X) > Math.Abs(d.Z) ? new Vector3(Math.Sign(d.X), 0, 0) : new Vector3(0, 0, Math.Sign(d.Z));

        bool PlaneHit(Ray r, float y, out Vector3 p)
        {
            p = default;
            if (Math.Abs(r.Direction.Y) < 1e-5f) return false;
            float t = (y - r.Position.Y) / r.Direction.Y;
            if (t < 0 || t > 500) return false;
            p = r.Position + r.Direction * t; return true;
        }

        void UpdateEditor(float dt)
        {
            edStatusT = Math.Max(0, edStatusT - dt);
            if (Pressed(Keys.Escape)) { edMenu = !edMenu; edNameFocus = false; edConfirm = null; if (edMenu) edMaps = MapLibrary.List(); }
            if (edMenu) { EdEndLook(); return; }

            // Camera: hold the right mouse button to look around, WASD to fly, E and Q (or Space and C) for up and down.
            if (ms.RightButton == ButtonState.Pressed && IsActive)
            {
                int cx = VW / 2, cy = VH / 2;
                if (!edLooking) { edLooking = true; edLookRestore = ms.Position; IsMouseVisible = false; }
                else
                {
                    edYaw = MathHelper.WrapAngle(edYaw - (ms.X - cx) * 0.003f);
                    edPitch = MathHelper.Clamp(edPitch - (ms.Y - cy) * 0.003f, -1.55f, 1.55f);
                }
                Mouse.SetPosition(cx, cy);
            }
            else EdEndLook();

            if (!Ctrl)
            {
                float speed = (Shift ? 40 : 15) * dt;
                Vector3 fwd = Tuning.Look(edYaw, edPitch), right = Tuning.Right(edYaw);
                if (kb.IsKeyDown(Keys.W)) edCam += fwd * speed;
                if (kb.IsKeyDown(Keys.S)) edCam -= fwd * speed;
                if (kb.IsKeyDown(Keys.D)) edCam += right * speed;
                if (kb.IsKeyDown(Keys.A)) edCam -= right * speed;
                if (kb.IsKeyDown(Keys.E) || kb.IsKeyDown(Keys.Space)) edCam.Y += speed;
                if (kb.IsKeyDown(Keys.Q) || kb.IsKeyDown(Keys.C)) edCam.Y -= speed;
            }

            EdHotkeys();
            EdMouse();
        }

        void EdEndLook()
        {
            if (!edLooking) return;
            edLooking = false; IsMouseVisible = true; Mouse.SetPosition(edLookRestore.X, edLookRestore.Y);
        }

        void EdHotkeys()
        {
            if (Pressed(Keys.F5)) { pending = TestMap; return; }
            if (Ctrl)
            {
                if (Pressed(Keys.S)) EdSave();
                if (Pressed(Keys.Z)) { if (Shift) EdUndoRedo(edRedo, edUndo, "REDO"); else EdUndoRedo(edUndo, edRedo, "UNDO"); }
                if (Pressed(Keys.Y)) EdUndoRedo(edRedo, edUndo, "REDO");
                if (Pressed(Keys.D) && EdSelected != null) EdDuplicate();
                return;
            }
            Keys[] toolKeys = { Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6, Keys.D7, Keys.D8 };
            for (int i = 0; i < toolKeys.Length; i++) if (Pressed(toolKeys[i])) { edTool = (Tool)i; if (edTool != Tool.Select) edSel = -1; }
            if (Pressed(Keys.Y)) { EdPush(); edMap.Symmetry = (Symmetry)(((int)edMap.Symmetry + 1) % 5); EdRebuild(); EdSay("SYMMETRY: " + MapData.SymmetryLabel(edMap.Symmetry)); }
            if (Pressed(Keys.G)) { edGridIx = (edGridIx + 1) % GridSizes.Length; EdSay("GRID " + EdGrid.ToString("0.##") + " M"); }
            if (Pressed(Keys.T)) { edCam = new Vector3(0, edMap.Size * 1.75f, 0.01f); edYaw = 0; edPitch = -1.55f; }
            if (Pressed(Keys.F) && EdSelected != null)
            {
                Piece p = EdSelected; Vector3 c = (p.Min + p.Max) / 2;
                edCam = c - Tuning.Look(edYaw, -0.6f) * 12; edPitch = -0.6f;
            }

            int wheel = (ms.ScrollWheelValue - pms.ScrollWheelValue) / 120;
            int cycle = (Pressed(Keys.OemCloseBrackets) ? 1 : 0) - (Pressed(Keys.OemOpenBrackets) ? 1 : 0);
            bool rotate = Pressed(Keys.R);
            Piece sel = EdSelected;
            if (sel == null)
            {
                // No selection: the keys set up the brush for the next piece.
                if (wheel != 0) edHeight = MathHelper.Clamp(edHeight + wheel * (Alt ? 0.1f : EdGrid), 0.1f, 40f);
                if (cycle != 0)
                {
                    if (edTool == Tool.Decor) edDecor = (edDecor + cycle + MapData.DecorNames.Length) % MapData.DecorNames.Length;
                    else if (edTool == Tool.Pickup) edPickup = (edPickup + cycle + MapData.PickupNames.Length) % MapData.PickupNames.Length;
                    else if (edTool == Tool.Ramp) edRampTile = NextTile(edRampTile, cycle);
                    else edTile = NextTile(edTile, cycle);
                }
                if (rotate) edDir = (edDir + 1) % 4;
                return;
            }

            if (Pressed(Keys.Delete) || Pressed(Keys.Back)) { EdPush(); edMap.Pieces.RemoveAt(edSel); edSel = -1; EdRebuild(); return; }

            Vector3 fwdAxis = NearestAxis(Tuning.Forward(edYaw)), rightAxis = NearestAxis(Tuning.Right(edYaw));
            Vector3 arrow = Vector3.Zero;
            if (Pressed(Keys.Up)) arrow += fwdAxis;
            if (Pressed(Keys.Down)) arrow -= fwdAxis;
            if (Pressed(Keys.Right)) arrow += rightAxis;
            if (Pressed(Keys.Left)) arrow -= rightAxis;
            float lift = (Pressed(Keys.PageUp) ? 1 : 0) - (Pressed(Keys.PageDown) ? 1 : 0);

            bool solid = sel.Type == PieceType.Box || sel.Type == PieceType.Ramp;
            if (arrow != Vector3.Zero || lift != 0 || wheel != 0 || cycle != 0 || rotate)
            {
                EdPush();
                float g = EdGrid;
                if (arrow != Vector3.Zero)
                {
                    Vector3 d = arrow * g;
                    if (solid && Shift)
                    {
                        // Push the face on that side outward.
                        if (d.X > 0) sel.Max.X += d.X; else if (d.X < 0) sel.Min.X += d.X;
                        if (d.Z > 0) sel.Max.Z += d.Z; else if (d.Z < 0) sel.Min.Z += d.Z;
                    }
                    else if (solid && Alt)
                    {
                        // Pull the face on that side inward.
                        if (d.X > 0) sel.Max.X = Math.Max(sel.Min.X + 0.1f, sel.Max.X - d.X); else if (d.X < 0) sel.Min.X = Math.Min(sel.Max.X - 0.1f, sel.Min.X - d.X);
                        if (d.Z > 0) sel.Max.Z = Math.Max(sel.Min.Z + 0.1f, sel.Max.Z - d.Z); else if (d.Z < 0) sel.Min.Z = Math.Min(sel.Max.Z - 0.1f, sel.Min.Z - d.Z);
                    }
                    else if (sel.Type == PieceType.Pad && Shift) sel.Size = MathHelper.Clamp(sel.Size + (d.X + d.Z > 0 ? 0.1f : -0.1f), 0.3f, 10f);
                    else { sel.Min += d; sel.Max += d; }
                }
                if (lift != 0) { sel.Min.Y += lift * g; sel.Max.Y += lift * g; }
                if (wheel != 0)
                {
                    float step = Alt ? 0.1f : g;
                    if (solid) sel.Max.Y = Math.Max(sel.Min.Y + 0.1f, sel.Max.Y + wheel * step);
                    else if (sel.Type == PieceType.Pad) sel.Boost = MathHelper.Clamp(sel.Boost + wheel, 1, 60);
                    else { sel.Yaw = MathHelper.WrapAngle(sel.Yaw - wheel * MathHelper.PiOver4); sel.HasYaw = true; }
                }
                if (cycle != 0)
                {
                    if (solid) sel.Tile = NextTile(sel.Tile, cycle);
                    else if (sel.Type == PieceType.Decor) sel.Kind = (sel.Kind + cycle + MapData.DecorNames.Length) % MapData.DecorNames.Length;
                    else if (sel.Type == PieceType.Pickup) sel.Kind = (sel.Kind + cycle + MapData.PickupNames.Length) % MapData.PickupNames.Length;
                }
                if (rotate)
                {
                    if (sel.Type == PieceType.Ramp) sel.Dir = (sel.Dir + 1) % 4;
                    else if (sel.Type == PieceType.Spawn && sel.HasYaw && Math.Abs(MathHelper.WrapAngle(sel.Yaw + MathHelper.PiOver4)) < 0.01f) sel.HasYaw = false; // back to facing the centre
                    else if (sel.Type == PieceType.Spawn || sel.Type == PieceType.Decor)
                    {
                        float start = sel.HasYaw ? sel.Yaw : (float)Math.Atan2(sel.Pos.X, sel.Pos.Z);
                        sel.Yaw = MathHelper.WrapAngle((float)Math.Round((start - MathHelper.PiOver4) / MathHelper.PiOver4) * MathHelper.PiOver4);
                        sel.HasYaw = true;
                    }
                }
                EdRebuild();
            }
        }

        static int NextTile(int tile, int step)
        {
            int i = Array.IndexOf(BlockTiles, tile);
            return BlockTiles[((i < 0 ? 0 : i + step) % BlockTiles.Length + BlockTiles.Length) % BlockTiles.Length];
        }

        /// <summary>False (and says why) when the map already has as many pieces as a map may have.</summary>
        bool EdRoom()
        {
            if (edMap.Pieces.Count < MapData.MaxPieces) return true;
            EdSay("THIS MAP IS FULL (" + MapData.MaxPieces + " PIECES). DELETE SOMETHING FIRST.");
            return false;
        }

        void EdDuplicate()
        {
            if (!EdRoom()) return;
            EdPush();
            Piece p = EdSelected.Clone();
            Vector3 right = NearestAxis(Tuning.Right(edYaw));
            float w = p.Type == PieceType.Box || p.Type == PieceType.Ramp ? Math.Abs(Vector3.Dot(p.Max - p.Min, right)) : 2f;
            p.Min += right * w; p.Max += right * w;
            edMap.Pieces.Add(p); edSel = edMap.Pieces.Count - 1; edTool = Tool.Select;
            EdRebuild();
        }

        Rectangle EdPanelRect => new Rectangle(0, 0, 176 * UiScale, VH);
        Rectangle EdTopRect => new Rectangle(VW - 252 * UiScale, 0, 252 * UiScale, 30 * UiScale);
        bool EdOverUi(Point p) => EdPanelRect.Contains(p) || EdTopRect.Contains(p);

        void EdMouse()
        {
            edHasCursor = false;
            if (edLooking || !IsActive) return;
            bool down = ms.LeftButton == ButtonState.Pressed, wasDown = pms.LeftButton == ButtonState.Pressed;
            bool overUi = EdOverUi(ms.Position);
            Ray ray = EdMouseRay();

            // Where the mouse points: the top of whatever is under it, snapped to the grid.
            Vector3 hit;
            if (edLevel.Raycast(ray.Position, ray.Direction, 400, out float t))
            {
                hit = ray.Position + ray.Direction * t;
                float floor = edLevel.FloorBelow(hit - ray.Direction * 0.02f + new Vector3(0, 0.01f, 0));
                hit.Y = float.IsInfinity(floor) ? 0 : (float)Math.Round(floor / 0.05f) * 0.05f;
                edHasCursor = true;
            }
            else edHasCursor = PlaneHit(ray, 0, out hit);
            edCursor = new Vector3(Snap(hit.X), hit.Y, Snap(hit.Z));

            if (edDrawing)
            {
                if (PlaneHit(ray, edPlaneY, out Vector3 p)) edDragB = new Vector3(Snap(p.X), edPlaneY, Snap(p.Z));
                if (!down) { edDrawing = false; EdPlaceSolid(); }
                return;
            }
            if (edMoving)
            {
                Piece sel = EdSelected;
                if (sel != null && PlaneHit(ray, edPlaneY, out Vector3 p))
                {
                    Vector3 d = new Vector3(Snap(p.X - edDragA.X), 0, Snap(p.Z - edDragA.Z));
                    Vector3 want = edMoveOrig.Min + d;
                    if (want != sel.Min)
                    {
                        if (!edMoved) { edMoved = true; var cur = sel.Clone(); edMap.Pieces[edSel] = edMoveOrig; EdPush(); edMap.Pieces[edSel] = cur; sel = cur; }
                        sel.Min = edMoveOrig.Min + d; sel.Max = edMoveOrig.Max + d;
                        EdRebuild();
                    }
                }
                if (!down) edMoving = false;
                return;
            }
            if (overUi || !down || wasDown || !edHasCursor) return;

            // A fresh click in the level.
            switch (edTool)
            {
                case Tool.Select:
                {
                    edSel = EdPick(ray);
                    if (edSel >= 0)
                    {
                        edMoving = true; edMoved = false; edMoveOrig = EdSelected.Clone();
                        edPlaneY = edCursor.Y;
                        PlaneHit(ray, edPlaneY, out edDragA);
                    }
                    break;
                }
                case Tool.Box:
                case Tool.Ramp:
                    edDrawing = true; edPlaneY = edCursor.Y; edDragA = edDragB = edCursor;
                    break;
                default:
                {
                    var p = new Piece { Type = EdPointType, Pos = edCursor, Kind = edTool == Tool.Decor ? edDecor : edTool == Tool.Pickup ? edPickup : 0 };
                    if (p.Type == PieceType.Decor && p.Kind == 3) p.Pos += new Vector3(0, 8, 0); // the big pineapple floats
                    if (!EdRoom()) break;
                    EdPush(); edMap.Pieces.Add(p); edSel = edMap.Pieces.Count - 1; EdRebuild();
                    break;
                }
            }
        }

        /// <summary>The kind of piece a click places with the current point tool (pad, spawn, decor or pickup).</summary>
        PieceType EdPointType => edTool == Tool.Pad ? PieceType.Pad : edTool == Tool.Spawn ? PieceType.Spawn : edTool == Tool.Pickup ? PieceType.Pickup : edTool == Tool.Barrel ? PieceType.Barrel : PieceType.Decor;

        /// <summary>The box or ramp being dragged out, or null if the drag is not a usable size.</summary>
        Piece EdDraftSolid()
        {
            float x0 = Math.Min(edDragA.X, edDragB.X), x1 = Math.Max(edDragA.X, edDragB.X);
            float z0 = Math.Min(edDragA.Z, edDragB.Z), z1 = Math.Max(edDragA.Z, edDragB.Z);
            // A click without a drag makes a 2 by 2 metre piece.
            if (x1 - x0 < 0.01f) { x0 -= 1; x1 += 1; }
            if (z1 - z0 < 0.01f) { z0 -= 1; z1 += 1; }
            bool ramp = edTool == Tool.Ramp;
            return new Piece
            {
                Type = ramp ? PieceType.Ramp : PieceType.Box, Tile = ramp ? edRampTile : edTile, Dir = edDir,
                Min = new Vector3(x0, edPlaneY, z0), Max = new Vector3(x1, edPlaneY + edHeight, z1),
            };
        }

        void EdPlaceSolid()
        {
            if (!EdRoom()) return;
            EdPush(); edMap.Pieces.Add(EdDraftSolid()); edSel = edMap.Pieces.Count - 1; EdRebuild();
        }

        /// <summary>The piece (index in the map) under a ray. Clicking any symmetric copy picks the piece it came from.</summary>
        int EdPick(Ray ray)
        {
            int best = -1; float bestT = float.MaxValue;
            void Try(Vector3 min, Vector3 max, int src)
            {
                if (src < 0) return;
                if (Level.RayBox(ray.Position, ray.Direction, min, max, out float tn, out _) && tn < bestT) { bestT = tn; best = src; }
            }
            var L = edLevel;
            for (int i = 0; i < L.Boxes.Count; i++) Try(L.Boxes[i].Min, L.Boxes[i].Max, L.BoxSource[i]);
            for (int i = 0; i < L.Ramps.Count; i++) { var r = L.Ramps[i]; Try(new Vector3(r.MinX, r.BaseY, r.MinZ), new Vector3(r.MaxX, r.TopY, r.MaxZ), L.RampSource[i]); }
            for (int i = 0; i < L.Pads.Count; i++) { var p = L.Pads[i]; Try(new Vector3(p.X - p.Half, p.Y, p.Z - p.Half), new Vector3(p.X + p.Half, p.Y + 0.3f, p.Z + p.Half), L.PadSource[i]); }
            for (int i = 0; i < L.Spawns.Count; i++) { var s = L.Spawns[i].Pos; Try(s + new Vector3(-0.5f, 0, -0.5f), s + new Vector3(0.5f, 1.9f, 0.5f), L.SpawnSource[i]); }
            for (int i = 0; i < L.Barrels.Count; i++) Try(L.Barrels[i].Min, L.Barrels[i].Max, L.BarrelSource[i]);
            for (int i = 0; i < L.Pickups.Count; i++) { var s = L.Pickups[i].Pos; Try(s + new Vector3(-0.8f, 0, -0.8f), s + new Vector3(0.8f, 1.5f, 0.8f), L.PickupSource[i]); }
            for (int i = 0; i < L.Decor.Count; i++)
            {
                var d = L.Decor[i]; float r = d.Kind == 3 ? 1.5f : 0.6f, h = d.Kind == 3 ? 5.6f : 2f;
                Try(d.Pos + new Vector3(-r, 0, -r), d.Pos + new Vector3(r, h, r), L.DecorSource[i]);
            }
            return best;
        }

        // ---------------------------------------------------------------- 3D overlays

        void EdLine(Vector3 a, Vector3 b, float w, Color c)
        {
            Vector3 h = new Vector3(w);
            batch.Box(Matrix.Identity, Vector3.Min(a, b) - h, Vector3.Max(a, b) + h, Tiles.White, c);
        }

        void EdOutline(Vector3 min, Vector3 max, float w, Color c)
        {
            Vector3[] k = new Vector3[8];
            for (int i = 0; i < 8; i++) k[i] = new Vector3((i & 1) != 0 ? max.X : min.X, (i & 2) != 0 ? max.Y : min.Y, (i & 4) != 0 ? max.Z : min.Z);
            for (int i = 0; i < 8; i++)
                for (int bit = 1; bit < 8; bit <<= 1)
                    if ((i & bit) == 0) EdLine(k[i], k[i | bit], w, c);
        }

        void EdSpawnMarker(Vector3 pos, float yaw, Color c)
        {
            Matrix m = Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(pos);
            batch.Box(m, new Vector3(-0.12f, 0, -0.12f), new Vector3(0.12f, 1.8f, 0.12f), Tiles.White, c);
            batch.Box(m, new Vector3(-0.35f, 0, -0.35f), new Vector3(0.35f, 0.05f, 0.35f), Tiles.White, c);
            batch.Box(m, new Vector3(-0.08f, 1.45f, -0.9f), new Vector3(0.08f, 1.6f, -0.1f), Tiles.White, c);
            batch.Box(m, new Vector3(-0.2f, 1.42f, -1.0f), new Vector3(0.2f, 1.63f, -0.85f), Tiles.White, c);
        }

        void DrawEditorWorld(Matrix view, Matrix proj)
        {
            Reset3D();
            fx.World = Matrix.Identity; fx.View = view; fx.Projection = proj;
            var L = edLevel;
            Color cyan = new Color(60, 240, 255), pink = new Color(255, 60, 200), yellow = new Color(255, 230, 60);

            // Spawns are invisible in a match, so the editor shows them.
            for (int i = 0; i < L.Spawns.Count; i++)
                EdSpawnMarker(L.Spawns[i].Pos, L.Spawns[i].Yaw, L.SpawnSource[i] == edSel ? yellow : L.SpawnSource[i] < 0 ? new Color(255, 80, 80) : cyan);
            batch.Flush(GraphicsDevice, fx);

            // Everything below is see-through and drawn over the level.
            GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            float H = L.Half;
            Color axis = new Color(255, 60, 200, 150);
            switch (edMap.Symmetry)
            {
                case Symmetry.Mirror: EdLine(new Vector3(0, 0.03f, -H), new Vector3(0, 0.03f, H), 0.06f, axis); break;
                case Symmetry.Mirror4:
                case Symmetry.Rotate4:
                    EdLine(new Vector3(0, 0.03f, -H), new Vector3(0, 0.03f, H), 0.06f, axis);
                    EdLine(new Vector3(-H, 0.03f, 0), new Vector3(H, 0.03f, 0), 0.06f, axis); break;
                case Symmetry.Rotate2: EdLine(new Vector3(-0.6f, 0.03f, 0), new Vector3(0.6f, 0.03f, 0), 0.06f, axis); EdLine(new Vector3(0, 0.03f, -0.6f), new Vector3(0, 0.03f, 0.6f), 0.06f, axis); break;
            }

            // The selected piece and each of its copies.
            if (EdSelected != null)
            {
                bool first = true;
                foreach (var (q, flip) in MapData.Copies(edMap.Symmetry))
                {
                    Piece p = EdSelected.Transformed(q, flip);
                    Vector3 min = p.Min, max = p.Max;
                    if (p.Type == PieceType.Pad) { min -= new Vector3(p.Size, 0, p.Size); max += new Vector3(p.Size, 0.2f, p.Size); }
                    else if (p.Type == PieceType.Spawn) { min -= new Vector3(0.5f, 0, 0.5f); max += new Vector3(0.5f, 1.9f, 0.5f); }
                    else if (p.Type == PieceType.Pickup) { min -= new Vector3(0.8f, 0, 0.8f); max += new Vector3(0.8f, 1.5f, 0.8f); }
                    else if (p.Type == PieceType.Barrel) { min -= new Vector3(Level.BarrelR, 0, Level.BarrelR); max += new Vector3(Level.BarrelR, Level.BarrelH, Level.BarrelR); }
                    else if (p.Type == PieceType.Decor) { float r = p.Kind == 3 ? 1.5f : 0.6f; min -= new Vector3(r, 0, r); max += new Vector3(r, p.Kind == 3 ? 5.6f : 2f, r); }
                    EdOutline(min - new Vector3(0.02f), max + new Vector3(0.02f), first ? 0.05f : 0.025f, first ? yellow : new Color(255, 230, 60, 140));
                    first = false;
                }
            }

            // A ghost of what a click would make, with its symmetric copies.
            if (!edMenu && !edLooking && edHasCursor && !edMoving && !EdOverUi(ms.Position) && edTool != Tool.Select)
            {
                Piece ghost;
                if (edTool == Tool.Box || edTool == Tool.Ramp)
                {
                    if (!edDrawing) { edDragA = edDragB = edCursor; edPlaneY = edCursor.Y; }
                    ghost = EdDraftSolid();
                }
                else ghost = new Piece { Type = EdPointType, Pos = edCursor, Size = 1.3f };
                bool first = true;
                foreach (var (q, flip) in MapData.Copies(edMap.Symmetry))
                {
                    Piece p = ghost.Transformed(q, flip);
                    Color c = first ? new Color(60, 240, 255, 120) : new Color(255, 60, 200, 70);
                    if (p.Type == PieceType.Box) batch.Box(Matrix.Identity, p.Min, p.Max, Tiles.White, c);
                    else if (p.Type == PieceType.Ramp)
                    {
                        batch.Box(Matrix.Identity, p.Min, new Vector3(p.Max.X, p.Min.Y + 0.05f, p.Max.Z), Tiles.White, c);
                        // The high edge of the ramp.
                        Vector3 a, b; float top = p.Max.Y;
                        switch (p.Dir)
                        {
                            case 0: a = new Vector3(p.Max.X, top, p.Min.Z); b = new Vector3(p.Max.X, top, p.Max.Z); break;
                            case 1: a = new Vector3(p.Min.X, top, p.Max.Z); b = new Vector3(p.Max.X, top, p.Max.Z); break;
                            case 2: a = new Vector3(p.Min.X, top, p.Min.Z); b = new Vector3(p.Min.X, top, p.Max.Z); break;
                            default: a = new Vector3(p.Min.X, top, p.Min.Z); b = new Vector3(p.Max.X, top, p.Min.Z); break;
                        }
                        EdLine(a, b, 0.08f, c);
                        EdLine(new Vector3(a.X, p.Min.Y, a.Z), a, 0.05f, c); EdLine(new Vector3(b.X, p.Min.Y, b.Z), b, 0.05f, c);
                    }
                    else if (p.Type == PieceType.Pad) batch.Box(Matrix.Identity, p.Pos - new Vector3(1.3f, 0, 1.3f), p.Pos + new Vector3(1.3f, 0.1f, 1.3f), Tiles.White, c);
                    else if (p.Type == PieceType.Spawn) EdSpawnMarker(p.Pos, (float)Math.Atan2(p.Pos.X, p.Pos.Z), c);
                    else if (p.Type == PieceType.Pickup) FlatStar(p.Pos + new Vector3(0, 0.05f, 0), 1.1f, 0, c);
                    else if (p.Type == PieceType.Barrel) batch.Box(Matrix.Identity, p.Pos - new Vector3(Level.BarrelR, 0, Level.BarrelR), p.Pos + new Vector3(Level.BarrelR, Level.BarrelH, Level.BarrelR), Tiles.White, c);
                    else batch.Box(Matrix.Identity, p.Pos - new Vector3(0.4f, 0, 0.4f), p.Pos + new Vector3(0.4f, 1.5f, 0.4f), Tiles.White, c);
                    first = false;
                }
            }

            // The grid around the cursor.
            if (edHasCursor && !edLooking && !edMenu)
            {
                float g = EdGrid, y = edCursor.Y + 0.02f; int n = Math.Max(4, (int)(4 / g));
                for (int i = -n; i <= n; i++)
                {
                    float a = 1 - Math.Abs(i) / (float)(n + 1);
                    Color c = new Color(255, 255, 255) * (0.35f * a);
                    EdLine(new Vector3(edCursor.X + i * g, y, edCursor.Z - n * g), new Vector3(edCursor.X + i * g, y, edCursor.Z + n * g), 0.012f, c);
                    EdLine(new Vector3(edCursor.X - n * g, y, edCursor.Z + i * g), new Vector3(edCursor.X + n * g, y, edCursor.Z + i * g), 0.012f, c);
                }
                EdLine(edCursor, edCursor + new Vector3(0, 0.6f, 0), 0.04f, yellow);
            }
            batch.Flush(GraphicsDevice, fx);
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        }

        // ---------------------------------------------------------------- 2D

        bool SmallButton(Rectangle r, string label, bool on = false)
        {
            int u = UiScale;
            bool hover = IsMouseVisible && r.Contains(ms.Position);
            Fill(r, hover ? new Color(255, 60, 200) : on ? new Color(40, 150, 170) : new Color(70, 30, 120));
            Text(label, r.X + (r.Width - TextW(label, 1)) / 2, r.Y + (r.Height - Art.GlyphH * u) / 2, 1, Color.White);
            if (hover && uiClick) { sfx.Play(sfx.Click); return true; }
            return false;
        }

        void TileSwatch(int tile, int x, int y, int size)
        {
            sb.Draw(atlas, new Rectangle(x, y, size, size), new Rectangle(tile % Tiles.PerRow * Tiles.Size, tile / Tiles.PerRow * Tiles.Size, Tiles.Size, Tiles.Size), Color.White);
        }

        /// <summary>A clickable grid of every block texture, with the current one framed. Returns the y below it.</summary>
        int TilePalette(int current, int x, int y, int w, Action<int> pick)
        {
            int u = UiScale; const int perRow = 8;
            int cell = w / perRow, size = cell - 2 * u;
            Text(MapData.TileNames[current].ToUpperInvariant() + "  (CLICK OR [ ])", x, y, 1, Color.White); y += 11 * u;
            for (int i = 0; i < BlockTiles.Length; i++)
            {
                int tile = BlockTiles[i];
                var r = new Rectangle(x + i % perRow * cell, y + i / perRow * cell, size, size);
                bool hover = IsMouseVisible && r.Contains(ms.Position);
                if (tile == current || hover)
                    Fill(new Rectangle(r.X - u, r.Y - u, size + 2 * u, size + 2 * u), tile == current ? new Color(255, 230, 60) : new Color(255, 60, 200));
                TileSwatch(tile, r.X, r.Y, size);
                if (hover && uiClick) { sfx.Play(sfx.Click); pending = () => pick(tile); }
            }
            return y + (BlockTiles.Length + perRow - 1) / perRow * cell + 2 * u;
        }

        static string F(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        void DrawEditorUi(Matrix view, Matrix proj)
        {
            int u = UiScale;
            Color cyan = new Color(60, 240, 255), yellow = new Color(255, 210, 0), grey = new Color(190, 190, 210);
            Rectangle panel = EdPanelRect;
            Fill(panel, new Color(20, 8, 40, 225));
            Fill(new Rectangle(panel.Right - 2 * u, 0, 2 * u, VH), new Color(255, 60, 200));
            int x = 8 * u, w = panel.Width - 16 * u, y = 8 * u;

            Text("MAP EDITOR", x, y, 2, yellow); y += 20 * u;
            Text(edMap.Name + (edDirty ? " *" : ""), x, y, 1, Color.White); y += 14 * u;

            int bw = (w - 4 * u) / 2, bh = 14 * u;
            for (int i = 0; i < ToolNames.Length; i++)
            {
                var r = new Rectangle(x + (i % 2) * (bw + 4 * u), y + (i / 2) * (bh + 3 * u), bw, bh);
                int ti = i;
                if (SmallButton(r, (i + 1) + " " + ToolNames[i], edTool == (Tool)i)) pending = () => { edTool = (Tool)ti; if (edTool != Tool.Select) edSel = -1; };
            }
            y += (ToolNames.Length + 1) / 2 * (bh + 3 * u) + 4 * u;
            Text("SYMMETRY (Y)", x, y, 1, cyan); y += 10 * u;
            if (SmallButton(new Rectangle(x, y, w, bh), MapData.SymmetryLabel(edMap.Symmetry)))
                pending = () => { EdPush(); edMap.Symmetry = (Symmetry)(((int)edMap.Symmetry + 1) % 5); EdRebuild(); };
            y += bh + 6 * u;
            Text("GRID (G) " + F(EdGrid) + " M", x, y, 1, cyan); y += 16 * u;

            // What the keys do right now: edit the selection, or set up the next piece.
            Piece sel = EdSelected;
            Fill(new Rectangle(x - 2 * u, y - 3 * u, w + 4 * u, 1 * u), new Color(255, 255, 255, 60));
            if (sel != null)
            {
                Text("SELECTED " + sel.Type.ToString().ToUpperInvariant(), x, y, 1, yellow); y += 12 * u;
                Vector3 s = sel.Max - sel.Min;
                switch (sel.Type)
                {
                    case PieceType.Box:
                    case PieceType.Ramp:
                        Text(F(s.X) + " X " + F(s.Z) + " M, " + F(s.Y) + " TALL", x, y, 1, Color.White); y += 10 * u;
                        y = TilePalette(sel.Tile, x, y, w, t => { if (EdSelected != null && EdSelected.Tile != t) { EdPush(); EdSelected.Tile = t; EdRebuild(); } });
                        if (sel.Type == PieceType.Ramp) { Text("RISES TOWARD " + DirLabels[sel.Dir], x, y, 1, Color.White); y += 10 * u; }
                        break;
                    case PieceType.Pad:
                        Text("BOOST " + F(sel.Boost) + "  (WHEEL)", x, y, 1, Color.White); y += 10 * u;
                        Text("SIZE " + F(sel.Size * 2) + " M  (SHIFT+ARROWS)", x, y, 1, Color.White); y += 10 * u;
                        break;
                    case PieceType.Spawn:
                        Text(sel.HasYaw ? "FACING SET (R TO TURN)" : "FACES THE CENTRE (R TO TURN)", x, y, 1, Color.White); y += 10 * u;
                        break;
                    case PieceType.Decor:
                        Text(MapData.DecorNames[sel.Kind].ToUpperInvariant() + "  [ ]", x, y, 1, Color.White); y += 10 * u;
                        break;
                    case PieceType.Pickup:
                        Text(PickupLabels[sel.Kind] + "  [ ]", x, y, 1, Color.White); y += 10 * u;
                        break;
                    case PieceType.Barrel:
                        Text("EXPLODING BARREL", x, y, 1, Color.White); y += 10 * u;
                        break;
                }
                Text("AT " + F(sel.Min.X) + ", " + F(sel.Min.Y) + ", " + F(sel.Min.Z), x, y, 1, grey); y += 14 * u;
                string[] help = {
                    "DRAG OR ARROWS: MOVE", "PGUP PGDN: UP AND DOWN",
                    sel.Type == PieceType.Box || sel.Type == PieceType.Ramp ? "SHIFT+ARROW: GROW A SIDE" : null,
                    sel.Type == PieceType.Box || sel.Type == PieceType.Ramp ? "ALT+ARROW: SHRINK A SIDE" : null,
                    sel.Type == PieceType.Box || sel.Type == PieceType.Ramp ? "WHEEL: HEIGHT (ALT FINE)" : null,
                    sel.Type == PieceType.Ramp ? "R: TURN THE RAMP" : sel.Type == PieceType.Decor ? "R OR WHEEL: TURN IT" : null,
                    "CTRL+D: COPY - DEL: DELETE" };
                foreach (var h in help) if (h != null) { Text(h, x, y, 1, grey); y += 10 * u; }
            }
            else
            {
                Text("NEXT " + ToolNames[(int)edTool], x, y, 1, yellow); y += 12 * u;
                string[] help;
                switch (edTool)
                {
                    case Tool.Box:
                    case Tool.Ramp:
                        int tile = edTool == Tool.Ramp ? edRampTile : edTile;
                        Text("HEIGHT " + F(edHeight) + " M  (WHEEL)", x, y, 1, Color.White); y += 10 * u;
                        y = TilePalette(tile, x, y, w, t => { if (edTool == Tool.Ramp) edRampTile = t; else edTile = t; });
                        if (edTool == Tool.Ramp) { Text("RISES TOWARD " + DirLabels[edDir] + " (R)", x, y, 1, Color.White); y += 10 * u; }
                        help = new[] { "DRAG ON ANY SURFACE TO", "DRAW THE FOOTPRINT.", "A CLICK MAKES A 2 X 2." };
                        break;
                    case Tool.Decor:
                        Text(MapData.DecorNames[edDecor].ToUpperInvariant() + "  [ ]", x, y, 1, Color.White); y += 10 * u;
                        help = new[] { "CLICK TO PLACE. DECOR HAS", "NO COLLISION." };
                        break;
                    case Tool.Pad:
                        help = new[] { "CLICK TO PLACE A JUMP PAD." };
                        break;
                    case Tool.Spawn:
                        help = new[] { "CLICK TO PLACE A SPAWN.", "8 IN TOTAL IS PLENTY." };
                        break;
                    case Tool.Pickup:
                        Text(PickupLabels[edPickup] + "  [ ]", x, y, 1, Color.White); y += 10 * u;
                        help = new[] { "CLICK TO PLACE A PICKUP.", "[ ] CHANGES WHICH ONE.", "IT COMES BACK " + (int)Tuning.PickupRespawn + " S", "AFTER SOMEONE GRABS IT." };
                        break;
                    case Tool.Barrel:
                        help = new[] { "CLICK TO PLACE AN EXPLODING", "BARREL. SHOOT IT, OR BLOW", "IT UP WITH ANOTHER ONE.", "IT COMES BACK " + (int)Tuning.BarrelRespawn + " S LATER." };
                        break;
                    default:
                        help = new[] { "CLICK A PIECE TO SELECT IT,", "THEN DRAG IT OR USE THE KEYS." };
                        break;
                }
                y += 4 * u;
                foreach (var h in help) { Text(h, x, y, 1, grey); y += 10 * u; }
            }

            // General keys and the state of the map at the bottom of the panel.
            int by = VH - 26 * u;
            const string keys = "RIGHT MOUSE: LOOK - WASD: FLY - E Q: UP DOWN - T: TOP VIEW - CTRL+Z: UNDO";
            Text(keys, panel.Right + (VW - panel.Right - TextW(keys, 1)) / 2, VH - 12 * u, 1, new Color(255, 255, 255, 200));
            int blocked = 0; foreach (var s in edLevel.Spawns) if (edLevel.Collides(s.Pos)) blocked++;
            int count = edLevel.Boxes.Count + edLevel.Ramps.Count + edLevel.Pads.Count + edLevel.Decor.Count + edLevel.Spawns.Count + edLevel.Pickups.Count + edLevel.Barrels.Count - 5;
            Text(edMap.Pieces.Count + " PIECES, " + count + " WITH COPIES", x, by, 1, Color.White); by += 10 * u;
            bool noSpawn = edLevel.SpawnSource.Count > 0 && edLevel.SpawnSource[0] < 0;
            Text(noSpawn ? "NO SPAWNS YET" : edLevel.Spawns.Count + " SPAWNS" + (blocked > 0 ? ", " + blocked + " BLOCKED" : ""), x, by, 1,
                noSpawn || blocked > 0 ? new Color(255, 120, 120) : new Color(120, 255, 140));

            // Top right.
            Rectangle top = EdTopRect;
            int tw = (top.Width - 16 * u) / 3, tx = top.X + 4 * u;
            if (SmallButton(new Rectangle(tx, 6 * u, tw, 18 * u), "TEST F5")) pending = TestMap;
            if (SmallButton(new Rectangle(tx + tw + 4 * u, 6 * u, tw, 18 * u), "SAVE CTRL+S")) pending = EdSave;
            if (SmallButton(new Rectangle(tx + 2 * (tw + 4 * u), 6 * u, tw, 18 * u), "MENU ESC")) pending = () => { edMenu = true; edMaps = MapLibrary.List(); };

            if (edStatusT > 0)
            {
                int sw = TextW(edStatus, 1) + 16 * u, sx = panel.Right + (VW - panel.Right - sw) / 2;
                Fill(new Rectangle(sx, VH - 36 * u, sw, 16 * u), new Color(20, 8, 40, 215));
                Text(edStatus, sx + 8 * u, VH - 32 * u, 1, new Color(120, 255, 140) * Math.Min(1, edStatusT));
            }

            if (edMenu) DrawEditorMenu();
        }

        void DrawEditorMenu()
        {
            int u = UiScale, w = 240 * u, x = (VW - w) / 2, h = 18 * u;
            Fill(new Rectangle(0, 0, VW, VH), new Color(0, 0, 0, 110));
            int listRows = Math.Min(edMaps.Count, 8);
            int ph = (212 + listRows * 16) * u, y = Math.Max(8 * u, (VH - ph) / 2);
            Panel(new Rectangle(x - 14 * u, y, w + 28 * u, ph)); y += 12 * u;
            TextC("MAP", y, 2, new Color(255, 210, 0)); y += 26 * u;

            // Name field.
            var nr = new Rectangle(x, y, w, h);
            Text("NAME (CLICK TO TYPE)", x, y - 10 * u, 1, new Color(60, 240, 255));
            Fill(nr, edNameFocus ? new Color(50, 30, 90) : new Color(25, 12, 50));
            Fill(new Rectangle(nr.X, nr.Bottom - u, nr.Width, u), edNameFocus ? new Color(255, 60, 200) : Color.Gray);
            Text(edMap.Name + (edNameFocus && (int)(time * 2) % 2 == 0 ? "_" : ""), x + 4 * u, y + (h - 8 * u) / 2, 1, Color.White);
            if (uiClick) edNameFocus = nr.Contains(ms.Position);
            y += h + 4 * u;
            Text("SAVES AS " + MapLibrary.FileNameFor(edMap.Name), x, y + 3 * u, 1, new Color(190, 190, 210));
            if (SmallButton(new Rectangle(x + w - 96 * u, y, 96 * u, 14 * u), "OPEN MAPS FOLDER")) pending = EdOpenFolder;
            y += 20 * u;

            int hw = (w - 4 * u) / 2;
            if (SmallButton(new Rectangle(x, y, hw, h), "SAVE")) pending = EdSave;
            if (SmallButton(new Rectangle(x + hw + 4 * u, y, hw, h), "TEST IT (F5)")) pending = () => { edMenu = false; TestMap(); };
            y += h + 8 * u;

            Text("ARENA " + F(edMap.Size * 2) + " M ACROSS", x, y + 5 * u, 1, Color.White);
            // Quick sizes: normal (like Madhouse) or large (about twice the floor). Fine-tune with - and +.
            int qx = x + w - 2 * h - 8 * u - 2 * (44 * u + 4 * u);
            if (SmallButton(new Rectangle(qx, y, 44 * u, h), "NORMAL", edMap.Size == NormalSize)) pending = () => { EdPush(); edMap.Size = NormalSize; EdRebuild(); };
            if (SmallButton(new Rectangle(qx + 48 * u, y, 44 * u, h), "LARGE", edMap.Size == LargeSize)) pending = () => { EdPush(); edMap.Size = LargeSize; edMap.WallHeight = Math.Max(edMap.WallHeight, 14); EdRebuild(); };
            if (SmallButton(new Rectangle(x + w - 2 * h - 4 * u, y, h, h), "-")) pending = () => { EdPush(); edMap.Size = Math.Max(8, edMap.Size - 2); EdRebuild(); };
            if (SmallButton(new Rectangle(x + w - h, y, h, h), "+")) pending = () => { EdPush(); edMap.Size = Math.Min(120, edMap.Size + 2); EdRebuild(); };
            y += h + 4 * u;
            Text("OUTER WALLS " + F(edMap.WallHeight) + " M TALL", x, y + 5 * u, 1, Color.White);
            if (SmallButton(new Rectangle(x + w - 2 * h - 4 * u, y, h, h), "-")) pending = () => { EdPush(); edMap.WallHeight = Math.Max(1, edMap.WallHeight - 1); EdRebuild(); };
            if (SmallButton(new Rectangle(x + w - h, y, h, h), "+")) pending = () => { EdPush(); edMap.WallHeight = Math.Min(60, edMap.WallHeight + 1); EdRebuild(); };
            y += h + 10 * u;

            Text("OPEN A MAP", x, y, 1, new Color(60, 240, 255)); y += 11 * u;
            for (int i = 0; i < listRows; i++)
            {
                var e = edMaps[i];
                string label = edConfirm == OpenKey(e) ? "UNSAVED! CLICK AGAIN TO OPEN " + e.Name
                             : e.Name + (e.BuiltIn ? "  (BUILT IN)" : e.User ? "" : "  (SHIPPED)");
                if (SmallButton(new Rectangle(x, y, w, 14 * u), label)) pending = () => EdLoad(e);
                y += 16 * u;
            }
            if (SmallButton(new Rectangle(x, y, hw, 14 * u), edConfirm == "new" ? "UNSAVED! CLICK AGAIN" : "+ NEW MAP")) pending = () => EdNew(false);
            if (SmallButton(new Rectangle(x + hw + 4 * u, y, hw, 14 * u), edConfirm == "newlarge" ? "UNSAVED! CLICK AGAIN" : "+ NEW LARGE MAP")) pending = () => EdNew(true);
            y += 24 * u;

            if (SmallButton(new Rectangle(x, y, hw, h), "BACK TO EDITING")) pending = () => edMenu = false;
            string exit = edConfirm == "exit" ? "UNSAVED! CLICK AGAIN" : "EXIT TO MAIN MENU";
            if (SmallButton(new Rectangle(x + hw + 4 * u, y, hw, h), exit))
                pending = () => { if (EdConfirm("exit")) ExitEditor(); };
        }
    }
}
