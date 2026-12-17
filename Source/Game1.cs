using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace PineappleMadhouse
{
    public partial class Game1 : Game
    {
        enum Screen { Menu, Connecting, Playing, Editor }

        struct Particle { public Vector3 Pos, Vel; public float Life, Size, Grav, Grow; public Color Color; }
        struct Tracer { public Vector3 A, B; public float Life; }
        class FeedLine { public string Text; public Color Color; public float Life; }

        static readonly Color[] PlayerColors =
        {
            new Color(255, 80, 80), new Color(80, 160, 255), new Color(90, 220, 110), new Color(255, 170, 40),
            new Color(200, 100, 255), new Color(60, 230, 220), new Color(255, 120, 200), new Color(230, 230, 80),
        };

        readonly GraphicsDeviceManager gdm;
        SpriteBatch sb;
        BasicEffect fx;
        Texture2D atlas, font, sky, white;
        VertexBuffer levelVb; int levelTris;
        readonly Batcher batch = new Batcher();
        Sfx sfx;
        readonly Updater updater = new Updater();
        readonly bool noUpdate, noUpnp;
        Level menuLevel, shownLevel;
        List<MapLibrary.Entry> maps;
        int mapIndex;
        MapData menuMap;

        Screen screen = Screen.Menu;
        Session session;
        bool paused, wasCaptured;
        float time;

        // The local player.
        readonly Mover mover = new Mover();
        float yaw, pitch, reloadT, swingT, kick, hitMarker, hurtFlash, bannerT, walk, zoom;
        int lastSeq = -1;
        Weapon weapon;
        bool loaded = true;
        // The SMG, once picked up: rounds in the magazine and spare, time to the next shot, reload, and how far the spray has opened up.
        bool hasSmg;
        int smgMag, smgSpare;
        float smgCd, smgReloadT, bloom, muzzleFlash, rocketSnd;
        // The rocket launcher, once picked up: rockets left and the wait until the tube is loaded again.
        int rockets;
        float tubeT;
        string deathText = "", bannerText = "";

        readonly List<Particle> particles = new List<Particle>();
        readonly List<Tracer> tracers = new List<Tracer>();
        readonly List<FeedLine> feed = new List<FeedLine>();
        readonly Random rng = new Random();

        KeyboardState kb, pkb;
        MouseState ms, pms;
        bool uiClick;
        Action pending;
        string nameText = "PLAYER", addrText = "127.0.0.1", menuError = "";
        int focus;

        // --demo <png> [game|top|score|pause|menu|editor|smg|pickup|boots|rocket|drops|blast|launcher|armor|barrels|kaboom] [frames]: renders a frame to a file and exits. Used for testing.
        readonly string demoPath, demoMode = "game", demoMapFile;
        readonly float[] demoCam;
        readonly int demoFrames = 240;
        int frame;
        RenderTarget2D demoTarget;

        public Game1(string[] args)
        {
            gdm = new GraphicsDeviceManager(this) { PreferredBackBufferWidth = 1280, PreferredBackBufferHeight = 720, SynchronizeWithVerticalRetrace = true };
            gdm.GraphicsProfile = GraphicsProfile.HiDef;
            Window.AllowUserResizing = true;
            Window.Title = "Pineapple Madhouse";
            IsFixedTimeStep = false;
            int d = Array.IndexOf(args, "--demo");
            if (d >= 0 && d + 1 < args.Length)
            {
                demoPath = args[d + 1];
                if (d + 2 < args.Length) demoMode = args[d + 2];
                if (d + 3 < args.Length) int.TryParse(args[d + 3], out demoFrames);
                IsFixedTimeStep = true;
                // Screenshot helpers: --map <file.json> plays on another map, --cam x,y,z,yaw,pitch fixes the camera.
                int mi = Array.IndexOf(args, "--map");
                if (mi >= 0 && mi + 1 < args.Length) demoMapFile = args[mi + 1];
                int ci = Array.IndexOf(args, "--cam");
                if (ci >= 0 && ci + 1 < args.Length)
                {
                    var c = args[ci + 1].Split(',');
                    var v = new float[5];
                    for (int i = 0; i < 5 && i < c.Length; i++) float.TryParse(c[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]);
                    demoCam = v;
                }
            }
            noUpdate = demoPath != null || Array.IndexOf(args, "--no-update") >= 0;
            settings = demoPath != null ? new Settings() : Settings.Load();
            nameText = settings.Name ?? NetX.CleanName(Environment.UserName);
            addrText = settings.Address;
            noUpnp = Array.IndexOf(args, "--no-upnp") >= 0;
        }

        protected override void LoadContent()
        {
            sb = new SpriteBatch(GraphicsDevice);
            atlas = Art.BuildAtlas(GraphicsDevice);
            font = Art.BuildFont(GraphicsDevice);
            sky = Art.BuildSky(GraphicsDevice);
            white = new Texture2D(GraphicsDevice, 1, 1); white.SetData(new[] { Color.White });
            fx = new BasicEffect(GraphicsDevice) { TextureEnabled = true, VertexColorEnabled = true, LightingEnabled = false, Texture = atlas };
            sfx = new Sfx { Settings = settings };
            maps = MapLibrary.List();
            menuMap = demoMapFile != null ? MapData.FromJson(System.IO.File.ReadAllText(demoMapFile)) : MapData.Madhouse();
            menuLevel = new Level(menuMap);
            ShowLevel(menuLevel);
            Window.TextInput += OnTextInput;
            if (!noUpdate) updater.Start();
            if (demoMode == "editor") OpenEditor(menuMap.Clone());
            else if (demoPath != null && demoMode != "menu")
            {
                StartHost(false);
                if (demoMode == "rocket" || demoMode == "armor") session.AddBot();
                else if (demoMode == "drops")
                {
                    // Screenshot: what a player who died holding both pickups leaves behind.
                    var m = ((HostSession)session).Match;
                    m.Drops.Add(new Drop { Kind = Tuning.PickupSmg, Pos = new Vector3(-1.6f, 0, -1.2f), Ammo = 41 });
                    m.Drops.Add(new Drop { Kind = Tuning.PickupBoots, Pos = new Vector3(0.9f, 0, -2.4f), TimeLeft = 18 });
                }
                else if (demoMode != "pickup" && demoMode != "boots" && demoMode != "smg" && demoMode != "drops" && demoMode != "blast" && demoMode != "launcher" && demoMode != "barrels" && demoMode != "kaboom") for (int i = 0; i < 7; i++) session.AddBot();
            }
        }

        /// <summary>Makes this the level that gets drawn, rebuilding its mesh.</summary>
        void ShowLevel(Level lvl)
        {
            shownLevel = lvl;
            levelVb?.Dispose();
            foreach (var b in lvl.Boxes) batch.Box(Matrix.Identity, b.Min, b.Max, b.Tile, b.Tint, 2f);
            foreach (var r in lvl.Ramps) batch.Ramp(r, 2f);
            levelVb = batch.ToBuffer(GraphicsDevice, out levelTris);
        }

        void OnTextInput(object sender, TextInputEventArgs e)
        {
            if (screen == Screen.Editor) { EditorTextInput(e.Character); return; }
            if (screen != Screen.Menu) return;
            ref string s = ref nameText;
            if (focus == 1) s = ref addrText;
            if (e.Character == '\b') { if (s.Length > 0) s = s.Substring(0, s.Length - 1); }
            else if (e.Character == '\t') focus = 1 - focus;
            else if (e.Character >= 32 && e.Character < 127 && s.Length < (focus == 0 ? 14 : 40)) s += char.ToUpperInvariant(e.Character);
        }

        // ---------------------------------------------------------------- sessions

        void StartHost(bool networked = true)
        {
            SaveSettings();
            session = new HostSession(nameText, Tuning.Port, networked, map: menuMap, upnp: networked && !noUpnp && demoPath == null);
            EnterGame();
        }

        void StartJoin()
        {
            SaveSettings();
            session = new ClientSession(nameText, addrText, Tuning.Port);
            screen = Screen.Connecting; menuError = "";
        }

        void EnterGame()
        {
            screen = Screen.Playing; paused = false; lastSeq = -1; menuError = "";
            ShowLevel(session.Level);
            particles.Clear(); tracers.Clear(); feed.Clear(); deathText = ""; bannerT = 0;
        }

        void LeaveToMenu(string message = "")
        {
            if (optionsOpen) CloseOptions();
            session?.Close(); session = null;
            if (testingMap) { BackToEditor(); return; }
            ShowLevel(menuLevel);
            screen = Screen.Menu; menuError = message ?? ""; IsMouseVisible = true; wasCaptured = false;
        }

        void PickMenuMap(int delta)
        {
            maps = MapLibrary.List();
            mapIndex = ((mapIndex + delta) % maps.Count + maps.Count) % maps.Count;
            try { menuMap = MapLibrary.Load(maps[mapIndex]); }
            catch (Exception) { menuError = "COULD NOT READ " + maps[mapIndex].Name; menuMap = MapData.Madhouse(); mapIndex = 0; }
            menuLevel = new Level(menuMap);
            ShowLevel(menuLevel);
        }

        // ---------------------------------------------------------------- update

        bool Pressed(Keys k) => kb.IsKeyDown(k) && !pkb.IsKeyDown(k);

        protected override void Update(GameTime gameTime)
        {
            float dt = Math.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
            time += dt;
            kb = Keyboard.GetState(); ms = Mouse.GetState();
            if (IsActive && ms.LeftButton == ButtonState.Pressed && pms.LeftButton == ButtonState.Released) uiClick = true;
            var act = pending; pending = null; act?.Invoke();

            if (Pressed(Keys.F11)) { gdm.HardwareModeSwitch = false; gdm.ToggleFullScreen(); }

            switch (screen)
            {
                case Screen.Menu:
                    IsMouseVisible = true;
                    if (optionsOpen && Pressed(Keys.Escape)) CloseOptions();
                    // Only restart into an update from the menu, never out from under a game.
                    if (updater.ReadyToRestart) updater.ApplyAndRestart();
                    break;
                case Screen.Connecting:
                    IsMouseVisible = true;
                    session.Update(dt);
                    if (session.Error != null) LeaveToMenu(session.Error);
                    else if (((ClientSession)session).Ready) EnterGame();
                    else if (Pressed(Keys.Escape)) LeaveToMenu();
                    break;
                case Screen.Playing:
                    UpdatePlaying(dt);
                    if (testingMap && screen == Screen.Playing && Pressed(Keys.F5)) LeaveToMenu();
                    break;
                case Screen.Editor:
                    UpdateEditor(dt);
                    break;
            }
            UpdateEffects(dt);
            pkb = kb; pms = ms;
            base.Update(gameTime);
        }

        void UpdatePlaying(float dt)
        {
            session.Update(dt);
            if (demoMode == "kaboom" && frame == demoFrames - 14)
            {
                // Screenshot: set off the nearer barrel of a pair, and catch the second one going up from the first.
                var m = ((HostSession)session).Match;
                for (int i = 0; i < session.Level.Barrels.Count; i++)
                    if (Vector3.Distance(session.Level.Barrels[i].Pos, new Vector3(9.45f, 0, 16.45f)) < 0.1f) m.HitBarrel(i, 1000, session.Local);
            }
            if (demoMode == "armor" && session.Players.Count > 1)
            {
                // Screenshot: the armor pickup on a walkway, and a bot wearing some next to it.
                Player b = session.Players[1];
                b.Armor = 100; b.Alive = true; b.Weapon = Weapon.Rifle;
                b.Pos = b.RenderPos = new Vector3(22.2f, 3, -2.3f); b.Yaw = b.RenderYaw = -2.2f; b.Pitch = 0;
            }
            if (demoMode == "rocket" && session.Players.Count > 1)
            {
                // Screenshot: a bot hovering on its rocket boots, seen from the side.
                Player b = session.Players[1];
                b.BootsLeft = 30; b.Boots = b.Thrust = true; b.Alive = true; b.Weapon = Weapon.Smg;
                b.Pos = b.RenderPos = new Vector3(10, 1.4f, -1); b.Yaw = b.RenderYaw = MathHelper.PiOver2; b.Pitch = 0;
            }
            if (session.Error != null) { LeaveToMenu(session.Error); return; }
            if (Pressed(Keys.Escape) && !session.Ended) { if (optionsOpen) CloseOptions(); else paused = !paused; }

            bool captured = !paused && !session.Ended && IsActive && demoPath == null;
            IsMouseVisible = !captured;
            Player me = session.Local;
            if (me == null) return;

            if (me.SpawnSeq != lastSeq)
            {
                lastSeq = me.SpawnSeq;
                mover.Reset(me.Pos); yaw = me.Yaw; pitch = 0;
                weapon = Weapon.Rifle; loaded = true; reloadT = 0; swingT = 0; kick = 0;
                hasSmg = false; smgMag = smgSpare = 0; smgReloadT = 0; bloom = 0; rockets = 0; tubeT = 0;
                if (demoMode == "blast")
                {
                    // Screenshot: the launcher in hand, a moment after a rocket hits the floor down the tunnel.
                    rockets = 2; weapon = Weapon.Rocket; me.RocketAmmo = 2;
                    me.Pos = new Vector3(0, 0, 7); mover.Reset(me.Pos); yaw = 0; pitch = -0.14f;
                }
                if (demoMode == "smg")
                {
                    // Screenshot of the SMG in hand, looking at the pickup in the middle.
                    hasSmg = true; smgMag = 23; smgSpare = 60; weapon = Weapon.Smg;
                    me.Pos = new Vector3(0, 0, 7); mover.Reset(me.Pos); yaw = 0; pitch = -0.08f;
                }
            }

            var inp = new MoveInput { Yaw = yaw, SpeedMul = weapon == Weapon.Shillelagh ? 1.1f : 1f };
            zoom = MathHelper.Lerp(zoom, captured && me.Alive && weapon == Weapon.Rifle && ms.RightButton == ButtonState.Pressed ? 1 : 0, 1 - (float)Math.Exp(-dt * 18));
            if (captured)
            {
                int cx = GraphicsDevice.Viewport.Width / 2, cy = GraphicsDevice.Viewport.Height / 2;
                if (wasCaptured)
                {
                    float sens = 0.0022f * (1 - zoom * 0.6f);
                    yaw = MathHelper.WrapAngle(yaw - (ms.X - cx) * sens);
                    pitch = MathHelper.Clamp(pitch - (ms.Y - cy) * sens, -1.5f, 1.5f);
                }
                Mouse.SetPosition(cx, cy);
                if (me.Alive)
                {
                    inp.Yaw = yaw;
                    inp.Fwd = (kb.IsKeyDown(Keys.W) ? 1 : 0) - (kb.IsKeyDown(Keys.S) ? 1 : 0);
                    inp.Right = (kb.IsKeyDown(Keys.D) ? 1 : 0) - (kb.IsKeyDown(Keys.A) ? 1 : 0);
                    inp.Jump = kb.IsKeyDown(Keys.Space); inp.JumpPressed = Pressed(Keys.Space);
                    inp.Dash = Pressed(Keys.LeftShift); inp.DashHeld = kb.IsKeyDown(Keys.LeftShift);
                    UpdateWeapons(me, dt);
                }
            }
            wasCaptured = captured;

            if (me.Alive && !session.Ended)
            {
                mover.Step(session.Level, inp, dt);
                if (mover.JustPadded) sfx.Play(sfx.Pad);
                else if (mover.JustJumped) sfx.Play(sfx.Jump, 0.6f);
                if (mover.JustDashed) sfx.Play(sfx.Dash, 0.8f);
                if (mover.Grounded) walk += mover.HorizSpeed * dt * 1.6f;
                me.Pos = mover.Pos; me.Yaw = yaw; me.Pitch = pitch; me.Weapon = weapon;
            }
            if (demoMode == "blast" && frame == demoFrames - 34 && rockets > 0) { pitch = -0.17f; FireRocket(me); pitch = -0.1f; }
            me.Thrust = me.Alive && !session.Ended && mover.Thrusting;
            if (me.Thrust)
            {
                EmitExhaust(mover.Pos, yaw, dt, true);
                rocketSnd -= dt;
                if (rocketSnd <= 0) { rocketSnd = 0.16f; sfx.Play(sfx.Rocket, 0.55f, ((float)rng.NextDouble() - 0.5f) * 0.1f); }
            }
            else rocketSnd = 0;
            me.RenderPos = me.Pos; me.RenderYaw = me.Yaw;

            if (session.IsHost && !session.Ended)
            {
                if (Pressed(Keys.B)) session.AddBot();
                if (Pressed(Keys.N)) session.RemoveBot();
            }

            while (session.Events.Count > 0) HandleEvent(session.Events.Dequeue(), me);
            RocketTrails(dt);

            foreach (var p in session.Players)
            {
                if (p == me) continue;
                Vector3 before = p.RenderPos;
                if (Vector3.Distance(p.RenderPos, p.Pos) > 6f) p.RenderPos = p.Pos;
                else p.RenderPos = Vector3.Lerp(p.RenderPos, p.Pos, 1 - (float)Math.Exp(-dt * 20));
                Vector3 moved = p.RenderPos - before; moved.Y = 0;
                p.WalkPhase += moved.Length() * 1.6f;
                p.RenderYaw += MathHelper.WrapAngle(p.Yaw - p.RenderYaw) * (1 - (float)Math.Exp(-dt * 20));
                p.SwingAnim = Math.Max(0, p.SwingAnim - dt);
                if (p.Thrust && p.Alive && p.Boots)
                {
                    EmitExhaust(p.RenderPos, p.RenderYaw, dt, false);
                    p.ThrustSnd -= dt;
                    if (p.ThrustSnd <= 0) { p.ThrustSnd = 0.2f; sfx.Play(sfx.Rocket, MathHelper.Clamp(1.2f - Vector3.Distance(p.RenderPos, me.Pos) / 45f, 0.05f, 1f) * 0.4f); }
                }
            }
        }

        void UpdateWeapons(Player me, float dt)
        {
            Weapon want = weapon;
            if (Pressed(Keys.D1)) want = Weapon.Rifle;
            if (Pressed(Keys.D2)) want = Weapon.Shillelagh;
            if (Pressed(Keys.D3) && hasSmg) want = Weapon.Smg;
            if (Pressed(Keys.D4) && rockets > 0) want = Weapon.Rocket;
            int wheel = ms.ScrollWheelValue - pms.ScrollWheelValue;
            if (Pressed(Keys.Q) || wheel != 0) want = NextWeapon(weapon, wheel < 0 ? -1 : 1);
            if (want != weapon) { weapon = want; reloadT = 0; smgReloadT = 0; sfx.Play(sfx.Click); }

            bool click = ms.LeftButton == ButtonState.Pressed && pms.LeftButton == ButtonState.Released;
            swingT = Math.Max(0, swingT - dt);
            bloom = Math.Max(0, bloom - dt * 0.3f);
            smgCd -= dt;
            tubeT = Math.Max(0, tubeT - dt);
            if (weapon == Weapon.Rocket) { if (click && tubeT <= 0 && rockets > 0) FireRocket(me); }
            else if (weapon == Weapon.Smg) UpdateSmg(me, dt);
            else if (weapon == Weapon.Rifle)
            {
                if (reloadT > 0) { reloadT -= dt; if (reloadT <= 0) loaded = true; }
                else if (click && loaded) FireRifle(me);
                else if (!loaded && (click || Pressed(Keys.R))) { reloadT = Tuning.ReloadTime; sfx.Play(sfx.Reload); }
            }
            else if (ms.LeftButton == ButtonState.Pressed && swingT <= 0)
            {
                swingT = Tuning.SwingTime;
                Vector3 eye = mover.Pos + new Vector3(0, Tuning.Eye, 0), dir = Tuning.Look(yaw, pitch);
                Player victim = null; float best = Tuning.MeleeRange;
                foreach (var p in session.Players)
                {
                    if (p == me || !p.Alive) continue;
                    Vector3 to = p.RenderPos + new Vector3(0, 1.1f, 0) - eye; float d = to.Length();
                    if (d < best && (d < 0.6f || Vector3.Dot(to / d, dir) > 0.5f) && session.Level.LineOfSight(eye, p.RenderPos + new Vector3(0, 1.1f, 0))) { best = d; victim = p; }
                }
                session.Swing(victim?.Id ?? -1);
                sfx.Play(sfx.Swing);
            }
        }

        /// <summary>The next weapon along: rifle, shillelagh, then the SMG if you have one.</summary>
        Weapon NextWeapon(Weapon w, int step)
        {
            var have = new List<Weapon> { Weapon.Rifle, Weapon.Shillelagh };
            if (hasSmg) have.Add(Weapon.Smg);
            if (rockets > 0) have.Add(Weapon.Rocket);
            int i = Math.Max(0, have.IndexOf(w));
            return have[((i + step) % have.Count + have.Count) % have.Count];
        }

        void FireRocket(Player me)
        {
            Vector3 eye = mover.Pos + new Vector3(0, Tuning.Eye, 0), dir = Tuning.Look(yaw, pitch);
            // The host flies the rocket; we only say where from and which way.
            session.Fire(eye, eye + dir, -1, HitZone.None, Weapon.Rocket);
            rockets--; tubeT = Tuning.RocketInterval; kick = 1;
            sfx.Play(sfx.Launch);
            // Backblast: a puff of smoke behind you, out of your view.
            Vector3 back = eye - dir * 1.4f + Tuning.Right(yaw) * 0.3f;
            for (int i = 0; i < 8; i++)
                particles.Add(new Particle { Pos = back, Vel = -dir * (2 + (float)rng.NextDouble() * 3) + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 2,
                    Life = 0.5f + (float)rng.NextDouble() * 0.4f, Size = 0.05f, Grav = -1, Grow = 0.15f, Color = new Color(190, 190, 190, 200) });
            if (rockets == 0) { weapon = Weapon.Rifle; reloadT = 0; bannerText = "OUT OF ROCKETS"; bannerT = 1.5f; }
        }

        /// <summary>A fiery smoke trail behind every rocket in flight.</summary>
        void RocketTrails(float dt)
        {
            Vector3 eye = mover.Pos + new Vector3(0, Tuning.Eye, 0);
            foreach (var r in session.Rockets)
            {
                float sp = r.Vel.Length(); if (sp < 0.1f) continue;
                Vector3 back = r.Pos - r.Vel / sp * 0.35f;
                // No smoke right in your face as your own rocket leaves the tube.
                if (Vector3.Distance(back, eye) < 3f) continue;
                particles.Add(new Particle { Pos = back, Vel = -r.Vel * 0.1f + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.6f,
                    Life = 0.07f + (float)rng.NextDouble() * 0.06f, Size = 0.06f, Grav = 0, Color = rng.Next(2) == 0 ? new Color(255, 200, 60) : new Color(255, 110, 20) });
                if (rng.NextDouble() < dt * 60)
                {
                    int g = 150 + rng.Next(60);
                    particles.Add(new Particle { Pos = back, Vel = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.5f, (float)rng.NextDouble() - 0.5f) * 0.6f,
                        Life = 0.9f + (float)rng.NextDouble() * 0.6f, Size = 0.06f, Grav = -0.6f, Grow = 0.12f, Color = new Color(g, g, g, 190) });
                }
            }
        }

        void UpdateSmg(Player me, float dt)
        {
            bool held = ms.LeftButton == ButtonState.Pressed;
            if (!held && smgCd < 0) smgCd = 0;
            if (smgReloadT > 0)
            {
                smgReloadT -= dt;
                if (smgReloadT <= 0) { int n = Math.Min(Tuning.SmgMag - smgMag, smgSpare); smgMag += n; smgSpare -= n; smgCd = 0; }
                return;
            }
            // Fully automatic: holding the button keeps it going.
            for (int i = 0; i < 3 && held && smgMag > 0 && smgCd <= 0; i++) { FireSmg(me); smgCd += Tuning.SmgInterval; }
            if (smgMag == 0 && smgSpare == 0)
            {
                // Out of ammo: the SMG goes, and the rifle comes back out.
                hasSmg = false; weapon = Weapon.Rifle; reloadT = 0;
                bannerText = "SMG EMPTY - TOSSED IT"; bannerT = 1.5f; sfx.Play(sfx.Click);
            }
            else if (smgSpare > 0 && (smgMag == 0 || (Pressed(Keys.R) && smgMag < Tuning.SmgMag)))
            {
                smgReloadT = Tuning.SmgReload; sfx.Play(sfx.SmgReload);
            }
        }

        /// <summary>How wide the SMG sprays right now, in radians: wider the longer you hold it, and in the air.</summary>
        float SmgSpreadNow => (Tuning.SmgSpread + bloom) * (mover.Grounded ? 1 : 1.4f);

        void FireSmg(Player me)
        {
            Vector3 eye = mover.Pos + new Vector3(0, Tuning.Eye, 0), look = Tuning.Look(yaw, pitch);
            Vector3 right = Tuning.Right(yaw), up = Vector3.Cross(right, look);
            float a = (float)(rng.NextDouble() * MathHelper.TwoPi), r = SmgSpreadNow * (float)Math.Sqrt(rng.NextDouble());
            Vector3 dir = Vector3.Normalize(look + right * (r * (float)Math.Cos(a)) + up * (r * (float)Math.Sin(a)));
            Player victim = Hitbox.Trace(session.Level, session.Players, me.Id, eye, dir, true, out HitZone zone, out Vector3 end);
            session.Fire(eye, end, victim?.Id ?? -1, zone, Weapon.Smg);
            smgMag--;
            bloom = Math.Min(Tuning.SmgMaxSpread - Tuning.SmgSpread, bloom + Tuning.SmgBloom);
            // A little climb and shake, so a long burst walks off the target unless you pull it down.
            pitch = MathHelper.Clamp(pitch + 0.005f, -1.5f, 1.5f);
            yaw = MathHelper.WrapAngle(yaw + ((float)rng.NextDouble() - 0.5f) * 0.006f);
            kick = Math.Min(0.6f, kick + 0.3f); muzzleFlash = 0.05f;
            sfx.Play(sfx.SmgShot, 0.8f, ((float)rng.NextDouble() - 0.5f) * 0.15f);
            Vector3 muzzle = eye + look * 0.6f + right * 0.17f - Vector3.Up * 0.14f;
            tracers.Add(new Tracer { A = muzzle, B = end, Life = 0.1f });
            if (victim == null) Burst(end, 2, new Color(255, 230, 150), 2.5f);
        }

        void FireRifle(Player me)
        {
            Vector3 eye = mover.Pos + new Vector3(0, Tuning.Eye, 0), dir = Tuning.Look(yaw, pitch);
            Player victim = Hitbox.Trace(session.Level, session.Players, me.Id, eye, dir, true, out HitZone zone, out Vector3 end);
            session.Fire(eye, end, victim?.Id ?? -1, zone);
            loaded = false; kick = 1;
            sfx.Play(sfx.Shot);
            Vector3 muzzle = eye + dir * 0.7f + Tuning.Right(yaw) * 0.2f - Vector3.Up * 0.15f;
            tracers.Add(new Tracer { A = muzzle, B = end, Life = 0.25f });
            if (victim == null) Burst(end, 6, new Color(255, 230, 150), 3f);
        }

        void HandleEvent(GameEvent e, Player me)
        {
            Vector3 ear = me.Pos;
            float Vol(Vector3 at) => MathHelper.Clamp(1.2f - Vector3.Distance(at, ear) / 45f, 0.08f, 1f);
            Player a = session.Find(e.A), b = session.Find(e.B);
            switch (e.Type)
            {
                case EvType.Shot:
                    if (e.A == me.Id) break;
                    if (e.Kind == (byte)Weapon.Rocket) { sfx.Play(sfx.Launch, Vol(e.P1) * 0.8f); break; }
                    if (e.Kind == (byte)Weapon.Smg)
                    {
                        tracers.Add(new Tracer { A = e.P1 - Vector3.Up * 0.15f, B = e.P2, Life = 0.1f });
                        Burst(e.P2, 2, new Color(255, 230, 150), 2.5f);
                        sfx.Play(sfx.SmgShot, Vol(e.P1) * 0.6f, -0.05f);
                        break;
                    }
                    tracers.Add(new Tracer { A = e.P1 - Vector3.Up * 0.15f, B = e.P2, Life = 0.25f });
                    Burst(e.P2, 4, new Color(255, 230, 150), 3f);
                    sfx.Play(sfx.Shot, Vol(e.P1) * 0.8f, -0.1f);
                    break;
                case EvType.Explode:
                {
                    // Fireball, sparks and a cloud of smoke, then the shove for anyone close (yourself included).
                    for (int i = 0; i < 46; i++)
                    {
                        var v = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.3f, (float)rng.NextDouble() - 0.5f) * 14;
                        Color c = rng.Next(3) == 0 ? new Color(255, 245, 160) : rng.Next(2) == 0 ? new Color(255, 150, 30) : new Color(255, 70, 20);
                        particles.Add(new Particle { Pos = e.P1, Vel = v, Life = 0.2f + (float)rng.NextDouble() * 0.35f, Size = 0.12f + (float)rng.NextDouble() * 0.14f, Grav = 4, Grow = 0.2f, Color = c });
                    }
                    for (int i = 0; i < 18; i++)
                    {
                        int g = 90 + rng.Next(80);
                        var v = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.8f, (float)rng.NextDouble() - 0.5f) * 5;
                        particles.Add(new Particle { Pos = e.P1, Vel = v, Life = 1.0f + (float)rng.NextDouble() * 0.8f, Size = 0.12f, Grav = -0.8f, Grow = 0.3f, Color = new Color(g, g, g, 210) });
                    }
                    float dist = Vector3.Distance(e.P1, ear);
                    sfx.Play(sfx.Boom, Vol(e.P1));
                    kick = Math.Max(kick, MathHelper.Clamp(1 - dist / 12f, 0, 1));
                    if (me.Alive && !session.Ended)
                    {
                        Vector3 push = Tuning.BlastKick(e.P1, mover.Pos);
                        if (push.LengthSquared() > 0) { mover.Vel += push; if (push.Y > 1) mover.Grounded = false; }
                    }
                    break;
                }
                case EvType.Pickup:
                {
                    bool bootsUp = e.Kind == Tuning.PickupBoots;
                    for (int i = 0; i < 24; i++) Burst(e.P1 + new Vector3(0, 1f, 0), 1, bootsUp ? new Color(80, 230, 90) : e.Kind == Tuning.PickupArmor ? new Color(255, 215, 40) : new Color(70, 140, 255), 4f);
                    if (e.A == me.Id && e.Kind == Tuning.PickupArmor)
                    {
                        bannerText = "BODY ARMOR! +100"; bannerT = 2;
                        sfx.Play(sfx.Pickup, 1, -0.4f);
                    }
                    else if (e.A == me.Id && e.Kind == Tuning.PickupRocket)
                    {
                        int got = e.P2.X > 0 ? (int)e.P2.X : Tuning.Rockets;
                        bool fresh = rockets == 0;
                        rockets = Math.Min(Tuning.Rockets, rockets + got);
                        if (fresh) { weapon = Weapon.Rocket; reloadT = 0; tubeT = 0; bannerText = "ROCKET LAUNCHER! " + rockets + (rockets == 1 ? " ROCKET" : " ROCKETS") + ", DIRECT HITS KILL"; }
                        else bannerText = "ROCKETS: " + rockets;
                        bannerT = 2;
                        sfx.Play(sfx.Pickup, 1, -0.2f);
                    }
                    else if (e.A == me.Id && bootsUp)
                    {
                        mover.GiveBoots(e.P2.Y > 0 ? e.P2.Y : Tuning.BootsTime);
                        bannerText = "ROCKET BOOTS! HOLD SHIFT TO BOOST, HOLD SPACE IN THE AIR TO FLY"; bannerT = 2.5f;
                        sfx.Play(sfx.Pickup, 1, 0.3f);
                    }
                    else if (e.A == me.Id)
                    {
                        // The host says how many rounds came with it: a full load from the floor, or what was left in a dropped one.
                        int got = e.P2.X > 0 ? (int)e.P2.X : Tuning.SmgMag + Tuning.SmgSpare;
                        if (hasSmg)
                        {
                            int total = Math.Min(Tuning.SmgMag + Tuning.SmgSpare, smgMag + smgSpare + got);
                            smgSpare = total - smgMag;
                            bannerText = "+" + got + " SMG ROUNDS"; bannerT = 1.5f;
                        }
                        else
                        {
                            hasSmg = true; smgMag = Math.Min(Tuning.SmgMag, got); smgSpare = got - smgMag; smgReloadT = 0; bloom = 0;
                            weapon = Weapon.Smg; reloadT = 0;
                            bannerText = "SUBMACHINE GUN! HOLD CLICK TO SPRAY"; bannerT = 2;
                        }
                        sfx.Play(sfx.Pickup);
                    }
                    else sfx.Play(sfx.Pickup, Vol(e.P1) * 0.5f);
                    break;
                }
                case EvType.Swing:
                    if (a != null) a.SwingAnim = 0.3f;
                    if (e.A != me.Id && a != null) sfx.Play(sfx.Swing, Vol(a.Pos));
                    break;
                case EvType.Hurt:
                    Burst(e.P1 + new Vector3(0, 1.2f, 0), 8, new Color(255, 210, 40), 4f);
                    if (e.A == me.Id) { hurtFlash = 1; sfx.Play(sfx.Hurt); }
                    if (e.B == me.Id) { hitMarker = 0.25f; sfx.Play(sfx.Hit); }
                    break;
                case EvType.Kill:
                {
                    var kind = (KillKind)e.Kind;
                    string verb = kind == KillKind.Headshot ? "DOMED" : kind == KillKind.Rifle ? "PERFORATED" : kind == KillKind.Smg ? "SPRAYED" : kind == KillKind.Rocket ? "ROCKETED" : kind == KillKind.Splash ? "BLASTED" : kind == KillKind.Barrel ? "BARRELED" : kind == KillKind.Backstab ? "BACK-BONKED" : "BONKED";
                    string an = a?.Name ?? "SOMEONE", bn = b?.Name ?? "SOMEONE";
                    feed.Insert(0, new FeedLine { Text = an + " " + verb + " " + bn, Color = e.A == me.Id ? new Color(120, 255, 140) : e.B == me.Id ? new Color(255, 120, 120) : Color.White, Life = 6 });
                    if (feed.Count > 6) feed.RemoveAt(6);
                    for (int i = 0; i < 40; i++) Burst(e.P1 + new Vector3(0, 1.2f, 0), 1, PlayerColors[rng.Next(8)], 7f);
                    if (kind == KillKind.Bonk || kind == KillKind.Backstab) sfx.Play(sfx.Bonk, Vol(e.P1));
                    if (e.B == me.Id) { deathText = verb + " BY " + an; sfx.Play(sfx.Death); }
                    else if (e.A == me.Id) { bannerText = "YOU " + verb + " " + bn + "!"; bannerT = 2; sfx.Play(sfx.Kill); }
                    break;
                }
            }
        }

        /// <summary>Flames and smoke blasting out of the back of a pair of rocket boots.</summary>
        void EmitExhaust(Vector3 feet, float yawAt, float dt, bool own)
        {
            Matrix root = Matrix.CreateRotationY(yawAt) * Matrix.CreateTranslation(feet);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 nozzle = Vector3.Transform(new Vector3(side * 0.335f, 0.06f, 0.15f), root);
                Vector3 back = Vector3.TransformNormal(new Vector3(0, -0.45f, 1), root);
                // Your own flames are kept a little smaller so they don't fill the screen when you look down.
                int flames = own ? 1 : 2;
                for (int i = 0; i < flames; i++)
                {
                    Vector3 v = back * (3 + (float)rng.NextDouble() * 3) + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 1.2f;
                    Color c = rng.Next(3) == 0 ? new Color(255, 245, 170) : rng.Next(2) == 0 ? new Color(255, 160, 30) : new Color(255, 80, 20);
                    particles.Add(new Particle { Pos = nozzle, Vel = v, Life = 0.08f + (float)rng.NextDouble() * 0.12f, Size = 0.05f + (float)rng.NextDouble() * 0.05f, Grav = -2, Color = c });
                }
                if (rng.NextDouble() < dt * 45)
                {
                    Vector3 v = back * (1.5f + (float)rng.NextDouble() * 1.5f) + new Vector3((float)rng.NextDouble() - 0.5f, 0, (float)rng.NextDouble() - 0.5f) * 0.8f;
                    int g = 110 + rng.Next(70);
                    particles.Add(new Particle { Pos = nozzle + back * 0.25f, Vel = v, Life = 0.7f + (float)rng.NextDouble() * 0.6f, Size = 0.05f, Grav = -1.2f, Grow = 0.1f, Color = new Color(g, g, g, 200) });
                }
            }
        }

        void Burst(Vector3 at, int count, Color color, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var v = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.9f, (float)rng.NextDouble() - 0.5f) * speed * 2;
                particles.Add(new Particle { Pos = at, Vel = v, Life = 0.5f + (float)rng.NextDouble() * 0.7f, Size = 0.04f + (float)rng.NextDouble() * 0.05f, Grav = 12, Color = color });
            }
        }

        void UpdateEffects(float dt)
        {
            kick = Math.Max(0, kick - dt * 5); muzzleFlash = Math.Max(0, muzzleFlash - dt); hitMarker = Math.Max(0, hitMarker - dt); hurtFlash = Math.Max(0, hurtFlash - dt * 2); bannerT = Math.Max(0, bannerT - dt);
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i]; p.Life -= dt; p.Vel.Y -= p.Grav * dt; p.Pos += p.Vel * dt; p.Size += p.Grow * dt;
                if (p.Grow > 0) p.Vel *= 1 - Math.Min(1, dt * 3);
                if (p.Pos.Y < 0.03f && p.Vel.Y < 0) { p.Pos.Y = 0.03f; p.Vel = new Vector3(p.Vel.X * 0.5f, -p.Vel.Y * 0.4f, p.Vel.Z * 0.5f); }
                if (p.Life <= 0) particles.RemoveAt(i); else particles[i] = p;
            }
            for (int i = tracers.Count - 1; i >= 0; i--) { var t = tracers[i]; t.Life -= dt; if (t.Life <= 0) tracers.RemoveAt(i); else tracers[i] = t; }
            for (int i = feed.Count - 1; i >= 0; i--) { feed[i].Life -= dt; if (feed[i].Life <= 0) feed.RemoveAt(i); }
        }
    }
}
