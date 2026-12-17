using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace PineappleMadhouse
{
    public enum Weapon : byte { Rifle, Shillelagh, Smg, Rocket }
    public enum HitZone : byte { None, Head, Chest, Limb }
    public enum KillKind : byte { Headshot, Rifle, Bonk, Backstab, Smg, Rocket, Splash, Barrel }
    public enum EvType : byte { Shot, Swing, Hurt, Kill, Pickup, Explode }

    public struct GameEvent
    {
        public EvType Type; public int A, B; public byte Kind; public Vector3 P1, P2;
    }

    public static class Tuning
    {
        public const int MaxPlayers = 8;
        public const int Port = 27015;
        // Body
        public const float HalfW = 0.35f, Height = 1.8f, Eye = 1.62f, StepUp = 0.55f;
        // Movement
        public const float Gravity = 22f, JumpVel = 8.2f, GroundSpeed = 8.5f, GroundAccel = 11f, Friction = 7f;
        public const float AirCap = 1.2f, AirAccel = 12f, DashSpeed = 16f, DashCooldown = 1.5f, MaxSpeed = 32f;
        // Rifle: one round in the chamber, no magazine.
        public const float ReloadTime = 1.1f;
        public const int HeadDamage = 100, ChestDamage = 50, LimbDamage = 25;
        // Shillelagh
        public const float SwingTime = 0.55f, MeleeRange = 2.5f;
        public const int BonkDamage = 50, BackBonkDamage = 100;
        public const float RespawnTime = 2.5f;
        // Submachine gun, from a pickup: a 30-round magazine, very fast, sprays, no zoom.
        public const int SmgMag = 30, SmgSpare = 60;
        public const float SmgInterval = 0.07f, SmgReload = 1.9f;
        public const int SmgHead = 30, SmgChest = 18, SmgLimb = 12;
        /// <summary>Spread in radians: where the first shot lands, and the most it grows to while you hold the trigger.</summary>
        public const float SmgSpread = 0.03f, SmgBloom = 0.022f, SmgMaxSpread = 0.11f;
        // Rocket boots, from a pickup: they last 30 s, and hold 3 s of fuel for boosting along the ground or flying up.
        public const float BootsTime = 30f, BootsFuel = 3f, BootsRefill = 1f;
        public const float BoostSpeed = 20f, FlyClimb = 9f, FlyAccel = 30f;
        // Pickups
        public const float PickupRespawn = 20f, PickupReach = 1.2f;
        public const int PickupSmg = 0, PickupBoots = 1, PickupRocket = 2, PickupArmor = 3;
        /// <summary>Body armor: an extra 100 points that soak up damage before health does.</summary>
        public const int MaxArmor = 100;
        // Rocket launcher, from a pickup: 3 rockets. A direct hit kills; the blast hurts enemies nearby and shoves everyone.
        public const int Rockets = 3;
        public const float RocketInterval = 0.9f, RocketSpeed = 30f, RocketLife = 4f;
        public const float BlastRadius = 4f, BlastPush = 13f;
        public const int BlastMax = 85, BlastMin = 15;
        // Exploding barrels: a rifle round sets one off, the SMG takes three. They go up like a rocket, set off other barrels
        // in the blast a moment later, and come back after a while.
        public const int BarrelHealth = 40;
        public const float BarrelChain = 0.18f, BarrelRespawn = 30f;

        /// <summary>Splash damage at a distance from the blast: 85 right next to it, down to 15 at the edge.</summary>
        public static int BlastDamage(float dist) => dist >= BlastRadius ? 0 : (int)Math.Round(MathHelper.Lerp(BlastMax, BlastMin, dist / BlastRadius));

        /// <summary>The shove a blast gives a player standing at feet: away from it and a bit upward, weaker further off.</summary>
        public static Vector3 BlastKick(Vector3 blast, Vector3 feet)
        {
            Vector3 d = feet + new Vector3(0, 0.9f, 0) - blast; float dist = d.Length();
            if (dist >= BlastRadius) return Vector3.Zero;
            Vector3 dir = dist < 0.05f ? Vector3.Up : d / dist;
            dir.Y = Math.Max(dir.Y, 0) + 0.45f; dir.Normalize();
            return dir * BlastPush * (1 - dist / BlastRadius);
        }

        public static int SmgDamage(HitZone z) => z == HitZone.Head ? SmgHead : z == HitZone.Chest ? SmgChest : z == HitZone.Limb ? SmgLimb : 0;

        public static Vector3 Forward(float yaw) => new Vector3(-(float)Math.Sin(yaw), 0, -(float)Math.Cos(yaw));
        public static Vector3 Right(float yaw) => new Vector3((float)Math.Cos(yaw), 0, -(float)Math.Sin(yaw));
        public static Vector3 Look(float yaw, float pitch)
        {
            float cp = (float)Math.Cos(pitch);
            return new Vector3(-(float)Math.Sin(yaw) * cp, (float)Math.Sin(pitch), -(float)Math.Cos(yaw) * cp);
        }
        public static float YawTo(Vector3 d) => (float)Math.Atan2(-d.X, -d.Z);
        public static int RifleDamage(HitZone z) => z == HitZone.Head ? HeadDamage : z == HitZone.Chest ? ChestDamage : z == HitZone.Limb ? LimbDamage : 0;
    }

    /// <summary>Something a player dropped when they died: an SMG with its rounds, or rocket boots with their time left.</summary>
    public class Drop
    {
        public int Kind; public Vector3 Pos; public int Ammo; public float TimeLeft;
    }

    /// <summary>A rocket in flight. The host flies it; guests get its position in each snapshot.</summary>
    public class Rocket
    {
        public int Owner; public Vector3 Pos, Vel; public float Life;
    }

    public class Player
    {
        public int Id; public string Name = "?"; public bool IsBot;
        public Vector3 Pos; public float Yaw, Pitch;
        public int Health = 100; public bool Alive = true; public Weapon Weapon;
        public int Kills, Deaths; public byte SpawnSeq;
        /// <summary>Host only: rounds left in a picked-up SMG, magazine and spares together. 0 means no SMG.</summary>
        public int SmgAmmo;
        /// <summary>Body armor left (0 to 100). It takes damage before health does. Sent to everyone so the vest shows.</summary>
        public int Armor;
        /// <summary>Host only: rockets left in a picked-up launcher. 0 means no launcher.</summary>
        public int RocketAmmo;
        /// <summary>Host only: seconds of rocket boots left.</summary>
        public float BootsLeft;
        /// <summary>Wearing rocket boots, and firing them right now. Sent to everyone so the boots and flames show.</summary>
        public bool Boots, Thrust;
        // Presentation only
        public Vector3 RenderPos; public float RenderYaw, WalkPhase, SwingAnim, ThrustSnd; public bool Seen;
        // Host only
        public float RespawnTimer, LastShot = -10, LastSwing = -10, LastSmgShot = -10, LastRocket = -10;
        public Mover Mover; public BotBrain Brain; public object Peer;

        public Vector3 EyePos => Pos + new Vector3(0, Tuning.Eye, 0);
    }

    public static class Hitbox
    {
        /// <summary>Tests a ray against a player standing at feet. Head beats chest beats everything else.</summary>
        public static HitZone RayTest(Vector3 feet, Vector3 o, Vector3 d, out float t)
        {
            t = float.MaxValue;
            Vector3 c = feet + new Vector3(0, 1.62f, 0);
            Vector3 oc = o - c; float b = Vector3.Dot(oc, d), cc = oc.LengthSquared() - 0.27f * 0.27f, disc = b * b - cc;
            if (disc >= 0) { float th = -b - (float)Math.Sqrt(disc); if (th >= 0) { t = th; return HitZone.Head; } }
            if (Level.RayBox(o, d, feet + new Vector3(-0.3f, 1.0f, -0.3f), feet + new Vector3(0.3f, 1.38f, 0.3f), out float tc, out _)) { t = tc; return HitZone.Chest; }
            if (Level.RayBox(o, d, feet + new Vector3(-0.38f, 0, -0.38f), feet + new Vector3(0.38f, 1.45f, 0.38f), out float tb, out _)) { t = tb; return HitZone.Limb; }
            return HitZone.None;
        }

        /// <summary>Finds what a shot hits: the nearest player in front of the nearest wall.</summary>
        public static Player Trace(Level level, IList<Player> players, int shooterId, Vector3 o, Vector3 d, bool useRenderPos, out HitZone zone, out Vector3 end)
        {
            level.Raycast(o, d, 300f, out float tWall);
            Player best = null; zone = HitZone.None; float bestT = tWall;
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p.Id == shooterId || !p.Alive) continue;
                HitZone z = RayTest(useRenderPos ? p.RenderPos : p.Pos, o, d, out float t);
                if (z != HitZone.None && t < bestT) { bestT = t; best = p; zone = z; }
            }
            end = o + d * bestT;
            return best;
        }
    }

    public struct MoveInput
    {
        public float Right, Fwd, Yaw, SpeedMul;
        public bool Jump, JumpPressed, Dash;
        /// <summary>Shift held down: with rocket boots on, keeps boosting.</summary>
        public bool DashHeld;
    }

    /// <summary>Quake-flavoured movement: air strafing, bunny hopping, a double jump and a dash.</summary>
    public class Mover
    {
        public Vector3 Pos, Vel;
        public bool Grounded;
        public int AirJumps = 1;
        public float DashCd;
        public bool JustJumped, JustDashed, JustPadded, JustLanded;
        /// <summary>Rocket boots: seconds left, and seconds of fuel left in them.</summary>
        public float Boots, Fuel;
        /// <summary>The boots fired this step (boosting or flying), so flames should show.</summary>
        public bool Thrusting;
        bool flyArmed;

        public void Reset(Vector3 pos) { Pos = pos; Vel = Vector3.Zero; Grounded = false; AirJumps = 1; DashCd = 0; Boots = 0; Fuel = 0; flyArmed = false; Thrusting = false; }

        public void GiveBoots(float seconds = Tuning.BootsTime) { Boots = Math.Max(Boots, seconds); Fuel = Tuning.BootsFuel; }

        public float HorizSpeed => (float)Math.Sqrt(Vel.X * Vel.X + Vel.Z * Vel.Z);

        static void Accelerate(ref Vector3 vel, Vector3 dir, float wishSpeed, float cap, float accel, float dt)
        {
            float add = Math.Min(wishSpeed, cap) - Vector3.Dot(vel, dir);
            if (add <= 0) return;
            vel += dir * Math.Min(accel * wishSpeed * dt, add);
        }

        public void Step(Level lvl, MoveInput inp, float dt)
        {
            JustJumped = JustDashed = JustPadded = JustLanded = Thrusting = false;
            if (dt <= 0) return;
            DashCd = Math.Max(0, DashCd - dt);
            bool boots = Boots > 0;
            if (boots) Boots = Math.Max(0, Boots - dt);
            // Holding shift with rocket boots on keeps a dash going for as long as the fuel lasts.
            bool boosting = boots && inp.DashHeld && Fuel > 0;
            float mul = inp.SpeedMul <= 0 ? 1 : inp.SpeedMul;
            Vector3 wish = Tuning.Forward(inp.Yaw) * inp.Fwd + Tuning.Right(inp.Yaw) * inp.Right;
            bool hasWish = wish.LengthSquared() > 1e-4f;
            if (hasWish) wish.Normalize();
            float wishSpeed = hasWish ? Tuning.GroundSpeed * mul : 0;
            bool wasGrounded = Grounded;

            if (Grounded)
            {
                Vel.Y = 0;
                if (inp.Jump)
                {
                    // Jumping skips friction for this frame, so holding jump keeps your speed (bunny hop).
                    Vel.Y = Tuning.JumpVel; Grounded = false; JustJumped = true;
                    if (hasWish) Accelerate(ref Vel, wish, wishSpeed, Tuning.AirCap, Tuning.AirAccel, dt);
                }
                else if (!boosting)
                {
                    float sp = HorizSpeed;
                    if (sp > 0)
                    {
                        float drop = Math.Max(sp, 2f) * Tuning.Friction * dt;
                        float k = Math.Max(0, sp - drop) / sp;
                        Vel.X *= k; Vel.Z *= k;
                    }
                    if (hasWish) Accelerate(ref Vel, wish, wishSpeed, wishSpeed, Tuning.GroundAccel, dt);
                }
            }
            else
            {
                if (inp.JumpPressed && AirJumps > 0)
                {
                    AirJumps--; Vel.Y = Tuning.JumpVel; JustJumped = true;
                    // A double jump also lets you redirect a little.
                    if (hasWish) { float sp = HorizSpeed; Vector3 h = new Vector3(Vel.X, 0, Vel.Z) * 0.5f + wish * Math.Max(sp, 4f) * 0.5f; Vel.X = h.X; Vel.Z = h.Z; }
                }
                if (hasWish) Accelerate(ref Vel, wish, wishSpeed, Tuning.AirCap, Tuning.AirAccel, dt);
                Vel.Y -= Tuning.Gravity * dt;
                // Rocket boots: press jump in mid air (the double jump), keep holding it, and you fly upward on the fuel.
                if (boots && inp.JumpPressed) flyArmed = true;
                if (!inp.Jump) flyArmed = false;
                if (boots && flyArmed && Fuel > 0 && Vel.Y < Tuning.FlyClimb)
                {
                    Vel.Y = Math.Min(Tuning.FlyClimb, Vel.Y + (Tuning.Gravity + Tuning.FlyAccel) * dt);
                    Fuel = Math.Max(0, Fuel - dt); Thrusting = true;
                }
                else if (boots && flyArmed && Fuel > 0) { Fuel = Math.Max(0, Fuel - dt); Thrusting = true; }
            }

            if (inp.Dash && DashCd <= 0)
            {
                Vector3 dir = hasWish ? wish : Tuning.Forward(inp.Yaw);
                float sp = Math.Max(HorizSpeed, Tuning.DashSpeed);
                Vel.X = dir.X * sp; Vel.Z = dir.Z * sp;
                if (Vel.Y < 2.5f) Vel.Y = 2.5f;
                Grounded = false; DashCd = Tuning.DashCooldown; JustDashed = true;
            }
            if (boosting)
            {
                Vector3 dir = hasWish ? wish : Tuning.Forward(inp.Yaw);
                float sp = Math.Max(HorizSpeed, Tuning.BoostSpeed);
                Vel.X = dir.X * sp; Vel.Z = dir.Z * sp;
                Fuel = Math.Max(0, Fuel - dt); Thrusting = true;
            }

            float hs = HorizSpeed;
            if (hs > Tuning.MaxSpeed) { Vel.X *= Tuning.MaxSpeed / hs; Vel.Z *= Tuning.MaxSpeed / hs; }
            if (Vel.Y < -50) Vel.Y = -50;

            int steps = Math.Max(1, (int)Math.Ceiling(Vel.Length() * dt / 0.2f));
            float sub = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                MoveHoriz(lvl, Vel.X * sub, true);
                MoveHoriz(lvl, Vel.Z * sub, false);
                MoveVert(lvl, Vel.Y * sub, wasGrounded && !JustJumped && !JustDashed);
            }

            if (Grounded)
            {
                if (!wasGrounded) JustLanded = true;
                AirJumps = 1; flyArmed = false;
                // The boots top their fuel back up while you're on the ground and off the boost.
                if (boots && !inp.DashHeld) Fuel = Math.Min(Tuning.BootsFuel, Fuel + Tuning.BootsRefill * dt);
                for (int i = 0; i < lvl.Pads.Count; i++)
                {
                    Pad p = lvl.Pads[i];
                    if (Math.Abs(Pos.X - p.X) < p.Half && Math.Abs(Pos.Z - p.Z) < p.Half && Math.Abs(Pos.Y - p.Y) < 0.15f)
                    { Vel.Y = p.Boost; Grounded = false; JustPadded = true; }
                }
            }
        }

        void MoveHoriz(Level lvl, float d, bool xAxis)
        {
            if (d == 0) return;
            Vector3 old = Pos, np = Pos;
            if (xAxis) np.X += d; else np.Z += d;
            if (lvl.Collide(np, out Box hit))
            {
                // Low enough to step onto?
                if (hit.Max.Y - Pos.Y <= Tuning.StepUp)
                {
                    Vector3 up = np; up.Y = hit.Max.Y + 0.001f;
                    if (!lvl.Collides(up)) { Pos = up; return; }
                }
                // Otherwise slide up flush against it.
                const float e = 0.001f;
                if (xAxis) np.X = d > 0 ? hit.Min.X - Tuning.HalfW - e : hit.Max.X + Tuning.HalfW + e;
                else np.Z = d > 0 ? hit.Min.Z - Tuning.HalfW - e : hit.Max.Z + Tuning.HalfW + e;
                if (xAxis) Vel.X = 0; else Vel.Z = 0;
                if (lvl.Collides(np)) return;
            }
            float rh = lvl.RampHeight(np.X, np.Z, np.Y);
            if (rh > np.Y + Tuning.StepUp)
            {
                // The tall side of a ramp is a wall.
                if (xAxis) Vel.X = 0; else Vel.Z = 0;
                Pos = old; return;
            }
            if (rh > np.Y)
            {
                Vector3 up = np; up.Y = rh;
                if (lvl.Collides(up)) { Pos = old; return; }
                np = up;
                if (Vel.Y <= 0) Grounded = true;
            }
            Pos = np;
        }

        void MoveVert(Level lvl, float d, bool stick)
        {
            Vector3 np = Pos; np.Y += d;
            for (int k = 0; k < 4 && lvl.Collide(np, out Box hit); k++)
            {
                if (d <= 0) np.Y = hit.Max.Y; else np.Y = hit.Min.Y - Tuning.Height - 0.001f;
                Vel.Y = 0;
            }
            float rh = lvl.RampHeight(np.X, np.Z, np.Y);
            if (np.Y < rh) { np.Y = rh; if (Vel.Y < 0) Vel.Y = 0; }
            Pos = np;
            Grounded = false;
            if (Vel.Y <= 0)
            {
                float gap = Pos.Y - lvl.FloorBelow(Pos);
                if (gap <= 0.03f || (stick && gap <= 0.4f)) { Pos.Y -= Math.Max(0, gap); Vel.Y = 0; Grounded = true; }
            }
        }
    }

    /// <summary>The host's authoritative game state: health, kills, respawns and bots.</summary>
    public class Match
    {
        public readonly Level Level;
        public readonly List<Player> Players = new List<Player>();
        public readonly List<GameEvent> Events = new List<GameEvent>();
        public bool Ended;
        public float Time;
        public readonly Random Rng;
        /// <summary>Items dropped by players who died holding them.</summary>
        public readonly List<Drop> Drops = new List<Drop>();
        public readonly List<Rocket> Rockets = new List<Rocket>();
        /// <summary>The most dropped items on the floor at once; the oldest goes first.</summary>
        public const int MaxDrops = 24;
        /// <summary>Each barrel's health, the delay before one already set off goes up (-1 when it isn't burning), who set
        /// it off, and how long until a blown-up one comes back.</summary>
        public readonly int[] BarrelHp; public readonly float[] BarrelFuse, BarrelBack; public readonly int[] BarrelBy;
        /// <summary>One bit per barrel, set while it is standing. Sent to guests in every snapshot.</summary>
        public ulong BarrelsUp { get { ulong b = 0; for (int i = 0; i < Level.BarrelUp.Length; i++) if (Level.BarrelUp[i]) b |= 1UL << i; return b; } }
        /// <summary>Seconds until each of the level's pickups comes back. 0 means it is there to grab.</summary>
        public readonly float[] PickupTimer;

        /// <summary>One bit per pickup, set while it is there to grab. Sent to guests in every snapshot.</summary>
        public ulong PickupsUp
        {
            get { ulong b = 0; for (int i = 0; i < PickupTimer.Length; i++) if (PickupTimer[i] <= 0) b |= 1UL << i; return b; }
        }

        static readonly string[] BotNames = { "SIR BONKSALOT", "COL. MANGO", "DJ FLAMINGO", "TIKI TIM", "COCONUT CARL", "LADY GUAVA", "BARON FRUIT", "CAPTAIN CRATE", "PINA COLLIDER", "DUCK NORRIS", "MR. WHIFFY", "LEAFY GREG" };

        public Match(Level level, int seed = 0) { Level = level; Rng = seed == 0 ? new Random() : new Random(seed); PickupTimer = new float[level.Pickups.Count];
            int nb = level.Barrels.Count;
            BarrelHp = new int[nb]; BarrelFuse = new float[nb]; BarrelBack = new float[nb]; BarrelBy = new int[nb];
            ResetBarrels();
        }

        void ResetBarrels()
        {
            for (int i = 0; i < BarrelHp.Length; i++) { BarrelHp[i] = Tuning.BarrelHealth; BarrelFuse[i] = -1; BarrelBack[i] = 0; Level.BarrelUp[i] = true; }
        }

        /// <summary>Hurts a standing barrel; when its health runs out it is lit and goes up a moment later.</summary>
        public void HitBarrel(int i, int amount, Player by, float fuse = 0.02f)
        {
            if (i < 0 || i >= BarrelHp.Length || !Level.BarrelUp[i] || BarrelFuse[i] >= 0) return;
            BarrelHp[i] -= amount;
            if (BarrelHp[i] > 0) return;
            BarrelFuse[i] = fuse; BarrelBy[i] = by?.Id ?? -1;
        }

        void UpdateBarrels(float dt)
        {
            for (int i = 0; i < BarrelHp.Length; i++)
            {
                if (BarrelFuse[i] >= 0)
                {
                    BarrelFuse[i] -= dt;
                    if (BarrelFuse[i] > 0) continue;
                    BarrelFuse[i] = -1; Level.BarrelUp[i] = false; BarrelBack[i] = Tuning.BarrelRespawn;
                    Explode(Level.Barrels[i].Pos + new Vector3(0, Level.BarrelH * 0.5f, 0), Find(BarrelBy[i]), null, KillKind.Barrel);
                }
                else if (!Level.BarrelUp[i])
                {
                    BarrelBack[i] -= dt;
                    if (BarrelBack[i] > 0) continue;
                    // Wait for anyone standing in the way to move.
                    bool blocked = false;
                    foreach (var p in Players)
                    {
                        if (!p.Alive) continue;
                        Vector3 mn = Level.Barrels[i].Min, mx = Level.Barrels[i].Max;
                        if (p.Pos.X + Tuning.HalfW > mn.X && p.Pos.X - Tuning.HalfW < mx.X && p.Pos.Z + Tuning.HalfW > mn.Z && p.Pos.Z - Tuning.HalfW < mx.Z
                            && p.Pos.Y < mx.Y && p.Pos.Y + Tuning.Height > mn.Y) blocked = true;
                    }
                    if (!blocked) { Level.BarrelUp[i] = true; BarrelHp[i] = Tuning.BarrelHealth; }
                }
            }
        }

        public Player Find(int id) { for (int i = 0; i < Players.Count; i++) if (Players[i].Id == id) return Players[i]; return null; }
        public int BotCount { get { int n = 0; foreach (var p in Players) if (p.IsBot) n++; return n; } }

        public Player AddPlayer(string name, bool isBot)
        {
            if (Players.Count >= Tuning.MaxPlayers) return null;
            int id = 0; while (Find(id) != null) id++;
            var p = new Player { Id = id, Name = name, IsBot = isBot, SpawnSeq = (byte)Rng.Next(0, 200) };
            if (isBot) { p.Mover = new Mover(); p.Brain = new BotBrain(Rng); }
            Players.Add(p);
            Spawn(p);
            return p;
        }

        public void RemovePlayer(Player p) { Players.Remove(p); }

        public Player AddBot()
        {
            string name = null;
            for (int tries = 0; tries < 40 && name == null; tries++)
            {
                string n = BotNames[Rng.Next(BotNames.Length)];
                bool used = false; foreach (var q in Players) if (q.Name == n) used = true;
                if (!used) name = n;
            }
            return AddPlayer(name ?? "BOT " + Rng.Next(100), true);
        }

        public bool RemoveBot()
        {
            for (int i = Players.Count - 1; i >= 0; i--) if (Players[i].IsBot) { Players.RemoveAt(i); return true; }
            return false;
        }

        public void Spawn(Player p)
        {
            SpawnPoint best = Level.Spawns[0]; float bestScore = -1;
            foreach (var s in Level.Spawns)
            {
                float near = 1000;
                foreach (var q in Players) if (q != p && q.Alive) near = Math.Min(near, Vector3.Distance(q.Pos, s.Pos));
                float score = near + (float)Rng.NextDouble() * 4f;
                if (score > bestScore) { bestScore = score; best = s; }
            }
            p.Pos = best.Pos; p.Yaw = best.Yaw; p.Pitch = 0; p.Health = 100; p.Alive = true; p.SpawnSeq++;
            p.Weapon = Weapon.Rifle; p.SmgAmmo = 0; p.RocketAmmo = 0; p.Armor = 0; p.BootsLeft = 0; p.Boots = p.Thrust = false;
            p.Mover?.Reset(p.Pos);
            p.Brain?.OnSpawn();
        }

        public void Tick(float dt)
        {
            Time += dt;
            if (Ended) return;
            for (int i = 0; i < PickupTimer.Length; i++) if (PickupTimer[i] > 0) PickupTimer[i] = Math.Max(0, PickupTimer[i] - dt);
            UpdateRockets(dt);
            UpdateBarrels(dt);
            for (int i = Drops.Count - 1; i >= 0; i--)
            {
                if (Drops[i].Kind != Tuning.PickupBoots) continue;
                Drops[i].TimeLeft -= dt;
                if (Drops[i].TimeLeft <= 0) Drops.RemoveAt(i);
            }
            for (int i = 0; i < Players.Count; i++)
            {
                Player p = Players[i];
                if (!p.Alive)
                {
                    p.RespawnTimer -= dt;
                    if (p.RespawnTimer <= 0) Spawn(p);
                    continue;
                }
                if (p.Pos.Y < -15) { Spawn(p); continue; }
                p.BootsLeft = Math.Max(0, p.BootsLeft - dt);
                p.Boots = p.BootsLeft > 0;
                if (!p.Boots) p.Thrust = false;
                if (p.IsBot)
                {
                    MoveInput inp = p.Brain.Think(this, p, dt);
                    p.Mover.Step(Level, inp, dt);
                    p.Pos = p.Mover.Pos;
                    p.Thrust = p.Mover.Thrusting;
                }
                TryPickup(p);
            }
        }

        static bool InReach(Vector3 feet, Vector3 at)
        {
            Vector3 d = feet - at;
            return d.X * d.X + d.Z * d.Z <= Tuning.PickupReach * Tuning.PickupReach && d.Y >= -1.2f && d.Y <= 1.4f;
        }

        /// <summary>Hands over any pickup or dropped item the player is standing on.</summary>
        void TryPickup(Player p)
        {
            for (int i = 0; i < PickupTimer.Length; i++)
            {
                if (PickupTimer[i] > 0 || !InReach(p.Pos, Level.Pickups[i].Pos)) continue;
                PickupTimer[i] = Tuning.PickupRespawn;
                int kind = Level.Pickups[i].Kind;
                if (kind == Tuning.PickupArmor && p.Armor >= Tuning.MaxArmor) continue; // nothing to gain; leave it for someone else
                Grant(p, kind, Level.Pickups[i].Pos, i, kind == Tuning.PickupRocket ? Tuning.Rockets : Tuning.SmgMag + Tuning.SmgSpare, Tuning.BootsTime);
            }
            for (int i = Drops.Count - 1; i >= 0; i--)
            {
                Drop d = Drops[i];
                if (!InReach(p.Pos, d.Pos)) continue;
                Drops.RemoveAt(i);
                Grant(p, d.Kind, d.Pos, -1, d.Ammo, d.TimeLeft);
            }
        }

        /// <summary>
        /// Gives a player what a pickup holds: SMG rounds (added to any they have, up to a full load) or rocket boots
        /// (the longer of what they have left and what these have). The event carries the amounts in P2 (rounds, seconds).
        /// </summary>
        void Grant(Player p, int kind, Vector3 at, int spot, int ammo, float seconds)
        {
            if (kind == Tuning.PickupBoots)
            {
                p.BootsLeft = Math.Max(p.BootsLeft, seconds); p.Boots = true;
                p.Mover?.GiveBoots(p.BootsLeft);
            }
            else if (kind == Tuning.PickupArmor)
            {
                p.Armor = Tuning.MaxArmor;
            }
            else if (kind == Tuning.PickupRocket)
            {
                p.RocketAmmo = Math.Min(Tuning.Rockets, p.RocketAmmo + ammo);
            }
            else
            {
                p.SmgAmmo = Math.Min(Tuning.SmgMag + Tuning.SmgSpare, p.SmgAmmo + ammo);
                if (p.IsBot) p.Brain.OnPickup();
            }
            Events.Add(new GameEvent { Type = EvType.Pickup, A = p.Id, B = spot, Kind = (byte)kind, P1 = at, P2 = new Vector3(ammo, seconds, 0) });
        }

        /// <summary>
        /// A dying player drops what they picked up where they fell: the SMG with the rounds it had left, the boots with
        /// the seconds they had left. Boots on the floor keep counting down and vanish when they run out.
        /// </summary>
        void DropItems(Player v)
        {
            // Spread several drops around where they fell, far enough apart to grab one at a time.
            var items = new List<(int kind, int ammo, float secs)>();
            if (v.SmgAmmo > 0) items.Add((Tuning.PickupSmg, v.SmgAmmo, 0));
            if (v.RocketAmmo > 0) items.Add((Tuning.PickupRocket, v.RocketAmmo, 0));
            if (v.BootsLeft > 0.1f) items.Add((Tuning.PickupBoots, 0, v.BootsLeft));
            for (int i = 0; i < items.Count; i++)
            {
                Vector3 off = items.Count == 1 ? Vector3.Zero : Tuning.Forward(v.Yaw + i * MathHelper.TwoPi / items.Count) * (items.Count == 2 ? 0.9f : 1.1f);
                AddDrop(items[i].kind, v.Pos + off, items[i].ammo, items[i].secs);
            }
        }

        void AddDrop(int kind, Vector3 at, int ammo, float seconds)
        {
            // Settle it on whatever is below, so a mid-air death doesn't leave it floating.
            float floor = Level.FloorBelow(at + new Vector3(0, 0.3f, 0));
            if (!float.IsInfinity(floor)) at.Y = floor;
            if (Drops.Count >= MaxDrops) Drops.RemoveAt(0);
            Drops.Add(new Drop { Kind = kind, Pos = at, Ammo = ammo, TimeLeft = seconds });
        }

        public void HandleShot(Player shooter, Vector3 from, Vector3 to, int victimId, HitZone zone, Weapon weapon = Weapon.Rifle)
        {
            if (Ended || shooter == null || !shooter.Alive) return;
            if (weapon == Weapon.Rocket) { FireRocket(shooter, from, to - from); return; }
            bool smg = weapon == Weapon.Smg;
            if (smg)
            {
                // Shots can arrive bunched up over the network, so the SMG is held to its ammo rather than its fire rate.
                if (shooter.SmgAmmo <= 0) return;
                shooter.SmgAmmo--; shooter.LastSmgShot = Time;
            }
            else
            {
                if (Time - shooter.LastShot < Tuning.ReloadTime * 0.8f) return; // nobody reloads that fast
                shooter.LastShot = Time;
            }
            Events.Add(new GameEvent { Type = EvType.Shot, A = shooter.Id, Kind = (byte)weapon, P1 = from, P2 = to });
            // A shot that ends on a barrel hurts it. Shooters report where their shot stopped, so look for a barrel there.
            if (NetX.Finite(from) && NetX.Finite(to) && to != from)
            {
                Vector3 d = to - from; float len = d.Length(); d /= len;
                int b = Level.RaycastBarrels(from, d, len + 0.3f, out float tb);
                if (b >= 0 && tb > len - 0.4f) HitBarrel(b, smg ? Tuning.SmgChest : Tuning.ChestDamage, shooter);
            }
            Player v = Find(victimId);
            if (v == null || v == shooter || !v.Alive || zone == HitZone.None) return;
            // Light sanity check on what the shooter claims: the shot has to end near the victim.
            if (Vector3.Distance(to, v.Pos + new Vector3(0, 1, 0)) > 4f) return;
            if (smg) Damage(v, shooter, Tuning.SmgDamage(zone), zone == HitZone.Head ? KillKind.Headshot : KillKind.Smg);
            else Damage(v, shooter, Tuning.RifleDamage(zone), zone == HitZone.Head ? KillKind.Headshot : KillKind.Rifle, pierce: zone == HitZone.Head);
        }

        public void HandleSwing(Player attacker, int victimId)
        {
            if (Ended || attacker == null || !attacker.Alive) return;
            if (Time - attacker.LastSwing < Tuning.SwingTime * 0.8f) return;
            attacker.LastSwing = Time;
            Events.Add(new GameEvent { Type = EvType.Swing, A = attacker.Id });
            Player v = Find(victimId);
            if (v == null || v == attacker || !v.Alive) return;
            Vector3 d = v.Pos - attacker.Pos;
            if (d.Length() > Tuning.MeleeRange + 2f) return;
            d.Y = 0;
            bool back = d.LengthSquared() > 1e-4f && Vector3.Dot(Tuning.Forward(v.Yaw), Vector3.Normalize(d)) > 0.25f;
            Damage(v, attacker, back ? Tuning.BackBonkDamage : Tuning.BonkDamage, back ? KillKind.Backstab : KillKind.Bonk);
        }

        /// <summary>Launches a rocket from the shooter's eye along dir, if they have one and the tube has had time to reload.</summary>
        public bool FireRocket(Player shooter, Vector3 from, Vector3 dir)
        {
            if (Ended || shooter == null || !shooter.Alive || shooter.RocketAmmo <= 0) return false;
            if (Time - shooter.LastRocket < Tuning.RocketInterval * 0.7f) return false;
            if (dir.LengthSquared() < 1e-6f || !NetX.Finite(dir)) return false;
            // The rocket starts at the shooter's eye, wherever the guest says it is (within reason).
            if (Vector3.Distance(from, shooter.EyePos) > 3f) from = shooter.EyePos;
            dir.Normalize();
            shooter.RocketAmmo--; shooter.LastRocket = Time;
            Rockets.Add(new Rocket { Owner = shooter.Id, Pos = from + dir * 0.6f, Vel = dir * Tuning.RocketSpeed, Life = Tuning.RocketLife });
            Events.Add(new GameEvent { Type = EvType.Shot, A = shooter.Id, Kind = (byte)Weapon.Rocket, P1 = from, P2 = from + dir });
            return true;
        }

        void UpdateRockets(float dt)
        {
            for (int i = Rockets.Count - 1; i >= 0; i--)
            {
                Rocket r = Rockets[i];
                r.Life -= dt;
                float step = r.Vel.Length() * dt;
                Vector3 dir = r.Vel / r.Vel.Length();
                // Whatever it meets first along this step: a player (not the one who fired it) or the level.
                float hitT = step; Player direct = null;
                if (Level.Raycast(r.Pos, dir, step, out float tw)) hitT = tw;
                foreach (var p in Players)
                {
                    if (!p.Alive || p.Id == r.Owner) continue;
                    if (Hitbox.RayTest(p.Pos, r.Pos, dir, out float tp) != HitZone.None && tp <= hitT) { hitT = tp; direct = p; }
                }
                bool hit = direct != null || hitT < step;
                if (!hit && r.Life > 0 && Math.Abs(r.Pos.X) < Level.Half + 30 && Math.Abs(r.Pos.Z) < Level.Half + 30) { r.Pos += r.Vel * dt; continue; }
                Rockets.RemoveAt(i);
                Explode(r.Pos + dir * Math.Max(0, hitT - 0.05f), Find(r.Owner), direct);
            }
        }

        /// <summary>
        /// A rocket goes off: whoever it hit directly dies, other enemies in the blast take splash damage if the blast can
        /// reach them, and bots get shoved (players shove themselves when they hear the event).
        /// </summary>
        void Explode(Vector3 at, Player owner, Player direct, KillKind splash = KillKind.Splash)
        {
            Events.Add(new GameEvent { Type = EvType.Explode, A = owner?.Id ?? -1, P1 = at });
            if (Ended) return;
            // Barrels caught in the blast go up a moment later, so a row of them goes off one after another.
            for (int i = 0; i < Level.Barrels.Count; i++)
            {
                if (!Level.BarrelUp[i]) continue;
                Vector3 c = Level.Barrels[i].Pos + new Vector3(0, Level.BarrelH * 0.5f, 0);
                if (Vector3.Distance(c, at) < Tuning.BlastRadius) HitBarrel(i, 1000, owner, Tuning.BarrelChain + (float)Rng.NextDouble() * 0.08f);
            }
            foreach (var p in Players.ToArray())
            {
                if (!p.Alive) continue;
                if (p.IsBot) p.Mover.Vel += Tuning.BlastKick(at, p.Pos);
                if (owner == null || p == owner) continue;
                if (p == direct) { Damage(p, owner, 200, KillKind.Rocket, pierce: true); continue; }
                Vector3 chest = p.Pos + new Vector3(0, 1.1f, 0);
                float dist = Vector3.Distance(at, chest);
                if (dist >= Tuning.BlastRadius || !Level.LineOfSight(at + Vector3.Normalize(chest - at) * 0.1f, chest)) continue;
                Damage(p, owner, Tuning.BlastDamage(dist), splash);
            }
        }

        /// <summary>Hurts a player. Armor soaks it up first, unless the hit pierces armor (a rifle headshot or a direct rocket hit), which kills outright.</summary>
        void Damage(Player v, Player attacker, int amount, KillKind kind, bool pierce = false)
        {
            if (pierce) amount = Math.Max(amount, v.Health + v.Armor);
            // Armor soaks up the hit first; whatever gets past it comes off health.
            int soaked = pierce ? 0 : Math.Min(v.Armor, amount);
            v.Armor -= soaked;
            v.Health = Math.Max(0, v.Health - (amount - soaked));
            Events.Add(new GameEvent { Type = EvType.Hurt, A = v.Id, B = attacker.Id, Kind = (byte)Math.Min(255, amount), P1 = v.Pos });
            if (v.Health > 0) return;
            DropItems(v);
            v.Alive = false; v.SmgAmmo = 0; v.RocketAmmo = 0; v.Armor = 0; v.BootsLeft = 0; v.Boots = v.Thrust = false; v.Deaths++; v.RespawnTimer = Tuning.RespawnTime; attacker.Kills++;
            Events.Add(new GameEvent { Type = EvType.Kill, A = attacker.Id, B = v.Id, Kind = (byte)kind, P1 = v.Pos });
        }

        public void EndGame() { Ended = true; }

        public void Restart()
        {
            Ended = false;
            foreach (var p in Players) { p.Kills = 0; p.Deaths = 0; p.Alive = false; }
            Array.Clear(PickupTimer, 0, PickupTimer.Length);
            Drops.Clear(); Rockets.Clear(); ResetBarrels();
            foreach (var p in Players) Spawn(p);
        }
    }

    /// <summary>Deliberately dim: wanders at random, shoots at range, charges in with the stick up close.</summary>
    public class BotBrain
    {
        readonly Random rng;
        Vector3 wander; float repick, strafe, strafeTimer, jumpTimer, aimTime, reaction, reload, swingCd, stuck, burstCd;
        float boostCd, boostLeft, airT, flyHold;
        int burstLeft;
        bool loaded = true, careful;
        Vector3 lastPos, targetLast;
        int targetId = -1;

        // How human the bots are. Slower to spot you and to turn than a person on a mouse, and they only
        // go for the head when they've had time to line the shot up.
        public const float TurnRate = 4.5f;                 // radians a second
        public const float SpotMin = 0.8f, SpotMax = 1.4f;  // seconds from seeing someone to the first shot
        public const float NextMin = 0.6f, NextMax = 1.2f;  // seconds between shots at the same target
        public const float CarefulChance = 0.3f;            // chance a shot is a slow, lined-up one
        public const float CarefulExtra = 1.0f;             // extra seconds a careful shot takes
        public const float RushedHead = 0.04f, CarefulHead = 0.35f;

        public BotBrain(Random r) { rng = r; }
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public void OnPickup() { burstLeft = 0; repick = 0; }

        public void OnSpawn() { hasGoal = false; goalCheck = 0; flyState = 0; detourT = 0; burstLeft = 0; loaded = true; reload = 0; aimTime = 0; repick = 0; reaction = R(SpotMin, SpotMax); careful = false; targetId = -1; jumpTimer = R(1, 4); }

        /// <summary>Sets up the wait before the next shot, sometimes taking extra time to line it up.</summary>
        void NextShot(float min, float max)
        {
            careful = rng.NextDouble() < CarefulChance;
            reaction = R(min, max) + (careful ? CarefulExtra : 0);
        }

        // ------------------------------------------------------------ pickups

        Vector3 goal; bool hasGoal; float goalCheck, detourT; int flyState;

        /// <summary>
        /// The nearest pickup or dropped item this bot wants, if any: an SMG when it is low on rounds, boots when it has none
        /// or they are about to run out. Further away counts for less, and a high one counts as a bit further.
        /// </summary>
        bool PickGoal(Match m, Player me, out Vector3 where)
        {
            where = Vector3.Zero;
            Vector3 pick = Vector3.Zero;
            bool wantSmg = me.SmgAmmo < Tuning.SmgMag * 2, wantBoots = me.BootsLeft < 8, wantRocket = me.RocketAmmo == 0, wantArmor = me.Armor < 50;
            if (!wantSmg && !wantBoots && !wantRocket && !wantArmor) return false;
            float bestCost = 45f;
            bool found = false;
            void Consider(int kind, Vector3 at, float lasts)
            {
                if (kind == Tuning.PickupBoots ? !wantBoots : kind == Tuning.PickupRocket ? !wantRocket : kind == Tuning.PickupArmor ? !wantArmor : !wantSmg) return;
                Vector3 d = at - me.Pos;
                if (!Reachable(m.Level, me, at)) return;
                float cost = (float)Math.Sqrt(d.X * d.X + d.Z * d.Z) + Math.Max(0, d.Y) * 3;
                if (cost / 7f > lasts) return; // dropped boots that will be gone before we get there
                if (cost < bestCost) { bestCost = cost; pick = at; found = true; }
            }
            for (int i = 0; i < m.PickupTimer.Length; i++)
                if (m.PickupTimer[i] <= 0) Consider(m.Level.Pickups[i].Kind, m.Level.Pickups[i].Pos, float.MaxValue);
            foreach (var d in m.Drops) Consider(d.Kind, d.Pos, d.Kind == Tuning.PickupBoots ? d.TimeLeft : float.MaxValue);
            where = pick;
            return found;
        }

        /// <summary>
        /// Where to walk next on the way to a spot. Straight there when it can see it; up or down the right ramp when it
        /// is on another level (unless it can fly); otherwise to a nearby point that can see both here and there.
        /// </summary>
        public static Vector3 Waypoint(Level lvl, Vector3 from, Vector3 to, bool canFly)
        {
            float rise = to.Y - from.Y;
            if (canFly && rise > 0.8f)
            {
                // Rocket boots: find somewhere near it with open sky, to go up from.
                Vector3 launch = Vector3.Zero; float bestLaunch = float.MaxValue;
                for (int ring = 0; ring <= 4; ring++)
                    for (int k = 0; k < (ring == 0 ? 1 : 12); k++)
                    {
                        float a = k * MathHelper.TwoPi / 12;
                        Vector3 c = new Vector3(to.X + (float)Math.Sin(a) * 2f * ring, from.Y, to.Z + (float)Math.Cos(a) * 2f * ring);
                        if (Math.Abs(c.X) > lvl.Half - 0.6f || Math.Abs(c.Z) > lvl.Half - 0.6f) continue;
                        if (!SkyAbove(lvl, c, rise + 1.5f) || !lvl.LineOfSight(new Vector3(c.X, to.Y + 1.5f, c.Z), to + new Vector3(0, 0.5f, 0))) continue;
                        float cost = Vector3.Distance(from, c) + ring;
                        if (cost < bestLaunch) { bestLaunch = cost; launch = c; }
                    }
                if (bestLaunch < float.MaxValue)
                {
                    Vector3 fl = launch - from; fl.Y = 0;
                    return fl.Length() < 1.2f ? launch : Around(lvl, from, launch);
                }
            }
            if (Math.Abs(rise) > 0.8f)
            {
                bool up = rise > 0;
                float level = up ? to.Y : from.Y;
                Ramp best = default; float bestCost = float.MaxValue; bool any = false;
                foreach (var r in lvl.Ramps)
                {
                    if (Math.Abs(r.TopY - level) > 0.7f) continue;
                    RampEnds(r, out Vector3 lo, out Vector3 hi, out _);
                    float cost = up ? Vector3.Distance(hi, to) + Vector3.Distance(lo, from) * 0.5f : Vector3.Distance(hi, from) + Vector3.Distance(lo, to) * 0.5f;
                    if (cost < bestCost) { bestCost = cost; best = r; any = true; }
                }
                if (any)
                {
                    RampEnds(best, out Vector3 lo, out Vector3 hi, out Vector3 u);
                    // On the ramp means standing on its slope, not underneath the high end of it.
                    bool onRamp = best.Contains(from.X, from.Z) && from.Y > best.HeightAt(from.X, from.Z) - 0.3f && from.Y > best.BaseY + 0.05f;
                    Vector3 start = up ? lo - u * 1.2f : hi + u * 1.2f, finish = up ? hi + u * 1.8f : lo - u * 1.8f;
                    Vector3 fs = start - from; fs.Y = 0;
                    return onRamp || fs.Length() < 1.3f ? finish : Around(lvl, from, start);
                }
            }
            return Around(lvl, from, to);
        }

        /// <summary>Somewhere this bot can get to: on its level or below, up a ramp, or anywhere if it can fly.</summary>
        static bool Reachable(Level lvl, Player me, Vector3 at)
        {
            if (at.Y - me.Pos.Y <= 1.2f || (me.Mover != null && me.Mover.Boots > 0 && me.Mover.Fuel > 1f)) return true;
            foreach (var r in lvl.Ramps) if (Math.Abs(r.TopY - at.Y) < 0.7f) return true;
            return false;
        }

        /// <summary>Nothing overhead for this many metres, so a flight straight up gets there.</summary>
        public static bool SkyAbove(Level lvl, Vector3 feet, float height)
        {
            Vector3 head = feet + new Vector3(0, Tuning.Height, 0);
            return !lvl.Raycast(head, Vector3.Up, height, out _);
        }

        static void RampEnds(Ramp r, out Vector3 lo, out Vector3 hi, out Vector3 u)
        {
            float cx = (r.MinX + r.MaxX) / 2, cz = (r.MinZ + r.MaxZ) / 2;
            switch (r.Dir)
            {
                case 0: lo = new Vector3(r.MinX, r.BaseY, cz); hi = new Vector3(r.MaxX, r.TopY, cz); u = Vector3.UnitX; break;
                case 1: lo = new Vector3(cx, r.BaseY, r.MinZ); hi = new Vector3(cx, r.TopY, r.MaxZ); u = Vector3.UnitZ; break;
                case 2: lo = new Vector3(r.MaxX, r.BaseY, cz); hi = new Vector3(r.MinX, r.TopY, cz); u = -Vector3.UnitX; break;
                default: lo = new Vector3(cx, r.BaseY, r.MaxZ); hi = new Vector3(cx, r.TopY, r.MinZ); u = -Vector3.UnitZ; break;
            }
        }

        /// <summary>The spot itself if the way is clear at knee height, or else a point 3 to 6 m off that can see both ends.</summary>
        static Vector3 Around(Level lvl, Vector3 from, Vector3 to)
        {
            Vector3 knee = new Vector3(0, 0.6f, 0);
            if (lvl.LineOfSight(from + knee, to + knee)) return to;
            Vector3 best = to; float bestCost = float.MaxValue;
            for (int ring = 1; ring <= 2; ring++)
                for (int k = 0; k < 12; k++)
                {
                    float a = k * MathHelper.TwoPi / 12;
                    Vector3 c = from + new Vector3((float)Math.Sin(a), 0, (float)Math.Cos(a)) * (3f * ring);
                    if (Math.Abs(c.X) > lvl.Half - 0.6f || Math.Abs(c.Z) > lvl.Half - 0.6f) continue;
                    if (!lvl.LineOfSight(from + knee, c + knee) || !lvl.LineOfSight(c + knee, to + knee)) continue;
                    float cost = Vector3.Distance(from, c) + Vector3.Distance(c, to);
                    if (cost < bestCost) { bestCost = cost; best = c; }
                }
            return best;
        }

        /// <summary>
        /// Rocket boots, used on purpose: fly up to a pickup that is overhead, boost toward a far pickup or to close in for a
        /// bonk, and otherwise the odd burst of boost and hop that turns into a short flight.
        /// </summary>
        void UseBoots(Level lvl, Player me, Player target, float targetDist, ref MoveInput inp, float dt)
        {
            Mover mv = me.Mover;
            Vector3 toGoal = goal - me.Pos; float flatGoal = new Vector2(toGoal.X, toGoal.Z).Length();
            Vector3 toWay = wander - me.Pos; toWay.Y = 0;
            // Take off from the launch spot (or anywhere close with open sky above).
            bool flyUp = hasGoal && toGoal.Y > 0.8f && flatGoal < 10f && toWay.Length() < 1.5f && mv.Fuel > 0.8f && SkyAbove(lvl, me.Pos, toGoal.Y + 1.5f);
            if (flyUp && flyState == 0 && mv.Grounded) { flyState = 1; airT = 0; inp.Jump = true; inp.JumpPressed = true; }
            if (flyState == 1)
            {
                airT += dt; inp.Jump = true;
                if (airT > 0.2f) { flyState = 2; inp.JumpPressed = true; }
            }
            else if (flyState == 2)
            {
                if (hasGoal && me.Pos.Y < goal.Y + 1.2f && mv.Fuel > 0) inp.Jump = true; else flyState = 0;
            }
            if (mv.Grounded && flyState == 2) flyState = 0;

            boostCd -= dt;
            bool chase = target != null && targetDist > 3f && targetDist < 12f && me.Weapon == Weapon.Shillelagh;
            if ((hasGoal && flatGoal > 8f && mv.Fuel > 1f) || (chase && mv.Fuel > 0.5f)) inp.DashHeld = true;
            else if (!hasGoal)
            {
                if (boostCd <= 0) { boostLeft = R(0.3f, 0.8f); boostCd = R(2f, 5f); }
                if (boostLeft > 0) { boostLeft -= dt; inp.DashHeld = true; }
                if (flyState == 0)
                {
                    if (mv.Grounded) { airT = 0; flyHold = 0; }
                    else
                    {
                        float before = airT; airT += dt;
                        if (before < 0.3f && airT >= 0.3f && rng.NextDouble() < 0.4) { flyHold = R(0.3f, 0.9f); inp.JumpPressed = true; }
                        if (flyHold > 0) { flyHold -= dt; inp.Jump = true; }
                    }
                }
            }
        }

        public MoveInput Think(Match m, Player me, float dt)
        {
            var inp = new MoveInput { SpeedMul = 0.85f };
            repick -= dt; strafeTimer -= dt; jumpTimer -= dt; swingCd -= dt;
            if (!loaded) { reload -= dt; if (reload <= 0) loaded = true; }

            // Pickups come first: look for one worth having every so often, and work out the way there.
            goalCheck -= dt; detourT -= dt;
            if (goalCheck <= 0)
            {
                goalCheck = 0.25f;
                hasGoal = PickGoal(m, me, out goal);
                if (hasGoal && detourT <= 0) wander = Waypoint(m.Level, me.Pos, goal, me.Mover != null && me.Mover.Boots > 0);
            }
            Vector3 flat = me.Pos - wander; flat.Y = 0;
            if (!hasGoal && (repick <= 0 || flat.Length() < 1.5f))
            {
                float span = m.Level.Half - 3;
                wander = new Vector3(R(-span, span), 0, R(-span, span)); repick = R(2f, 5f);
            }
            if (strafeTimer <= 0) { strafe = rng.Next(3) - 1; strafeTimer = R(0.4f, 1.4f); }

            // Stuck against something? Pick somewhere else and hop.
            if (Vector3.Distance(me.Pos, lastPos) < 1.5f * dt) stuck += dt; else stuck = 0;
            lastPos = me.Pos;
            if (stuck > 0.6f)
            {
                repick = 0; stuck = 0; inp.Jump = true; inp.JumpPressed = true;
                // Heading for a pickup: step around whatever is in the way for a moment.
                if (hasGoal) { Vector3 side = Tuning.Right(Tuning.YawTo(goal - me.Pos)) * (rng.Next(2) * 2 - 1) * 4; wander = me.Pos + side; detourT = 1f; }
            }

            // Nearest visible enemy.
            Player target = null; float best = 70f;
            Vector3 eye = me.EyePos;
            foreach (var p in m.Players)
            {
                if (p == me || !p.Alive) continue;
                float d = Vector3.Distance(p.Pos, me.Pos);
                if (d < best && m.Level.LineOfSight(eye, p.Pos + new Vector3(0, 1.2f, 0))) { best = d; target = p; }
            }

            // A new target takes a moment to notice.
            if (target == null) targetId = -1;
            else if (target.Id != targetId) { targetId = target.Id; aimTime = 0; NextShot(SpotMin, SpotMax); targetLast = target.Pos; }
            float targetSpeed = 0;
            Vector3 targetVel = Vector3.Zero;
            if (target != null && dt > 0) { targetVel = (target.Pos - targetLast) / dt; targetSpeed = targetVel.Length(); targetLast = target.Pos; }
            if (targetSpeed > 40f) targetVel = Vector3.Zero; // a respawn, not a run

            Vector3 moveDir = wander - me.Pos; moveDir.Y = 0;
            float wantYaw = Tuning.YawTo(moveDir);
            if (target != null)
            {
                Vector3 to = target.Pos + new Vector3(0, 1.2f, 0) - eye;
                wantYaw = Tuning.YawTo(to);
                me.Pitch = (float)Math.Atan2(to.Y, Math.Sqrt(to.X * to.X + to.Z * to.Z));
                float err = Math.Abs(MathHelper.WrapAngle(wantYaw - me.Yaw));
                if (best < 7f)
                {
                    // Close: get the shillelagh out and run at them.
                    me.Weapon = Weapon.Shillelagh;
                    moveDir = target.Pos - me.Pos; moveDir.Y = 0;
                    aimTime = 0;
                    if (best < 2.1f && swingCd <= 0 && err < 0.5f)
                    {
                        swingCd = R(0.7f, 1.1f);
                        m.HandleSwing(me, rng.NextDouble() < 0.8 ? target.Id : -1);
                    }
                }
                else if (me.RocketAmmo > 0 && best < 45f)
                {
                    // Rocket: lead the target and aim at its feet, so a miss still catches it in the blast.
                    me.Weapon = Weapon.Rocket;
                    aimTime += dt;
                    if (aimTime > reaction && err < 0.15f && m.Time - me.LastRocket > Tuning.RocketInterval)
                    {
                        float travel = best / Tuning.RocketSpeed;
                        Vector3 lead = target.Pos + new Vector3(targetVel.X, 0, targetVel.Z) * travel * R(0.6f, 1.1f);
                        Vector3 aim = lead + new Vector3(0, 0.25f, 0) - eye;
                        if (m.Level.LineOfSight(eye, lead + new Vector3(0, 0.25f, 0)))
                        {
                            aim.Normalize();
                            float spread = 0.02f;
                            aim += new Vector3(R(-spread, spread), R(-spread, spread) * 0.5f, R(-spread, spread));
                            m.FireRocket(me, eye, aim);
                        }
                        aimTime = 0; NextShot(0.9f, 1.6f);
                    }
                }
                else if (me.SmgAmmo > 0 && best < 28f)
                {
                    // Mid range with the SMG: short bursts, and the spray does the rest.
                    me.Weapon = Weapon.Smg;
                    aimTime += dt; burstCd -= dt;
                    if (burstLeft == 0 && aimTime > reaction && err < 0.2f) burstLeft = rng.Next(4, 9);
                    if (burstLeft > 0 && burstCd <= 0)
                    {
                        burstCd = Tuning.SmgInterval * 1.2f;
                        Vector3 aim = target.Pos + new Vector3(0, 1.1f, 0) - eye;
                        aim.Normalize();
                        float spread = (Tuning.SmgSpread * 1.6f + 0.0015f * best) * (1 + Math.Min(targetSpeed, 12f) / 12f * 0.6f);
                        aim += new Vector3(R(-spread, spread), R(-spread, spread) * 0.8f, R(-spread, spread));
                        aim.Normalize();
                        Player hit = Hitbox.Trace(m.Level, m.Players, me.Id, eye, aim, false, out HitZone zone, out Vector3 end);
                        m.HandleShot(me, eye, end, hit?.Id ?? -1, zone, Weapon.Smg);
                        if (--burstLeft == 0) { aimTime = 0; NextShot(0.35f, 0.8f); }
                    }
                }
                else
                {
                    me.Weapon = Weapon.Rifle;
                    aimTime += dt;
                    if (loaded && aimTime > reaction && err < 0.15f)
                    {
                        // Aim at the chest. Only a lined-up shot goes for the head, and a moving target is harder to hit.
                        bool head = rng.NextDouble() < (careful ? CarefulHead : RushedHead);
                        // A rushed shot aims at the middle of the body, so a stray one rarely lands on the head.
                        Vector3 aim = target.Pos + new Vector3(0, head ? 1.62f : careful ? 1.2f : 1.0f, 0) - eye;
                        aim.Normalize();
                        float spread = (0.03f + 0.0006f * best) * (careful ? 0.75f : 1.15f) * (1 + Math.Min(targetSpeed, 12f) / 12f * 0.6f);
                        // Misses mostly go sideways (tracking a strafing target), less up and down.
                        aim += new Vector3(R(-spread, spread), R(-spread, spread) * 0.6f, R(-spread, spread));
                        aim.Normalize();
                        Player hit = Hitbox.Trace(m.Level, m.Players, me.Id, eye, aim, false, out HitZone zone, out Vector3 end);
                        m.HandleShot(me, eye, end, hit?.Id ?? -1, zone);
                        loaded = false; reload = Tuning.ReloadTime + R(0.2f, 0.9f);
                        aimTime = 0; NextShot(NextMin, NextMax);
                    }
                }
            }
            else { aimTime = 0; me.Pitch *= 0.9f; me.Weapon = Weapon.Rifle; }

            // Turn toward where we want to look, at a limited rate.
            float diff = MathHelper.WrapAngle(wantYaw - me.Yaw);
            me.Yaw = MathHelper.WrapAngle(me.Yaw + MathHelper.Clamp(diff, -TurnRate * dt, TurnRate * dt));

            if (moveDir.LengthSquared() > 0.01f)
            {
                moveDir.Normalize();
                inp.Fwd = Vector3.Dot(moveDir, Tuning.Forward(me.Yaw));
                // Strafing only in a fight; on the way to a pickup it would push them off ramps.
                inp.Right = Vector3.Dot(moveDir, Tuning.Right(me.Yaw)) + (target != null ? strafe * 0.7f : 0);
            }
            if (jumpTimer <= 0) { inp.Jump = true; inp.JumpPressed = true; jumpTimer = R(1.2f, 5f); }
            if (me.Mover != null && me.Mover.Boots > 0) UseBoots(m.Level, me, target, best, ref inp, dt);
            else flyState = 0;
            inp.Yaw = me.Yaw;
            return inp;
        }
    }
}
