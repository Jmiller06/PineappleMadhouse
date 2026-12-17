using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace PineappleMadhouse
{
    public partial class Game1
    {
        int VW => GraphicsDevice.Viewport.Width;
        int VH => GraphicsDevice.Viewport.Height;
        int UiScale => Math.Max(1, VH / 360);

        protected override void Draw(GameTime gameTime)
        {
            frame++;
            bool capture = demoPath != null && frame >= demoFrames;
            if (capture)
            {
                demoTarget = new RenderTarget2D(GraphicsDevice, VW, VH, false, SurfaceFormat.Color, DepthFormat.Depth24);
                GraphicsDevice.SetRenderTarget(demoTarget);
            }

            Player me = screen == Screen.Playing ? session.Local : null;
            Vector3 eye; float camYaw, camPitch, roll = 0;
            if (screen == Screen.Editor)
            {
                eye = edCam; camYaw = edYaw; camPitch = edPitch;
            }
            else if (demoMode == "barrels" || demoMode == "kaboom")
            {
                eye = new Vector3(12.6f, 1.8f, 15.0f);
                camYaw = Tuning.YawTo(new Vector3(8.8f, 0.6f, 16.6f) - eye); camPitch = -0.17f;
            }
            else if (demoMode == "armor")
            {
                eye = new Vector3(19.6f, 4.9f, 2.6f);
                camYaw = Tuning.YawTo(new Vector3(22.1f, 4.0f, -1f) - eye); camPitch = -0.3f;
            }
            else if (demoMode == "launcher")
            {
                // Close-up of the rocket launcher floating high over the arena.
                eye = new Vector3(1.6f, 15.9f, 2.4f);
                camYaw = Tuning.YawTo(new Vector3(0, 0, 0) - new Vector3(eye.X, 0, eye.Z)); camPitch = -0.12f;
            }
            else if (demoMode == "boots")
            {
                // Close-up of the rocket boots on top of the disco platform.
                eye = new Vector3(1.3f, 4.3f, 1.9f);
                camYaw = Tuning.YawTo(-eye); camPitch = -0.2f;
            }
            else if (demoMode == "rocket")
            {
                eye = new Vector3(9.6f, 1.5f, -3.4f);
                camYaw = Tuning.YawTo(new Vector3(10.3f, 0, -1) - eye); camPitch = -0.05f;
            }
            else if (demoMode == "pickup" || demoMode == "drops")
            {
                // Close-up of the SMG pickup under the disco platform.
                eye = new Vector3(1.5f, 1.25f, 2.2f);
                camYaw = Tuning.YawTo(-eye); camPitch = -0.12f;
            }
            else if (demoCam != null)
            {
                eye = new Vector3(demoCam[0], demoCam[1], demoCam[2]);
                camYaw = MathHelper.ToRadians(demoCam[3]); camPitch = MathHelper.ToRadians(demoCam[4]);
            }
            else if (me != null && demoMode != "top")
            {
                eye = me.Pos + new Vector3(0, me.Alive ? Tuning.Eye : 0.5f, 0);
                camYaw = yaw; camPitch = pitch - kick * 0.04f;
                if (!me.Alive) roll = 0.5f;
            }
            else
            {
                // Lazy orbit for the menu.
                float a = demoMode == "top" ? 0.6f : time * 0.12f;
                float scale = (shownLevel?.Half ?? 24) / 24f;
                float r = (demoMode == "top" ? 40 : 30) * scale, h = (demoMode == "top" ? 34 : 14) * scale;
                eye = new Vector3((float)Math.Sin(a) * r, h, (float)Math.Cos(a) * r);
                camYaw = Tuning.YawTo(-eye); camPitch = -(float)Math.Atan2(h - 2, r);
            }
            Vector3 look = Tuning.Look(camYaw, camPitch);
            Matrix view = Matrix.CreateLookAt(eye, eye + look, Vector3.Up) * Matrix.CreateRotationZ(roll);
            float speedFov = me != null ? MathHelper.Clamp((mover.HorizSpeed - 9) * 0.6f, 0, 12) : 0;
            float fov = MathHelper.ToRadians(MathHelper.Lerp(78 + speedFov, 30, zoom));
            float aspect = VW / (float)VH;
            Matrix proj = Matrix.CreatePerspectiveFieldOfView(fov, aspect, 0.05f, 400f);

            GraphicsDevice.Clear(new Color(20, 10, 60));
            // Sky: a tall gradient that slides with pitch so there is a horizon.
            sb.Begin(samplerState: SamplerState.LinearClamp);
            int skyH = VH * 3, skyY = (int)(-VH * 1.4f + camPitch / 1.5f * VH * 1.2f);
            sb.Draw(sky, new Rectangle(0, skyY, VW, skyH), Color.White);
            sb.End();

            DrawWorld(view, proj, eye, me);
            if (screen == Screen.Editor) DrawEditorWorld(view, proj);
            if (me != null && me.Alive && demoMode != "top" && demoMode != "pickup" && demoMode != "drops" && demoMode != "launcher" && demoMode != "armor" && demoMode != "barrels" && demoMode != "kaboom" && demoMode != "boots" && demoMode != "rocket") DrawViewModel(view, aspect);

            sb.Begin(samplerState: SamplerState.PointClamp);
            if (screen == Screen.Menu) { if (optionsOpen) DrawOptions(); else DrawMenu(); }
            else if (screen == Screen.Connecting) { Panel(new Rectangle(0, VH / 2 - 30 * UiScale, VW, 60 * UiScale)); TextC(session is ClientSession cs && cs.Connected ? "GETTING THE MAP FROM THE HOST..." : "KNOCKING ON " + addrText + " ...", VH / 2 - 8 * UiScale, 2, Color.White); TextC("ESC TO GIVE UP", VH / 2 + 12 * UiScale, 1, Color.Gray); }
            else if (screen == Screen.Editor) DrawEditorUi(view, proj);
            else if (me != null && demoMode != "pickup" && demoMode != "drops" && demoMode != "boots" && demoMode != "rocket" && demoMode != "launcher" && demoMode != "armor" && demoMode != "barrels" && demoMode != "kaboom") DrawHud(me, view, proj);
            sb.End();
            uiClick = false;

            if (capture)
            {
                GraphicsDevice.SetRenderTarget(null);
                using (var f = File.Create(demoPath)) demoTarget.SaveAsPng(f, demoTarget.Width, demoTarget.Height);
                Exit();
            }
            base.Draw(gameTime);
        }

        // ---------------------------------------------------------------- 3D

        void Reset3D()
        {
            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            GraphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
        }

        void DrawWorld(Matrix view, Matrix proj, Vector3 eye, Player me)
        {
            Reset3D();
            fx.World = Matrix.Identity; fx.View = view; fx.Projection = proj;
            Matrix cam = Matrix.Invert(view);

            // A striped retro sun, drawn behind everything.
            GraphicsDevice.DepthStencilState = DepthStencilState.None;
            Vector3 sun = eye + Vector3.Normalize(new Vector3(-0.35f, 0.28f, -0.9f)) * 300;
            Vector3 sr = Vector3.Normalize(Vector3.Cross(sun - eye, Vector3.Up)) * 55, su = Vector3.Up * 55;
            batch.Quad(sun - sr - su, sun + sr - su, sun + sr + su, sun - sr + su, Tiles.Sun, Color.White);
            batch.Flush(GraphicsDevice, fx);
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;

            GraphicsDevice.SetVertexBuffer(levelVb);
            foreach (var pass in fx.CurrentTechnique.Passes) { pass.Apply(); GraphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, levelTris); }
            GraphicsDevice.SetVertexBuffer(null);

            Level lvl = shownLevel;
            float pulse = 0.75f + 0.25f * (float)Math.Sin(time * 8);
            foreach (var p in lvl.Pads)
                batch.Box(Matrix.Identity, new Vector3(p.X - p.Half, p.Y, p.Z - p.Half), new Vector3(p.X + p.Half, p.Y + 0.06f, p.Z + p.Half), Tiles.Pad, new Color(pulse, pulse, pulse));
            foreach (var d in lvl.Decor) DrawDecor(d);
            for (int i = 0; i < lvl.Barrels.Count; i++) if (lvl.BarrelUp[i]) DrawBarrel(lvl.Barrels[i]);
            ulong up = screen == Screen.Playing ? session.PickupsUp : ulong.MaxValue;
            for (int i = 0; i < lvl.Pickups.Count; i++) DrawPickup(lvl.Pickups[i], (up >> i & 1) != 0, i);
            if (screen == Screen.Playing)
                for (int i = 0; i < session.Drops.Count; i++)
                {
                    Drop d = session.Drops[i];
                    // Dropped boots blink when they're about to vanish.
                    if (d.Kind == Tuning.PickupBoots && d.TimeLeft < 5 && (int)(time * 8) % 2 == 0) continue;
                    DrawPickupItem(d.Pos, d.Kind, 0.55f, 7 + i);
                }

            if (screen == Screen.Playing)
                foreach (var p in session.Players)
                    if (p.Alive && (p != me || demoMode == "top")) DrawPlayer(p);

            if (screen == Screen.Playing) foreach (var r in session.Rockets) DrawRocketShell(r.Pos, r.Vel);
            foreach (var p in particles)
            {
                Vector3 h = new Vector3(p.Size);
                batch.Box(Matrix.Identity, p.Pos - h, p.Pos + h, Tiles.White, p.Color);
            }
            foreach (var t in tracers)
            {
                Vector3 d = t.B - t.A; float len = d.Length();
                if (len < 0.01f) continue;
                d /= len;
                Matrix m = Matrix.CreateWorld((t.A + t.B) * 0.5f, d, Math.Abs(d.Y) > 0.99f ? Vector3.UnitX : Vector3.Up);
                float w = 0.012f + 0.03f * t.Life / 0.25f;
                batch.Box(m, new Vector3(-w, -w, -len / 2), new Vector3(w, w, len / 2), Tiles.White, new Color(255, 240, 120));
            }
            batch.Flush(GraphicsDevice, fx);
        }

        void DrawDecor(Decor d)
        {
            Matrix m = Matrix.CreateRotationY(d.Yaw) * Matrix.CreateTranslation(d.Pos);
            Color pink = new Color(255, 120, 170), orange = new Color(255, 120, 20), duck = new Color(255, 225, 40);
            switch (d.Kind)
            {
                case 0: // plastic lawn flamingo
                    batch.Box(m, new Vector3(-0.03f, 0, -0.03f), new Vector3(0.03f, 0.9f, 0.03f), Tiles.White, new Color(60, 60, 60));
                    batch.Box(m, new Vector3(-0.18f, 0.9f, -0.35f), new Vector3(0.18f, 1.25f, 0.3f), Tiles.White, pink);
                    batch.Box(m, new Vector3(-0.06f, 1.2f, -0.4f), new Vector3(0.06f, 1.9f, -0.28f), Tiles.White, pink);
                    batch.Box(m, new Vector3(-0.08f, 1.8f, -0.6f), new Vector3(0.08f, 1.95f, -0.28f), Tiles.White, pink);
                    batch.Box(m, new Vector3(-0.05f, 1.72f, -0.72f), new Vector3(0.05f, 1.84f, -0.58f), Tiles.White, new Color(30, 30, 30));
                    break;
                case 1: // traffic cone
                    batch.Box(m, new Vector3(-0.3f, 0, -0.3f), new Vector3(0.3f, 0.06f, 0.3f), Tiles.White, orange);
                    for (int i = 0; i < 5; i++)
                    {
                        float w = 0.22f - i * 0.04f, y = 0.06f + i * 0.15f;
                        batch.Box(m, new Vector3(-w, y, -w), new Vector3(w, y + 0.15f, w), Tiles.White, i == 2 || i == 3 ? Color.White : orange);
                    }
                    break;
                case 2: // rubber duck
                    m = Matrix.CreateRotationY(time * 0.8f) * Matrix.CreateTranslation(d.Pos + new Vector3(0, 0.05f * (float)Math.Sin(time * 3), 0));
                    batch.Box(m, new Vector3(-0.35f, 0, -0.45f), new Vector3(0.35f, 0.45f, 0.45f), Tiles.White, duck);
                    batch.Box(m, new Vector3(-0.22f, 0.45f, -0.5f), new Vector3(0.22f, 0.85f, -0.08f), Tiles.White, duck);
                    batch.Box(m, new Vector3(-0.14f, 0.5f, -0.72f), new Vector3(0.14f, 0.62f, -0.5f), Tiles.White, orange);
                    batch.Box(m, new Vector3(-0.23f, 0.66f, -0.4f), new Vector3(0.23f, 0.74f, -0.32f), Tiles.White, new Color(20, 20, 20));
                    break;
                case 3: // the big pineapple in the sky
                    m = Matrix.CreateRotationY(time * 0.6f) * Matrix.CreateTranslation(d.Pos + new Vector3(0, 0.4f * (float)Math.Sin(time * 1.3f), 0));
                    batch.Box(m, new Vector3(-1.3f, 0, -1.3f), new Vector3(1.3f, 3.4f, 1.3f), Tiles.Pineapple, Color.White);
                    batch.Box(m, new Vector3(-1.32f, 1.6f, -1.32f), new Vector3(1.32f, 2.9f, -1.3f), Tiles.Face, Color.White);
                    for (int i = 0; i < 5; i++)
                    {
                        Matrix lm = Matrix.CreateRotationZ(0.45f) * Matrix.CreateRotationY(i * MathHelper.TwoPi / 5) * Matrix.CreateTranslation(0, 3.4f, 0) * m;
                        batch.Box(lm, new Vector3(-0.25f, 0, -0.25f), new Vector3(0.25f, 1.9f, 0.25f), Tiles.Leaf, Color.White);
                    }
                    batch.Box(m, new Vector3(-0.3f, 3.4f, -0.3f), new Vector3(0.3f, 5.6f, 0.3f), Tiles.Leaf, Color.White);
                    break;
            }
        }

        /// <summary>A five-pointed star lying flat, its points out at radius r.</summary>
        void FlatStar(Vector3 c, float r, float spin, Color col)
        {
            float inner = r * 0.42f;
            for (int i = 0; i < 5; i++)
            {
                float a = spin + i * MathHelper.TwoPi / 5, b = a + MathHelper.Pi / 5, z = a - MathHelper.Pi / 5;
                Vector3 tip = c + new Vector3((float)Math.Sin(a) * r, 0, (float)Math.Cos(a) * r);
                Vector3 l = c + new Vector3((float)Math.Sin(z) * inner, 0, (float)Math.Cos(z) * inner);
                Vector3 rr = c + new Vector3((float)Math.Sin(b) * inner, 0, (float)Math.Cos(b) * inner);
                batch.Quad(c, l, tip, rr, Tiles.White, col);
            }
        }

        /// <summary>
        /// A pickup turning slowly and bobbing over a star: the SMG over a blue one, rocket boots over a green one.
        /// Once taken, only a faint star shows until it comes back.
        /// </summary>
        void DrawPickup(PickupSpot s, bool there, int index)
        {
            Vector3 c = s.Pos + new Vector3(0, 0.03f, 0);
            Color fill = StarFill(s.Kind);
            if (!there)
            {
                FlatStar(c, 0.9f, 0, new Color(fill.R / 3, fill.G / 3, fill.B / 3, 140));
                return;
            }
            DrawPickupItem(s.Pos, s.Kind, 1, index);
        }

        /// <summary>The spinning, bobbing item over its star. starSize 1 is a map pickup; dropped items get a smaller star.</summary>
        void DrawPickupItem(Vector3 pos, int kind, float starSize, int index)
        {
            var s = new PickupSpot { Pos = pos, Kind = kind };
            Vector3 c = s.Pos + new Vector3(0, 0.03f, 0);
            float glow = 0.8f + 0.2f * (float)Math.Sin(time * 3 + index);
            bool boots = s.Kind == Tuning.PickupBoots;
            bool armor = s.Kind == Tuning.PickupArmor;
            Color rim = boots ? new Color(150, 255, 140) : armor ? new Color(255, 240, 150) : new Color(120, 190, 255), fill = StarFill(s.Kind);
            FlatStar(c, 1.1f * starSize, 0, new Color(rim.ToVector3() * glow));
            FlatStar(c + new Vector3(0, 0.01f, 0), 0.9f * starSize, 0, new Color(fill.ToVector3() * glow));
            float bob = 0.12f * (float)Math.Sin(time * 2.2f + index);
            float spin = time * 1.1f + index;
            if (boots)
            {
                Matrix b = Matrix.CreateTranslation(0, 0, 0.03f) * Matrix.CreateScale(1.9f) * Matrix.CreateRotationY(spin) * Matrix.CreateTranslation(s.Pos + new Vector3(0, 0.45f + bob, 0));
                DrawBoot(Matrix.CreateTranslation(-0.17f, 0, 0) * b, -1, false);
                DrawBoot(Matrix.CreateTranslation(0.17f, 0, 0) * b, 1, false);
                return;
            }
            if (armor)
            {
                Matrix vm = Matrix.CreateTranslation(0, -1.05f, 0) * Matrix.CreateScale(1.25f) * Matrix.CreateRotationY(spin)
                          * Matrix.CreateTranslation(s.Pos + new Vector3(0, 1.0f + bob, 0));
                DrawVest(vm);
                return;
            }
            if (s.Kind == Tuning.PickupRocket)
            {
                Matrix lm = Matrix.CreateTranslation(0, -0.03f, 0.05f) * Matrix.CreateScale(1.5f) * Matrix.CreateRotationY(spin)
                          * Matrix.CreateTranslation(s.Pos + new Vector3(0, 0.8f + bob, 0));
                DrawLauncher(lm, true);
                return;
            }
            // Spin about the middle of the gun, not its grip.
            Matrix m = Matrix.CreateTranslation(0, -0.02f, 0.15f) * Matrix.CreateScale(2.2f) * Matrix.CreateRotationY(spin)
                     * Matrix.CreateTranslation(s.Pos + new Vector3(0, 0.75f + bob, 0));
            DrawMp5(m, 0);
        }

        /// <summary>
        /// One rocket boot: a wheat-coloured steel-toed work boot with a space-shuttle booster strapped to its outer side
        /// (side -1 is the left foot, 1 the right). The sole is at the origin and the toe points down -Z.
        /// </summary>
        void DrawBoot(Matrix m, int side, bool firing)
        {
            Color wheat = new Color(206, 150, 66), sole = new Color(72, 46, 26), collar = new Color(96, 56, 26), lace = new Color(40, 26, 16);
            Color white = new Color(240, 240, 235), soot = new Color(35, 35, 38);
            batch.Box(m, new Vector3(-0.125f, 0, -0.215f), new Vector3(0.125f, 0.05f, 0.14f), Tiles.White, sole);
            batch.Box(m, new Vector3(-0.115f, 0.05f, -0.2f), new Vector3(0.115f, 0.145f, 0.13f), Tiles.White, wheat);
            batch.Box(m, new Vector3(-0.115f, 0.145f, -0.06f), new Vector3(0.115f, 0.31f, 0.13f), Tiles.White, wheat);
            batch.Box(m, new Vector3(-0.122f, 0.3f, -0.07f), new Vector3(0.122f, 0.35f, 0.14f), Tiles.White, collar);
            // Steel toe cap.
            batch.Box(m, new Vector3(-0.121f, 0.05f, -0.218f), new Vector3(0.121f, 0.125f, -0.12f), Tiles.Metal, Color.White);
            // Laces up the front.
            for (int i = 0; i < 4; i++)
            {
                float y = 0.16f + i * 0.04f;
                batch.Box(m, new Vector3(-0.06f, y, -0.066f), new Vector3(0.06f, y + 0.012f, -0.056f), Tiles.White, lace);
            }
            batch.Box(m, new Vector3(-0.05f, 0.14f, -0.12f), new Vector3(0.05f, 0.15f, -0.06f), Tiles.White, lace);

            // The booster: a white solid-rocket tube with a pointed nose, strapped on with a grey band.
            Matrix r = Matrix.CreateTranslation(side * 0.2f, 0, 0.03f) * m;
            batch.Box(m, new Vector3(side > 0 ? 0.11f : -0.175f, 0.18f, 0.0f), new Vector3(side > 0 ? 0.175f : -0.11f, 0.21f, 0.06f), Tiles.Metal, Color.White);
            batch.Box(m, new Vector3(side > 0 ? 0.11f : -0.175f, 0.08f, 0.0f), new Vector3(side > 0 ? 0.175f : -0.11f, 0.1f, 0.06f), Tiles.Metal, Color.White);
            batch.Box(r, new Vector3(-0.032f, 0.07f, -0.032f), new Vector3(0.032f, 0.36f, 0.032f), Tiles.White, white);
            batch.Box(r, new Vector3(-0.034f, 0.12f, -0.034f), new Vector3(0.034f, 0.13f, 0.034f), Tiles.White, new Color(200, 200, 195));
            batch.Box(r, new Vector3(-0.034f, 0.29f, -0.034f), new Vector3(0.034f, 0.3f, 0.034f), Tiles.White, new Color(200, 200, 195));
            batch.Box(r, new Vector3(-0.022f, 0.36f, -0.022f), new Vector3(0.022f, 0.4f, 0.022f), Tiles.White, white);
            batch.Box(r, new Vector3(-0.011f, 0.4f, -0.011f), new Vector3(0.011f, 0.425f, 0.011f), Tiles.White, white);
            // The nozzle, flared and pointing out the back.
            Matrix nz = Matrix.CreateRotationX(-0.5f) * Matrix.CreateTranslation(0, 0.07f, 0.03f) * r;
            batch.Box(nz, new Vector3(-0.026f, -0.026f, 0), new Vector3(0.026f, 0.026f, 0.05f), Tiles.White, soot);
            batch.Box(nz, new Vector3(-0.036f, -0.036f, 0.05f), new Vector3(0.036f, 0.036f, 0.08f), Tiles.White, soot);
            if (firing)
            {
                // Flickering flame out of the nozzle; the smoke is particles.
                float len = 0.22f + (float)rng.NextDouble() * 0.2f;
                batch.Box(nz, new Vector3(-0.034f, -0.034f, 0.08f), new Vector3(0.034f, 0.034f, 0.08f + len), Tiles.White, new Color(255, 120, 20));
                batch.Box(nz, new Vector3(-0.02f, -0.02f, 0.07f), new Vector3(0.02f, 0.02f, 0.08f + len * 0.6f), Tiles.White, new Color(255, 240, 160));
            }
        }

        /// <summary>An exploding barrel: the red barrel texture with the yellow caution stripes, and dark rims top and bottom.</summary>
        void DrawBarrel(BarrelSpot b)
        {
            batch.Box(Matrix.Identity, b.Min, b.Max, Tiles.Barrel, Color.White, 0, Tiles.Hazard);
            Color rim = new Color(70, 20, 20);
            float r = Level.BarrelR + 0.015f;
            batch.Box(Matrix.Identity, b.Pos + new Vector3(-r, 0, -r), b.Pos + new Vector3(r, 0.06f, r), Tiles.White, rim);
            batch.Box(Matrix.Identity, b.Pos + new Vector3(-r, Level.BarrelH - 0.06f, -r), b.Pos + new Vector3(r, Level.BarrelH + 0.005f, r), Tiles.White, rim);
        }

        /// <summary>Star colours: green for power-ups you wear for a while, yellow for armor, blue for weapons.</summary>
        static Color StarFill(int kind) => kind == Tuning.PickupBoots ? new Color(30, 200, 50) : kind == Tuning.PickupArmor ? new Color(240, 190, 20) : new Color(25, 90, 255);

        /// <summary>
        /// A tactical vest sized to fit over a player's torso (which spans y 0.75 to 1.38 at the origin): front and back
        /// plates, shoulder straps, a row of pouches and a big yellow ARMOR patch.
        /// </summary>
        void DrawVest(Matrix m)
        {
            Color tan = new Color(150, 132, 92), dark = new Color(96, 84, 58), strap = new Color(60, 52, 38), patch = new Color(250, 210, 40);
            batch.Box(m, new Vector3(-0.31f, 0.8f, -0.2f), new Vector3(0.31f, 1.34f, -0.16f), Tiles.White, tan);   // front plate
            batch.Box(m, new Vector3(-0.31f, 0.8f, 0.16f), new Vector3(0.31f, 1.34f, 0.2f), Tiles.White, tan);     // back plate
            batch.Box(m, new Vector3(-0.31f, 0.8f, -0.16f), new Vector3(-0.29f, 1.2f, 0.16f), Tiles.White, dark);  // side panels
            batch.Box(m, new Vector3(0.29f, 0.8f, -0.16f), new Vector3(0.31f, 1.2f, 0.16f), Tiles.White, dark);
            batch.Box(m, new Vector3(-0.24f, 1.34f, -0.2f), new Vector3(-0.12f, 1.4f, 0.2f), Tiles.White, strap);  // shoulder straps
            batch.Box(m, new Vector3(0.12f, 1.34f, -0.2f), new Vector3(0.24f, 1.4f, 0.2f), Tiles.White, strap);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.27f + i * 0.19f;
                batch.Box(m, new Vector3(x, 0.84f, -0.25f), new Vector3(x + 0.16f, 1.0f, -0.2f), Tiles.White, dark); // magazine pouches
                batch.Box(m, new Vector3(x + 0.02f, 0.98f, -0.255f), new Vector3(x + 0.14f, 1.02f, -0.2f), Tiles.White, strap);
            }
            batch.Box(m, new Vector3(-0.15f, 1.12f, -0.205f), new Vector3(0.15f, 1.24f, -0.2f), Tiles.White, patch);
            batch.Box(m, new Vector3(-0.15f, 1.0f, 0.2f), new Vector3(0.15f, 1.16f, 0.205f), Tiles.White, patch);
        }

        /// <summary>
        /// An olive-drab shoulder-fired rocket launcher, the tube running down -Z from the grip at the origin, with a
        /// red-tipped warhead poking out of the front while it is loaded.
        /// </summary>
        void DrawLauncher(Matrix m, bool loadedRound)
        {
            Color olive = new Color(92, 104, 52), dark = new Color(60, 68, 34), black = new Color(28, 28, 30), steel = new Color(110, 112, 118);
            // The tube, with bands, a flared muzzle and a bell-shaped back end.
            batch.Box(m, new Vector3(-0.055f, 0.0f, -0.62f), new Vector3(0.055f, 0.11f, 0.42f), Tiles.White, olive);
            batch.Box(m, new Vector3(-0.06f, -0.005f, -0.3f), new Vector3(0.06f, 0.115f, -0.26f), Tiles.White, dark);
            batch.Box(m, new Vector3(-0.06f, -0.005f, 0.1f), new Vector3(0.06f, 0.115f, 0.14f), Tiles.White, dark);
            batch.Box(m, new Vector3(-0.068f, -0.013f, -0.66f), new Vector3(0.068f, 0.123f, -0.6f), Tiles.White, dark);
            batch.Box(m, new Vector3(-0.07f, -0.015f, 0.42f), new Vector3(0.07f, 0.125f, 0.47f), Tiles.White, dark);
            batch.Box(m, new Vector3(-0.085f, -0.03f, 0.47f), new Vector3(0.085f, 0.14f, 0.53f), Tiles.White, black);
            // Pistol grip and trigger, a front grip, and a boxy sight on the left.
            Matrix grip = Matrix.CreateRotationX(-0.25f) * m;
            batch.Box(grip, new Vector3(-0.02f, -0.13f, -0.03f), new Vector3(0.02f, 0.0f, 0.03f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.004f, -0.045f, -0.065f), new Vector3(0.004f, 0.0f, -0.05f), Tiles.White, steel);
            batch.Box(m, new Vector3(-0.018f, -0.11f, -0.34f), new Vector3(0.018f, 0.0f, -0.29f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.11f, 0.06f, -0.2f), new Vector3(-0.055f, 0.11f, -0.08f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.1f, 0.07f, -0.205f), new Vector3(-0.065f, 0.1f, -0.2f), Tiles.White, new Color(90, 180, 255));
            // Shoulder pad.
            batch.Box(m, new Vector3(-0.06f, -0.03f, 0.18f), new Vector3(0.06f, 0.0f, 0.36f), Tiles.White, black);
            if (loadedRound)
            {
                // The warhead: an olive body tapering to a red tip.
                batch.Box(m, new Vector3(-0.045f, 0.01f, -0.74f), new Vector3(0.045f, 0.1f, -0.62f), Tiles.White, new Color(70, 80, 40));
                batch.Box(m, new Vector3(-0.032f, 0.023f, -0.82f), new Vector3(0.032f, 0.087f, -0.74f), Tiles.White, new Color(200, 40, 30));
                batch.Box(m, new Vector3(-0.015f, 0.04f, -0.86f), new Vector3(0.015f, 0.07f, -0.82f), Tiles.White, new Color(200, 40, 30));
            }
        }

        /// <summary>A rocket in flight, pointing the way it is going, with a flame out the back.</summary>
        void DrawRocketShell(Vector3 pos, Vector3 vel)
        {
            float sp = vel.Length(); if (sp < 0.01f) return;
            Vector3 d = vel / sp;
            Matrix m = Matrix.CreateWorld(pos, d, Math.Abs(d.Y) > 0.99f ? Vector3.UnitX : Vector3.Up);
            batch.Box(m, new Vector3(-0.05f, -0.05f, -0.2f), new Vector3(0.05f, 0.05f, 0.18f), Tiles.White, new Color(70, 80, 40));
            batch.Box(m, new Vector3(-0.035f, -0.035f, -0.3f), new Vector3(0.035f, 0.035f, -0.2f), Tiles.White, new Color(200, 40, 30));
            batch.Box(m, new Vector3(-0.1f, -0.006f, 0.1f), new Vector3(0.1f, 0.006f, 0.2f), Tiles.White, new Color(50, 50, 50));
            batch.Box(m, new Vector3(-0.006f, -0.1f, 0.1f), new Vector3(0.006f, 0.1f, 0.2f), Tiles.White, new Color(50, 50, 50));
            float len = 0.2f + (float)rng.NextDouble() * 0.2f;
            batch.Box(m, new Vector3(-0.045f, -0.045f, 0.18f), new Vector3(0.045f, 0.045f, 0.18f + len), Tiles.White, new Color(255, 120, 20));
            batch.Box(m, new Vector3(-0.025f, -0.025f, 0.18f), new Vector3(0.025f, 0.025f, 0.18f + len * 0.6f), Tiles.White, new Color(255, 240, 160));
        }

        /// <summary>
        /// A blocky MP5-style submachine gun, about real size. The grip is at the origin and the muzzle points down -Z.
        /// magDrop slides the magazine out (0 in, 1 all the way out) for the reload.
        /// </summary>
        void DrawMp5(Matrix m, float magDrop)
        {
            Color steel = new Color(58, 60, 66), black = new Color(26, 26, 30), dark = new Color(40, 41, 46);
            // Receiver, with the cocking tube running forward over the barrel.
            batch.Box(m, new Vector3(-0.022f, 0, -0.29f), new Vector3(0.022f, 0.062f, 0.02f), Tiles.White, steel);
            batch.Box(m, new Vector3(-0.012f, 0.044f, -0.47f), new Vector3(0.012f, 0.07f, -0.29f), Tiles.White, dark);
            batch.Box(m, new Vector3(0.022f, 0.048f, -0.36f), new Vector3(0.034f, 0.058f, -0.33f), Tiles.White, black); // cocking handle
            // Fat, flared handguard and the short barrel poking out of it.
            batch.Box(m, new Vector3(-0.029f, -0.012f, -0.45f), new Vector3(0.029f, 0.046f, -0.29f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.031f, -0.016f, -0.43f), new Vector3(0.031f, 0.042f, -0.41f), Tiles.White, dark);
            batch.Box(m, new Vector3(-0.011f, 0.012f, -0.55f), new Vector3(0.011f, 0.034f, -0.45f), Tiles.White, dark);
            batch.Box(m, new Vector3(-0.016f, 0.008f, -0.52f), new Vector3(0.016f, 0.038f, -0.5f), Tiles.White, dark);  // barrel lugs
            // Hooded front sight and the drum rear sight.
            batch.Box(m, new Vector3(-0.02f, 0.07f, -0.47f), new Vector3(-0.014f, 0.105f, -0.45f), Tiles.White, black);
            batch.Box(m, new Vector3(0.014f, 0.07f, -0.47f), new Vector3(0.02f, 0.105f, -0.45f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.02f, 0.1f, -0.47f), new Vector3(0.02f, 0.108f, -0.45f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.003f, 0.07f, -0.462f), new Vector3(0.003f, 0.092f, -0.458f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.022f, 0.062f, -0.03f), new Vector3(0.022f, 0.1f, 0.012f), Tiles.White, black);
            // Pistol grip, trigger guard and trigger.
            Matrix grip = Matrix.CreateRotationX(-0.28f) * m;
            batch.Box(grip, new Vector3(-0.019f, -0.12f, -0.04f), new Vector3(0.019f, 0.0f, 0.018f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.012f, -0.05f, -0.11f), new Vector3(0.012f, -0.042f, -0.03f), Tiles.White, black);
            batch.Box(m, new Vector3(-0.004f, -0.04f, -0.085f), new Vector3(0.004f, 0.0f, -0.075f), Tiles.White, steel);
            // The banana-curved magazine, raked forward.
            Matrix mag = Matrix.CreateTranslation(0, -magDrop * 0.3f, 0) * m;
            batch.Box(mag, new Vector3(-0.013f, -0.07f, -0.215f), new Vector3(0.013f, 0.002f, -0.175f), Tiles.White, black);
            // Each lower segment hangs from the bottom of the one above, tipped further forward.
            Matrix mag2 = Matrix.CreateRotationX(0.3f) * Matrix.CreateTranslation(0, -0.07f, -0.195f) * mag;
            batch.Box(mag2, new Vector3(-0.013f, -0.065f, -0.02f), new Vector3(0.013f, 0.003f, 0.02f), Tiles.White, black);
            Matrix mag3 = Matrix.CreateRotationX(0.6f) * Matrix.CreateTranslation(0, -0.132f, -0.214f) * mag;
            batch.Box(mag3, new Vector3(-0.014f, -0.06f, -0.021f), new Vector3(0.014f, 0.003f, 0.021f), Tiles.White, black);
            // Retractable stock: two struts and a butt plate.
            batch.Box(m, new Vector3(-0.024f, 0.012f, 0.02f), new Vector3(-0.016f, 0.022f, 0.24f), Tiles.White, steel);
            batch.Box(m, new Vector3(0.016f, 0.012f, 0.02f), new Vector3(0.024f, 0.022f, 0.24f), Tiles.White, steel);
            batch.Box(m, new Vector3(-0.024f, 0.042f, 0.02f), new Vector3(-0.016f, 0.05f, 0.24f), Tiles.White, steel);
            batch.Box(m, new Vector3(0.016f, 0.042f, 0.02f), new Vector3(0.024f, 0.05f, 0.24f), Tiles.White, steel);
            batch.Box(m, new Vector3(-0.026f, -0.05f, 0.235f), new Vector3(0.026f, 0.07f, 0.255f), Tiles.White, black);
        }

        void DrawPlayer(Player p)
        {
            Color shirt = PlayerColors[p.Id % 8], skin = new Color(246, 196, 40), pants = new Color(60, 60, 90);
            Matrix root = Matrix.CreateRotationY(p.RenderYaw) * Matrix.CreateTranslation(p.RenderPos);
            float swing = (float)Math.Sin(p.WalkPhase) * 0.7f;
            Matrix Hinge(float y, float angle) => Matrix.CreateTranslation(0, -y, 0) * Matrix.CreateRotationX(angle) * Matrix.CreateTranslation(0, y, 0) * root;

            batch.Box(Hinge(0.75f, swing), new Vector3(-0.24f, 0, -0.11f), new Vector3(-0.03f, 0.75f, 0.11f), Tiles.White, pants);
            batch.Box(Hinge(0.75f, -swing), new Vector3(0.03f, 0, -0.11f), new Vector3(0.24f, 0.75f, 0.11f), Tiles.White, pants);
            if (p.Boots)
            {
                DrawBoot(Matrix.CreateTranslation(-0.135f, -0.01f, 0) * Hinge(0.75f, swing), -1, p.Thrust);
                DrawBoot(Matrix.CreateTranslation(0.135f, -0.01f, 0) * Hinge(0.75f, -swing), 1, p.Thrust);
            }
            batch.Box(root, new Vector3(-0.28f, 0.75f, -0.16f), new Vector3(0.28f, 1.38f, 0.16f), Tiles.Shirt, shirt);
            if (p.Armor > 0) DrawVest(root);
            batch.Box(Hinge(1.33f, -swing * 0.6f), new Vector3(-0.42f, 0.8f, -0.08f), new Vector3(-0.28f, 1.36f, 0.08f), Tiles.White, skin);

            // Weapon arm: aims with pitch, or chops when swinging.
            float chop = p.SwingAnim > 0 ? (float)Math.Sin((1 - p.SwingAnim / 0.3f) * Math.PI) * 1.6f : 0;
            Matrix arm = Hinge(1.3f, p.Weapon != Weapon.Shillelagh ? p.Pitch : 0.9f - chop);
            if (p.Weapon == Weapon.Rocket)
            {
                batch.Box(arm, new Vector3(0.28f, 1.18f, -0.5f), new Vector3(0.42f, 1.32f, 0.08f), Tiles.White, skin);
                DrawLauncher(Matrix.CreateScale(1.4f) * Matrix.CreateTranslation(0.36f, 1.42f, -0.15f) * arm, true);
            }
            else if (p.Weapon == Weapon.Smg)
            {
                batch.Box(arm, new Vector3(0.28f, 1.18f, -0.5f), new Vector3(0.42f, 1.32f, 0.08f), Tiles.White, skin);
                DrawMp5(Matrix.CreateScale(1.5f) * Matrix.CreateTranslation(0.35f, 1.2f, -0.45f) * arm, 0);
            }
            else if (p.Weapon == Weapon.Rifle)
            {
                batch.Box(arm, new Vector3(0.28f, 1.18f, -0.5f), new Vector3(0.42f, 1.32f, 0.08f), Tiles.White, skin);
                batch.Box(arm, new Vector3(0.31f, 1.22f, -1.25f), new Vector3(0.37f, 1.28f, -0.3f), Tiles.Metal, Color.White);
                batch.Box(arm, new Vector3(0.3f, 1.14f, -0.7f), new Vector3(0.38f, 1.26f, 0.15f), Tiles.Wood, Color.White);
            }
            else
            {
                batch.Box(arm, new Vector3(0.28f, 1.18f, -0.5f), new Vector3(0.42f, 1.32f, 0.08f), Tiles.White, skin);
                batch.Box(arm, new Vector3(0.32f, 1.0f, -0.52f), new Vector3(0.38f, 1.8f, -0.46f), Tiles.Wood, Color.White);
                batch.Box(arm, new Vector3(0.27f, 1.75f, -0.57f), new Vector3(0.43f, 1.95f, -0.41f), Tiles.Wood, new Color(170, 170, 170));
            }

            // Pineapple head with sunglasses.
            Matrix head = Hinge(1.4f, MathHelper.Clamp(p.Pitch, -0.8f, 0.8f));
            batch.Box(head, new Vector3(-0.23f, 1.4f, -0.23f), new Vector3(0.23f, 1.9f, 0.23f), Tiles.Pineapple, Color.White);
            batch.Box(head, new Vector3(-0.235f, 1.42f, -0.24f), new Vector3(0.235f, 1.88f, -0.23f), Tiles.Face, Color.White);
            for (int i = 0; i < 4; i++)
            {
                Matrix lm = Matrix.CreateRotationZ(0.5f) * Matrix.CreateRotationY(i * MathHelper.PiOver2 + 0.4f) * Matrix.CreateTranslation(0, 1.9f, 0) * head;
                batch.Box(lm, new Vector3(-0.05f, 0, -0.05f), new Vector3(0.05f, 0.32f, 0.05f), Tiles.Leaf, Color.White);
            }
            batch.Box(head, new Vector3(-0.05f, 1.9f, -0.05f), new Vector3(0.05f, 2.3f, 0.05f), Tiles.Leaf, Color.White);
        }

        void DrawViewModel(Matrix view, float aspect)
        {
            GraphicsDevice.Clear(ClearOptions.DepthBuffer, Color.Black, 1, 0);
            Reset3D();
            fx.View = Matrix.Identity; fx.World = Matrix.Identity;
            fx.Projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(60), aspect, 0.01f, 10f);
            float bob = (float)Math.Sin(walk) * 0.008f, sway = (float)Math.Cos(walk * 0.5f) * 0.006f;
            if (weapon == Weapon.Rocket)
            {
                // Over the right shoulder. It dips while the next rocket goes in.
                float load = tubeT > 0 ? (float)Math.Sin((1 - tubeT / Tuning.RocketInterval) * Math.PI) : 0;
                Vector3 at = new Vector3(0.21f + sway, -0.15f + bob - load * 0.06f, -0.36f + kick * 0.08f);
                Matrix m = Matrix.CreateScale(0.6f) * Matrix.CreateRotationX(kick * 0.12f - load * 0.2f) * Matrix.CreateRotationY(0.03f) * Matrix.CreateTranslation(at);
                DrawLauncher(m, rockets > 0 && tubeT <= Tuning.RocketInterval * 0.4f);
            }
            else if (weapon == Weapon.Smg)
            {
                // No sights to look down: it lives at the hip. The reload tips it over and swaps the magazine.
                float rt = smgReloadT > 0 ? 1 - smgReloadT / Tuning.SmgReload : 0;
                float dip = smgReloadT > 0 ? (float)Math.Sin(rt * Math.PI) : 0;
                float magDrop = smgReloadT > 0 ? (rt < 0.5f ? MathHelper.Clamp(rt * 4, 0, 1) : MathHelper.Clamp((0.8f - rt) * 4, 0, 1)) : 0;
                float shake = kick > 0 ? ((float)rng.NextDouble() - 0.5f) * 0.004f * kick : 0;
                Vector3 hip = new Vector3(0.15f + sway + shake, -0.16f + bob - dip * 0.08f + shake, -0.44f + kick * 0.035f);
                Matrix m = Matrix.CreateScale(0.85f) * Matrix.CreateRotationZ(dip * 0.6f) * Matrix.CreateRotationX(kick * 0.05f - dip * 0.25f) * Matrix.CreateRotationY(0.04f) * Matrix.CreateTranslation(hip);
                DrawMp5(m, magDrop);
                if (muzzleFlash > 0)
                {
                    Matrix f = Matrix.CreateRotationZ((float)rng.NextDouble() * 3) * Matrix.CreateTranslation(0, 0.023f, -0.58f) * m;
                    batch.Box(f, new Vector3(-0.035f, -0.035f, -0.04f), new Vector3(0.035f, 0.035f, 0.02f), Tiles.White, new Color(255, 220, 120));
                    batch.Box(f, new Vector3(-0.018f, -0.018f, -0.07f), new Vector3(0.018f, 0.018f, 0.02f), Tiles.White, new Color(255, 255, 220));
                }
            }
            else if (weapon == Weapon.Rifle)
            {
                float dip = reloadT > 0 ? (float)Math.Sin((1 - reloadT / Tuning.ReloadTime) * Math.PI) : 0;
                Vector3 hip = new Vector3(0.2f + sway, -0.17f + bob - dip * 0.12f, -0.3f + kick * 0.09f);
                Vector3 aim = new Vector3(0, -0.075f, -0.22f + kick * 0.09f);
                Matrix m = Matrix.CreateRotationZ(dip * 0.5f) * Matrix.CreateRotationX(kick * 0.14f - dip * 0.35f) * Matrix.CreateTranslation(Vector3.Lerp(hip, aim, zoom));
                batch.Box(m, new Vector3(-0.014f, 0.01f, -0.8f), new Vector3(0.014f, 0.04f, -0.1f), Tiles.Metal, Color.White);
                batch.Box(m, new Vector3(-0.03f, -0.05f, -0.5f), new Vector3(0.03f, 0.012f, 0.2f), Tiles.Wood, Color.White);
                batch.Box(m, new Vector3(-0.012f, 0.04f, -0.79f), new Vector3(0.012f, 0.06f, -0.76f), Tiles.White, new Color(40, 40, 40));
                // The bolt slides back while a round goes in.
                float bolt = loaded ? 0 : 0.08f;
                batch.Box(m, new Vector3(0.014f, 0.015f, -0.16f + bolt), new Vector3(0.06f, 0.035f, -0.13f + bolt), Tiles.Metal, Color.White);
                batch.Box(m, new Vector3(0.05f, -0.01f, -0.165f + bolt), new Vector3(0.075f, 0.04f, -0.125f + bolt), Tiles.White, new Color(30, 30, 30));
                if (reloadT > 0)
                {
                    // A single brass round, hand-fed.
                    float t = 1 - reloadT / Tuning.ReloadTime;
                    Vector3 r = Vector3.Lerp(new Vector3(0.15f, -0.25f, -0.1f), new Vector3(0, 0.05f, -0.2f), MathHelper.Clamp(t * 1.6f, 0, 1));
                    if (t < 0.7f) batch.Box(m, r - new Vector3(0.008f, 0.008f, 0.04f), r + new Vector3(0.008f, 0.008f, 0.04f), Tiles.White, new Color(230, 180, 60));
                }
            }
            else
            {
                float s = swingT > 0 ? 1 - swingT / Tuning.SwingTime : 1;
                float arc = swingT > 0 ? (float)Math.Sin(Math.Min(1, s * 1.8f) * Math.PI) : 0;
                Matrix m = Matrix.CreateRotationZ(-0.25f + arc * 0.9f) * Matrix.CreateRotationX(-0.35f - arc * 1.3f)
                         * Matrix.CreateTranslation(0.24f + sway - arc * 0.2f, -0.3f + bob + arc * 0.08f, -0.42f - arc * 0.12f);
                batch.Box(m, new Vector3(-0.02f, 0, -0.02f), new Vector3(0.02f, 0.5f, 0.02f), Tiles.Wood, Color.White);
                batch.Box(m, new Vector3(-0.05f, 0.46f, -0.05f), new Vector3(0.05f, 0.6f, 0.05f), Tiles.Wood, new Color(170, 170, 170));
                batch.Box(m, new Vector3(-0.03f, 0.56f, -0.08f), new Vector3(0.03f, 0.63f, 0.0f), Tiles.Wood, new Color(150, 150, 150));
            }
            batch.Flush(GraphicsDevice, fx);
        }

        // ---------------------------------------------------------------- 2D helpers

        int TextW(string s, int scale) => s.Length * Art.GlyphW * scale * UiScale;

        void Text(string s, int x, int y, int scale, Color c, bool shadow = true)
        {
            int k = scale * UiScale;
            if (shadow) Text(s, x + k, y + k, scale, new Color(0, 0, 0, 180), false);
            for (int i = 0; i < s.Length; i++)
            {
                int ch = char.ToUpperInvariant(s[i]) - 32;
                if (ch <= 0 || ch >= 64) continue;
                sb.Draw(font, new Rectangle(x + i * Art.GlyphW * k, y, Art.GlyphW * k, Art.GlyphH * k),
                    new Rectangle(ch % 16 * Art.GlyphW, ch / 16 * Art.GlyphH, Art.GlyphW, Art.GlyphH), c);
            }
        }

        /// <summary>Splits text into lines of at most max characters, breaking at spaces.</summary>
        static List<string> Wrap(string s, int max)
        {
            var lines = new List<string>();
            max = Math.Max(10, max);
            while (s.Length > max)
            {
                int cut = s.LastIndexOf(' ', max);
                if (cut <= 0) cut = max;
                lines.Add(s.Substring(0, cut).TrimEnd()); s = s.Substring(cut).TrimStart();
            }
            if (s.Length > 0) lines.Add(s);
            return lines;
        }

        void TextC(string s, int y, int scale, Color c) => Text(s, (VW - TextW(s, scale)) / 2, y, scale, c);
        void Fill(Rectangle r, Color c) => sb.Draw(white, r, c);
        void Panel(Rectangle r) { Fill(r, new Color(20, 8, 40, 215)); Fill(new Rectangle(r.X, r.Y, r.Width, 2 * UiScale), new Color(255, 60, 200)); Fill(new Rectangle(r.X, r.Bottom - 2 * UiScale, r.Width, 2 * UiScale), new Color(60, 240, 255)); }

        bool Button(Rectangle r, string label, Color? color = null)
        {
            bool hover = IsMouseVisible && r.Contains(ms.Position);
            Fill(r, hover ? new Color(255, 60, 200) : (color ?? new Color(70, 30, 120)));
            Fill(new Rectangle(r.X, r.Bottom - 2 * UiScale, r.Width, 2 * UiScale), new Color(0, 0, 0, 90));
            Text(label, r.X + (r.Width - TextW(label, 2)) / 2, r.Y + (r.Height - Art.GlyphH * 2 * UiScale) / 2 + UiScale, 2, Color.White);
            if (hover && uiClick) { sfx.Play(sfx.Click); return true; }
            return false;
        }

        void Field(Rectangle r, string label, string value, int index)
        {
            Text(label, r.X, r.Y - 11 * UiScale, 1, new Color(60, 240, 255));
            Fill(r, focus == index ? new Color(50, 30, 90) : new Color(25, 12, 50));
            Fill(new Rectangle(r.X, r.Bottom - UiScale, r.Width, UiScale), focus == index ? new Color(255, 60, 200) : Color.Gray);
            Text(value + (focus == index && (int)(time * 2) % 2 == 0 ? "_" : ""), r.X + 4 * UiScale, r.Y + (r.Height - Art.GlyphH * 2 * UiScale) / 2 + UiScale, 2, Color.White);
            if (uiClick && r.Contains(ms.Position)) focus = index;
        }

        // ---------------------------------------------------------------- menu

        void DrawMenu()
        {
            int u = UiScale, cx = VW / 2;
            const string title = "PINEAPPLE MADHOUSE";
            int tw = TextW(title, 4), tx = cx - tw / 2;
            for (int i = 0; i < title.Length; i++)
            {
                int bounce = (int)(Math.Sin(time * 3 + i * 0.6f) * 4 * u);
                Text(title[i].ToString(), tx + i * Art.GlyphW * 4 * u, 40 * u + bounce, 4, PlayerColors[(i + (int)(time * 2)) % 8]);
            }
            // A long error (such as a version mismatch) wraps over the subtitle instead of running off the
            // screen, and the updater's progress stays visible under it.
            if (menuError.Length > 0)
            {
                var lines = Wrap(menuError, Math.Min(80, (VW - 40 * u) / (Art.GlyphW * u)));
                int total = lines.Count + (updater.Status.Length > 0 ? 1 : 0);
                int ey = 88 * u - (total - 1) * 10 * u;
                foreach (var line in lines) { TextC(line, ey, 1, new Color(255, 120, 120)); ey += 10 * u; }
                if (updater.Status.Length > 0) TextC(updater.Status, ey, 1, new Color(120, 255, 140));
            }
            else
            {
                TextC("AN ARENA SHOOTER OF QUESTIONABLE TASTE", 82 * u, 1, Color.White);
                if (updater.Status.Length > 0) TextC(updater.Status, 90 * u, 1, new Color(120, 255, 140));
            }

            int w = 220 * u, x = cx - w / 2, y = 116 * u, h = 20 * u;
            Panel(new Rectangle(x - 16 * u, y - 20 * u, w + 32 * u, 204 * u));
            Field(new Rectangle(x, y, w, h), "YOUR NAME", nameText, 0); y += 36 * u;
            Field(new Rectangle(x, y, w, h), "HOST ADDRESS (ONLY NEEDED TO JOIN)", addrText, 1); y += 26 * u;
            if (Button(new Rectangle(x, y, h, h), "<")) pending = () => PickMenuMap(-1);
            if (Button(new Rectangle(x + w - h, y, h, h), ">")) pending = () => PickMenuMap(1);
            Fill(new Rectangle(x + h + 2 * u, y, w - 2 * h - 4 * u, h), new Color(25, 12, 50));
            string mapLabel = "MAP: " + menuMap.Name;
            Text(mapLabel, x + (w - TextW(mapLabel, 1)) / 2, y + (h - Art.GlyphH * u) / 2, 1, new Color(255, 210, 0)); y += 24 * u;
            if (Button(new Rectangle(x, y, w, h), "HOST A GAME")) pending = () => StartHost(); y += 24 * u;
            if (Button(new Rectangle(x, y, w, h), "JOIN A GAME")) pending = StartJoin; y += 24 * u;
            if (Button(new Rectangle(x, y, w, h), "MAP EDITOR")) pending = () => OpenEditor(menuMap.Clone()); y += 24 * u;
            if (Button(new Rectangle(x, y, w / 2 - 2 * u, h), "OPTIONS")) pending = OpenOptions;
            if (Button(new Rectangle(x + w / 2 + 2 * u, y, w / 2 - 2 * u, h), "QUIT", new Color(90, 30, 50))) pending = Exit;
            Text("V" + GameVersion.Current, 4 * u, VH - 10 * u, 1, new Color(255, 255, 255, 170));
            TextC("WASD MOVE - SPACE JUMP, AGAIN IN MID AIR, HOLD TO BUNNY HOP - SHIFT DASH", VH - 34 * u, 1, Color.White);
            TextC("CLICK FIRE - RIGHT CLICK ZOOM - R RELOAD - 1 TO 4 OR Q SWAP - TAB SCORES - ESC MENU", VH - 22 * u, 1, Color.White);
        }

        // ---------------------------------------------------------------- HUD

        void DrawHud(Player me, Matrix view, Matrix proj)
        {
            int u = UiScale, cx = VW / 2, cy = VH / 2;
            bool scores = kb.IsKeyDown(Keys.Tab) || demoMode == "score";

            // Name tags.
            foreach (var p in session.Players)
            {
                if (p == me || !p.Alive) continue;
                if (!session.Level.LineOfSight(me.Pos + new Vector3(0, Tuning.Eye, 0), p.RenderPos + new Vector3(0, 1.7f, 0))) continue;
                Vector3 s = GraphicsDevice.Viewport.Project(p.RenderPos + new Vector3(0, 2.45f, 0), proj, view, Matrix.Identity);
                if (s.Z <= 0 || s.Z >= 1) continue;
                Text(p.Name, (int)s.X - TextW(p.Name, 1) / 2, (int)s.Y, 1, PlayerColors[p.Id % 8]);
            }

            if (hurtFlash > 0) Fill(new Rectangle(0, 0, VW, VH), new Color(255, 0, 0) * (hurtFlash * 0.35f));

            if (me.Alive && !session.Ended)
            {
                // Crosshair and hit marker.
                Color xc = weapon == Weapon.Rifle && !loaded ? new Color(255, 90, 90) : Color.White;
                Fill(new Rectangle(cx - u, cy - u, 2 * u, 2 * u), xc);
                if (weapon == Weapon.Rocket)
                {
                    // Four corners of a box: where the rocket goes.
                    Color rc = tubeT > 0 ? new Color(255, 90, 90) : Color.White;
                    int g = 10 * u;
                    foreach (int sx in new[] { -1, 1 })
                        foreach (int sy in new[] { -1, 1 })
                        {
                            Fill(new Rectangle(cx + (sx < 0 ? -g : g - 4 * u), cy + sy * g - (sy < 0 ? 0 : u), 4 * u, u), rc);
                            Fill(new Rectangle(cx + sx * g - (sx < 0 ? 0 : u), cy + (sy < 0 ? -g : g - 4 * u), u, 4 * u), rc);
                        }
                }
                if (weapon == Weapon.Smg)
                {
                    // The ticks sit where the spray can land, so they spread out as you hold the trigger.
                    int gap = 3 * u + (int)(SmgSpreadNow / 0.81f * VH / 2);
                    Color sc = smgReloadT > 0 ? new Color(255, 90, 90) : Color.White;
                    Fill(new Rectangle(cx - gap - 5 * u, cy - u / 2, 5 * u, u), sc); Fill(new Rectangle(cx + gap, cy - u / 2, 5 * u, u), sc);
                    Fill(new Rectangle(cx - u / 2, cy - gap - 5 * u, u, 5 * u), sc); Fill(new Rectangle(cx - u / 2, cy + gap, u, 5 * u), sc);
                }
                if (weapon == Weapon.Rifle)
                {
                    Fill(new Rectangle(cx - 9 * u, cy - u / 2, 5 * u, u), xc); Fill(new Rectangle(cx + 4 * u, cy - u / 2, 5 * u, u), xc);
                    Fill(new Rectangle(cx - u / 2, cy - 9 * u, u, 5 * u), xc); Fill(new Rectangle(cx - u / 2, cy + 4 * u, u, 5 * u), xc);
                }
                if (hitMarker > 0) TextC("X", cy - 7 * u, 2, new Color(255, 80, 80));

                // Health.
                int hx = 12 * u, hy = VH - 26 * u;
                Panel(new Rectangle(hx - 4 * u, hy - 6 * u, 128 * u, 28 * u));
                Text("JUICE", hx, hy - 2 * u, 1, new Color(60, 240, 255));
                Fill(new Rectangle(hx, hy + 8 * u, 120 * u, 8 * u), new Color(0, 0, 0, 160));
                Fill(new Rectangle(hx, hy + 8 * u, 120 * u * me.Health / 100, 8 * u), me.Health > 50 ? new Color(120, 255, 100) : me.Health > 25 ? new Color(255, 210, 0) : new Color(255, 70, 70));
                Text(me.Health.ToString(), hx + 96 * u, hy - 2 * u, 1, Color.White);
                if (me.Armor > 0)
                {
                    // Armor: a yellow bar under the juice, and its number beside the juice's.
                    Fill(new Rectangle(hx, hy + 17 * u, 120 * u * me.Armor / Tuning.MaxArmor, 3 * u), new Color(250, 210, 40));
                    Text("+" + me.Armor, hx + 58 * u, hy - 2 * u, 1, new Color(250, 210, 40));
                }

                // Rocket boots: time left and fuel.
                if (mover.Boots > 0)
                {
                    int by = hy - 38 * u;
                    Panel(new Rectangle(hx - 4 * u, by - 6 * u, 128 * u, 28 * u));
                    Text("ROCKET BOOTS", hx, by - 2 * u, 1, new Color(90, 240, 100));
                    Text((int)Math.Ceiling(mover.Boots) + "S", hx + 120 * u - TextW((int)Math.Ceiling(mover.Boots) + "S", 1), by - 2 * u, 1, mover.Boots < 5 ? new Color(255, 120, 120) : Color.White);
                    Fill(new Rectangle(hx, by + 8 * u, 120 * u, 8 * u), new Color(0, 0, 0, 160));
                    Fill(new Rectangle(hx, by + 8 * u, (int)(120 * u * mover.Fuel / Tuning.BootsFuel), 8 * u), mover.Thrusting ? new Color(255, 150, 30) : new Color(90, 240, 100));
                    Text("FUEL", hx + 2 * u, by + 9 * u, 1, Color.White);
                }

                // Weapon.
                string wname = weapon == Weapon.Rifle ? "1 BOLT-ACTION RIFLE" : weapon == Weapon.Smg ? "3 SUBMACHINE GUN" : weapon == Weapon.Rocket ? "4 ROCKET LAUNCHER" : "2 SHILLELAGH";
                string state = weapon == Weapon.Shillelagh ? "ONE BONK FROM BEHIND"
                    : weapon == Weapon.Rocket ? (tubeT > 0 ? "LOADING..." : rockets + (rockets == 1 ? " ROCKET LEFT" : " ROCKETS LEFT"))
                    : weapon == Weapon.Smg ? (smgReloadT > 0 ? "NEW MAGAZINE..." : smgMag + " / " + smgSpare + (smgSpare == 0 ? "  LAST MAG" : ""))
                    : reloadT > 0 ? "LOADING A ROUND..." : loaded ? "ONE IN THE CHAMBER" : "EMPTY - CLICK OR R TO LOAD";
                int ww = 170 * u, wx = VW - ww - 8 * u;
                Panel(new Rectangle(wx, hy - 6 * u, ww, 28 * u));
                Text(wname, wx + 6 * u, hy - 2 * u, 1, new Color(255, 210, 0));
                string extra = (hasSmg && weapon != Weapon.Smg ? "3 SMG " : "") + (rockets > 0 && weapon != Weapon.Rocket ? "4 RKT" : "");
                extra = extra.Trim();
                if (extra.Length > 0) Text(extra, wx + ww - TextW(extra, 1) - 6 * u, hy - 2 * u, 1, new Color(70, 140, 255));
                if (weapon == Weapon.Rocket)
                    for (int i = 0; i < rockets; i++) Fill(new Rectangle(wx + ww - 6 * u - (i + 1) * 8 * u + 2 * u, hy + 9 * u, 6 * u, 8 * u), new Color(255, 90, 60));
                Text(state, wx + 6 * u, hy + 9 * u, 1, weapon == Weapon.Rifle && !loaded && reloadT <= 0 ? new Color(255, 90, 90) : Color.White);
                if (reloadT > 0) Fill(new Rectangle(wx, hy + 20 * u, (int)(ww * (1 - reloadT / Tuning.ReloadTime)), 2 * u), new Color(255, 210, 0));
                if (weapon == Weapon.Smg)
                {
                    // One pip per round in the magazine.
                    if (smgReloadT > 0) Fill(new Rectangle(wx, hy + 20 * u, (int)(ww * (1 - smgReloadT / Tuning.SmgReload)), 2 * u), new Color(255, 210, 0));
                    else for (int i = 0; i < smgMag; i++) Fill(new Rectangle(wx + ww - 6 * u - (i + 1) * 3 * u + u, hy + 10 * u, 2 * u, 6 * u), new Color(255, 210, 0));
                }

                // Speed and dash.
                string sp = ((int)Math.Round(mover.HorizSpeed * 10)).ToString() + " SPEED";
                TextC(sp, VH - 22 * u, 1, mover.HorizSpeed > Tuning.GroundSpeed * 1.1f ? new Color(60, 240, 255) : Color.White);
                Fill(new Rectangle(cx - 30 * u, VH - 10 * u, 60 * u, 3 * u), new Color(0, 0, 0, 160));
                Fill(new Rectangle(cx - 30 * u, VH - 10 * u, (int)(60 * u * (1 - mover.DashCd / Tuning.DashCooldown)), 3 * u), mover.DashCd <= 0 ? new Color(255, 60, 200) : Color.Gray);
            }
            else if (!me.Alive && !session.Ended)
            {
                TextC("YOU GOT " + deathText, cy - 30 * u, 2, new Color(255, 90, 90));
                TextC("REGROWING...", cy + 4 * u, 2, Color.White);
            }
            if (bannerT > 0 && me.Alive) TextC(bannerText, cy - 60 * u, 2, new Color(120, 255, 140) * Math.Min(1, bannerT));

            // Kill feed.
            for (int i = 0; i < feed.Count; i++)
                Text(feed[i].Text, VW - TextW(feed[i].Text, 1) - 8 * u, 8 * u + i * 11 * u, 1, feed[i].Color * Math.Min(1, feed[i].Life));

            Text("TAB SCORES   ESC MENU" + (session.IsHost ? "   B ADD BOT   N REMOVE BOT" : ""), 8 * u, 8 * u, 1, new Color(255, 255, 255, 170));
            if (session.ShowNotice) Text(session.Notice, 8 * u, 20 * u, 1, new Color(255, 120, 120));

            if (session.Ended) DrawEnded();
            else if (paused && optionsOpen) DrawOptions();
            else if (paused) DrawPause();
            else if (scores) DrawScores(cy - 110 * u, "SCOREBOARD");
        }

        int DrawScores(int y, string title)
        {
            int u = UiScale, w = 300 * u, x = (VW - w) / 2;
            var list = new List<Player>(session.Players);
            list.Sort((a, b) => b.Kills != a.Kills ? b.Kills.CompareTo(a.Kills) : a.Deaths.CompareTo(b.Deaths));
            int h = (46 + list.Count * 13) * u;
            Panel(new Rectangle(x, y, w, h));
            TextC(title, y + 8 * u, 2, new Color(255, 210, 0));
            int ry = y + 30 * u;
            Text("#  NAME", x + 10 * u, ry, 1, new Color(60, 240, 255)); Text("KILLS", x + 190 * u, ry, 1, new Color(60, 240, 255)); Text("DEATHS", x + 240 * u, ry, 1, new Color(60, 240, 255));
            ry += 12 * u;
            for (int i = 0; i < list.Count; i++, ry += 13 * u)
            {
                Player p = list[i];
                if (p.Id == session.LocalId) Fill(new Rectangle(x + 4 * u, ry - 2 * u, w - 8 * u, 12 * u), new Color(255, 60, 200, 90));
                Fill(new Rectangle(x + 28 * u, ry, 4 * u, 7 * u), PlayerColors[p.Id % 8]);
                Text((i + 1).ToString(), x + 10 * u, ry, 1, Color.White);
                Text(p.Name + (p.IsBot ? " (BOT)" : ""), x + 36 * u, ry, 1, Color.White);
                Text(p.Kills.ToString(), x + 190 * u, ry, 1, Color.White); Text(p.Deaths.ToString(), x + 240 * u, ry, 1, Color.White);
            }
            return y + h;
        }

        void DrawPause()
        {
            int u = UiScale, w = 200 * u, x = (VW - w) / 2, h = 22 * u, y = VH / 2 - 100 * u;
            Panel(new Rectangle(x - 16 * u, y - 16 * u, w + 32 * u, (session.IsHost ? 258 : 136) * u));
            TextC("PAUSED-ISH (THE GAME GOES ON)", y - 6 * u, 1, new Color(255, 210, 0)); y += 12 * u;
            if (Button(new Rectangle(x, y, w, h), "BACK TO IT")) pending = () => paused = false; y += 28 * u;
            if (Button(new Rectangle(x, y, w, h), "OPTIONS")) pending = OpenOptions; y += 28 * u;
            if (session.IsHost)
            {
                int bots = ((HostSession)session).Match.BotCount;
                if (Button(new Rectangle(x, y, w / 2 - 2 * u, h), "+ BOT")) pending = session.AddBot;
                if (Button(new Rectangle(x + w / 2 + 2 * u, y, w / 2 - 2 * u, h), "- BOT")) pending = session.RemoveBot;
                y += 26 * u;
                TextC(session.Players.Count + " OF 8 SLOTS USED, " + bots + " BOTS", y, 1, Color.White); y += 14 * u;
                if (Button(new Rectangle(x, y, w, h), "END GAME", new Color(160, 40, 40))) pending = () => { session.EndGame(); paused = false; }; y += 28 * u;
            }
            if (Button(new Rectangle(x, y, w, h), testingMap ? "BACK TO EDITOR" : session.IsHost ? "CLOSE THE GAME" : "LEAVE", new Color(90, 30, 50))) pending = () => LeaveToMenu(); y += 30 * u;
            if (session.IsHost)
            {
                TextC("FRIENDS JOIN WITH YOUR ADDRESS:", y, 1, new Color(60, 240, 255)); y += 11 * u;
                TextC(HostSession.LocalAddresses(), y, 1, Color.White); y += 11 * u;
                TextC("UDP PORT " + Tuning.Port + " (SAME NETWORK)", y, 1, Color.Gray); y += 15 * u;
                var fwd = ((HostSession)session).Forward;
                if (fwd != null)
                {
                    var col = fwd.Current == PortForward.State.Open ? new Color(120, 255, 140) : fwd.Current == PortForward.State.Failed ? new Color(255, 120, 120) : Color.White;
                    TextC(fwd.Line1, y, 1, col); y += 11 * u;
                    if (fwd.Line2 != null) TextC(fwd.Line2, y, 1, Color.White);
                }
            }
        }

        void DrawEnded()
        {
            int u = UiScale, w = 200 * u, x = (VW - w) / 2, h = 22 * u;
            Fill(new Rectangle(0, 0, VW, VH), new Color(0, 0, 0, 120));
            TextC("GAME OVER", 30 * u, 4, PlayerColors[(int)(time * 3) % 8]);
            int y = DrawScores(72 * u, "FINAL SCORES") + 10 * u;
            if (session.IsHost)
            {
                if (Button(new Rectangle(x, y, w, h), "NEW GAME")) pending = session.Restart; y += 28 * u;
                if (Button(new Rectangle(x, y, w, h), "CLOSE THE GAME", new Color(90, 30, 50))) pending = () => LeaveToMenu();
            }
            else
            {
                TextC("WAITING FOR THE HOST TO START A NEW GAME", y, 1, Color.White); y += 14 * u;
                if (Button(new Rectangle(x, y, w, h), "LEAVE", new Color(90, 30, 50))) pending = () => LeaveToMenu();
            }
        }
    }
}
