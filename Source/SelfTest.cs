using System;
using System.Threading;
using Microsoft.Xna.Framework;

namespace PineappleMadhouse
{
    /// <summary>Headless checks of the rules, movement, bots and networking. Run with --selftest.</summary>
    public static class SelfTest
    {
        static int failures;
        static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "  ok    " : "  FAIL  ") + what);
            if (!ok) failures++;
        }

        static Mover Walk(Level lvl, Vector3 start, float yaw, float seconds, bool jump = false)
        {
            var m = new Mover(); m.Reset(start);
            for (int i = 0; i < seconds * 120; i++) m.Step(lvl, new MoveInput { Fwd = 1, Yaw = yaw, Jump = jump }, 1f / 120f);
            return m;
        }

        public static int Run()
        {
            var lvl = new Level();
            Console.WriteLine("Level");
            bool spawnsOk = true;
            foreach (var s in lvl.Spawns) if (lvl.Collides(s.Pos) || Math.Abs(lvl.FloorBelow(s.Pos)) > 0.01f || lvl.RampHeight(s.Pos.X, s.Pos.Z, 0) > 0) spawnsOk = false;
            Check(lvl.Spawns.Count == 8 && spawnsOk, "8 spawn points, all on open floor");
            Check(lvl.LineOfSight(new Vector3(10, 1, 0), new Vector3(-10, 1, 0)), "centre tunnel is see-through");
            Check(!lvl.LineOfSight(new Vector3(10, 1, 4), new Vector3(-10, 1, 4)), "centre pillars block shots");
            Check(!lvl.LineOfSight(new Vector3(12, 0.5f, 4), new Vector3(7, 0.5f, 4)), "ramps block shots");

            Console.WriteLine("Maps");
            Check(lvl.Boxes.Count == 38 && lvl.Barrels.Count == 8 && lvl.Ramps.Count == 8 && lvl.Pads.Count == 4 && lvl.Decor.Count == 21,
                $"built-in map expands four ways, centre pieces kept once ({lvl.Boxes.Count} boxes, {lvl.Barrels.Count} barrels, {lvl.Ramps.Count} ramps, {lvl.Pads.Count} pads, {lvl.Decor.Count} decor)");
            var mad = MapData.Madhouse();
            var back = MapData.FromJson(mad.ToJson());
            Check(back.ToJson() == mad.ToJson() && back.Pieces.Count == mad.Pieces.Count && back.Symmetry == Symmetry.Rotate4, "a map survives being saved and loaded");
            var again = new Level(MapData.Unpack(mad.Pack()));
            bool same = again.Boxes.Count == lvl.Boxes.Count && again.Spawns.Count == lvl.Spawns.Count;
            for (int i = 0; same && i < lvl.Boxes.Count; i++) same = again.Boxes[i].Min == lvl.Boxes[i].Min && again.Boxes[i].Max == lvl.Boxes[i].Max && again.Boxes[i].Tile == lvl.Boxes[i].Tile;
            Check(same, $"the packed map a host sends rebuilds the same level ({mad.Pack().Length} bytes)");
            var one = new MapData { Symmetry = Symmetry.Mirror };
            one.Pieces.Add(new Piece { Type = PieceType.Ramp, Min = new Vector3(4, 0, 2), Max = new Vector3(8, 2, 6), Dir = 0 });
            one.Pieces.Add(new Piece { Type = PieceType.Box, Min = new Vector3(-2, 0, 10), Max = new Vector3(2, 1, 12) });
            var ml = new Level(one);
            Check(ml.Ramps.Count == 2 && ml.Ramps[1].MinX == -8 && ml.Ramps[1].MaxX == -4 && ml.Ramps[1].Dir == 2, "mirror symmetry flips a ramp to the other side, rising the other way");
            Check(ml.Boxes.Count == 6, "a box centred on the mirror line is not doubled");
            one.Symmetry = Symmetry.Mirror4;
            Check(new Level(one).Ramps.Count == 4 && new Level(one).Boxes.Count == 7, "mirroring both ways makes four copies");
            one.Symmetry = Symmetry.Rotate2;
            ml = new Level(one);
            Check(ml.Ramps.Count == 2 && ml.Ramps[1].MinX == -8 && ml.Ramps[1].MinZ == -6 && ml.Ramps[1].Dir == 2, "two-way rotation puts the copy diagonally opposite");
            Check(ml.Spawns.Count == 1, "a map with no spawns still gets one so a match can start");
            Check(lvl.Pickups.Count == 7 && lvl.Pickups.FindAll(p => p.Kind == Tuning.PickupArmor).Count == 4 && lvl.Pickups[0].Pos == Vector3.Zero && lvl.Pickups[0].Kind == Tuning.PickupSmg
                && lvl.Pickups[1].Pos == new Vector3(0, 3, 0) && lvl.Pickups[1].Kind == Tuning.PickupBoots
                && lvl.Pickups[2].Kind == Tuning.PickupRocket && lvl.Pickups[2].Pos.Y > 10
                && back.Pieces.FindAll(p => p.Type == PieceType.Pickup).Count == 4, "the built-in map has an SMG under the platform, rocket boots on top, a rocket launcher up high and armor on each walkway, and they save and load");
            Check(MapData.FromJson("{\"pieces\":[{\"type\":\"pickup\",\"kind\":\"smg\",\"pos\":[3,0,3]},{\"type\":\"pickup\",\"kind\":\"railgun\",\"pos\":[0,0,0]}]}").Pieces.Count == 1,
                "a pickup this version does not know is skipped");
            Check(MapData.FromJson("{\"pieces\":[{\"type\":\"wat\"},{\"type\":\"box\",\"min\":[0,0,0],\"max\":[1,1,1],\"tile\":\"nope\"},7]}").Pieces.Count == 1, "unknown pieces in a map file are skipped, not fatal");
            var huge = new System.Text.StringBuilder("{\"size\":24,\"pieces\":[");
            for (int i = 0; i < 1500; i++) huge.Append("{\"type\":\"box\",\"min\":[" + (i % 40) + ",0," + (i / 40) + "],\"max\":[" + (i % 40 + 0.5) + ",1," + (i / 40 + 0.5) + "]},");
            huge.Append("{\"type\":\"box\",\"min\":[0,0,0],\"max\":[1,1,1]}]}");
            Check(MapData.FromJson(huge.ToString()).Pieces.Count == MapData.MaxPieces, $"a map file with too many pieces is cut to {MapData.MaxPieces}");
            var wild = MapData.FromJson("{\"size\":20,\"pieces\":[{\"type\":\"spawn\",\"pos\":[500,0,-900]},{\"type\":\"box\",\"min\":[0,0,0],\"max\":[1e30,1,1]}]}");
            Check(Math.Abs(wild.Pieces[0].Pos.X) < 20 && Math.Abs(wild.Pieces[0].Pos.Z) < 20 && wild.Pieces[1].Max.X <= 20 + MapData.Slack,
                "spawns outside the arena are pulled inside the walls, and runaway boxes are reined in");
            bool bombStopped = false;
            try { MapData.Unpack(Deflate(new string(' ', 3_000_000))); } catch (FormatException) { bombStopped = true; }
            Check(bombStopped, "a map that inflates to megabytes is refused instead of eating memory");
            bool junkStopped = false;
            try { MapData.Unpack(new byte[] { 1, 2, 3, 4, 5, 250, 251 }); } catch (Exception) { junkStopped = true; }
            Check(junkStopped, "garbage map bytes throw (the guest turns that into a clear error)");
            Check(GameVersion.MismatchMessage("0.2.1", "0.2.0").Contains("YOUR GAME IS OUT OF DATE") && GameVersion.MismatchMessage("0.2.0", "0.2.1").Contains("HOST NEEDS TO RESTART")
                && GameVersion.Compare("0.10.0", "0.9.0") > 0, "a version mismatch says which side has to update");

            Console.WriteLine("Movement");
            var m = Walk(lvl, new Vector3(13.5f, 0, 4), MathHelper.PiOver2, 1.3f);
            Check(Math.Abs(m.Pos.Y - 3) < 0.01f && m.Pos.X < 5, $"walk up the ramp onto the centre platform (ended at {m.Pos})");
            m = Walk(lvl, new Vector3(12, 0, 0), MathHelper.PiOver2, 3f);
            Check(Math.Abs(m.Pos.Y) < 0.01f && m.Pos.X < -6, $"run through the centre tunnel (ended at {m.Pos})");
            m = Walk(lvl, new Vector3(22, 0, 17.5f), 0, 3f);
            Check(Math.Abs(m.Pos.Y - 3) < 0.01f && m.Pos.Z < 9, $"walk up onto the side walkway (ended at {m.Pos})");
            m = Walk(lvl, new Vector3(22, 0, -12), MathHelper.Pi, 1.5f);
            Check(Math.Abs(m.Pos.Y) < 0.01f && m.Pos.Z > -9 && m.Pos.Z < 10, $"enter the side tunnel, stopped by its far end (ended at {m.Pos})");
            m = Walk(lvl, new Vector3(0, 0, 10), 0, 4f);
            Check(m.Pos.Z < -20 && m.Pos.Z > -24 && m.Pos.Y < 0.01f, $"outer wall stops you (ended at {m.Pos})");
            m = new Mover(); m.Reset(new Vector3(21.5f, 0, 21.5f));
            float peak = 0;
            for (int i = 0; i < 240; i++) { m.Step(lvl, new MoveInput(), 1f / 120f); peak = Math.Max(peak, m.Pos.Y); }
            Check(peak > 3.5f, $"jump pad launches you (peak {peak:0.0} m)");
            m = new Mover(); m.Reset(new Vector3(-20, 0, 0)); float top = 0;
            for (int i = 0; i < 1200; i++)
            {
                // Bunny hop while air strafing in a gentle curve.
                float yaw = -MathHelper.PiOver2 + (float)Math.Sin(i / 60f) * 0.5f;
                m.Step(lvl, new MoveInput { Fwd = m.Grounded || i < 60 ? 1 : 0, Right = Math.Cos(i / 60f) > 0 ? -1 : 1, Yaw = yaw, Jump = i > 60 }, 1f / 120f);
                top = Math.Max(top, m.HorizSpeed);
            }
            Check(top > Tuning.GroundSpeed * 1.15f, $"bunny hopping builds speed past the run speed ({top:0.0} vs {Tuning.GroundSpeed:0.0} m/s)");

            Console.WriteLine("Damage rules");
            Check(Kills(HitZone.Head) == 1, "rifle: 1 headshot kills");
            Check(Kills(HitZone.Chest) == 2, "rifle: 2 chest shots kill");
            Check(Kills(HitZone.Limb) == 4, "rifle: 4 shots anywhere else kill");
            Check(Bonks(false) == 2, "shillelagh: 2 hits from the front kill");
            Check(Bonks(true) == 1, "shillelagh: 1 hit from behind kills");
            Check(Hitbox.RayTest(Vector3.Zero, new Vector3(0, 1.62f, 5), -Vector3.UnitZ, out _) == HitZone.Head
               && Hitbox.RayTest(Vector3.Zero, new Vector3(0, 1.2f, 5), -Vector3.UnitZ, out _) == HitZone.Chest
               && Hitbox.RayTest(Vector3.Zero, new Vector3(0, 0.4f, 5), -Vector3.UnitZ, out _) == HitZone.Limb
               && Hitbox.RayTest(Vector3.Zero, new Vector3(0, 2.2f, 5), -Vector3.UnitZ, out _) == HitZone.None, "hit zones: head, chest, limb, miss");

            Console.WriteLine("Pickups and the SMG");
            Check(SmgKills(HitZone.Head) == 4 && SmgKills(HitZone.Chest) == 6 && SmgKills(HitZone.Limb) == 9, $"smg: 4 headshots, 6 to the chest or 9 anywhere else kill ({SmgKills(HitZone.Head)}, {SmgKills(HitZone.Chest)}, {SmgKills(HitZone.Limb)})");
            {
                var pm = Duel(out Player a, out Player v);
                pm.HandleShot(a, a.EyePos, v.Pos + new Vector3(0, 1.2f, 0), v.Id, HitZone.Chest, Weapon.Smg);
                Check(v.Health == 100, "no SMG shots without picking one up first");
                a.Pos = new Vector3(0.5f, 0, -0.4f); pm.Tick(0.01f);
                bool evt = pm.Events.Exists(e => e.Type == EvType.Pickup && e.A == a.Id); pm.Events.Clear();
                Check(evt && a.SmgAmmo == Tuning.SmgMag + Tuning.SmgSpare && (pm.PickupsUp & 1) == 0, $"walking over the pickup hands over the SMG with {Tuning.SmgMag + Tuning.SmgSpare} rounds and takes it off the floor");
                pm.Tick(Tuning.PickupRespawn - 1); Check((pm.PickupsUp & 1) == 0 && a.SmgAmmo == Tuning.SmgMag + Tuning.SmgSpare, "standing on a taken pickup gives nothing more");
                a.Pos = new Vector3(0, 0, 12); pm.Tick(1.1f); Check((pm.PickupsUp & 1) == 1, $"the pickup comes back after {Tuning.PickupRespawn} s");
                int fired = 0; v.Pos = new Vector3(0, 0, -30);
                for (int i = 0; i < 120; i++) { int had = pm.Events.Count; pm.HandleShot(a, a.EyePos, a.EyePos + Vector3.Forward * 5, -1, HitZone.None, Weapon.Smg); if (pm.Events.Count > had) fired++; }
                Check(fired == Tuning.SmgMag + Tuning.SmgSpare && a.SmgAmmo == 0, $"the host stops counting SMG shots when the ammo runs out ({fired} fired)");
                a.SmgAmmo = 50; v.Pos = new Vector3(0, 0, 10);
                for (int i = 0; i < 3; i++) { pm.Tick(Tuning.ReloadTime); pm.HandleShot(v, v.EyePos, a.Pos + new Vector3(0, 1.2f, 0), a.Id, HitZone.Chest); }
                Check(!a.Alive && a.SmgAmmo == 0, "dying drops the SMG");
            }

            Console.WriteLine("Rocket launcher");
            {
                var pm = Duel(out Player a, out Player v);
                Player Fly(Match mt, Player shooter, Vector3 at)
                {
                    mt.Tick(Tuning.RocketInterval);
                    bool fired = mt.FireRocket(shooter, shooter.EyePos, at - shooter.EyePos);
                    for (int i = 0; i < 240 && mt.Rockets.Count > 0; i++) mt.Tick(1f / 120f);
                    return fired ? shooter : null;
                }
                Check(!pm.FireRocket(a, a.EyePos, -Vector3.UnitZ), "no rockets without picking up the launcher");
                a.RocketAmmo = Tuning.Rockets;
                pm.Events.Clear();
                Fly(pm, a, v.Pos + new Vector3(0, 1.1f, 0));
                var kill = pm.Events.Find(e => e.Type == EvType.Kill);
                Check(!v.Alive && kill.Kind == (byte)KillKind.Rocket && pm.Events.Exists(e => e.Type == EvType.Explode), "a direct rocket hit kills outright and explodes");
                pm.Tick(Tuning.RespawnTime + 0.1f); v.Pos = new Vector3(0, 0, 4); v.Health = 100;
                Fly(pm, a, new Vector3(1.5f, 0, 5));
                int expect = Tuning.BlastDamage(Vector3.Distance(new Vector3(1.5f, 0, 5), new Vector3(0, 1.1f, 4)));
                Check(v.Alive && v.Health < 100 && Math.Abs(100 - v.Health - expect) <= 6 && a.Health == 100, $"a near miss does splash damage ({100 - v.Health}, about {expect} expected), and none to the shooter");
                v.Health = 100; v.Pos = new Vector3(0, 0, -10);
                Fly(pm, a, a.Pos + new Vector3(0.5f, 0, -1));
                Check(a.Health == 100 && a.RocketAmmo == 0, "your own rocket at your feet doesn't hurt you; the launcher holds 3 rockets");
                Check(Fly(pm, a, v.Pos) == null, "a fourth rocket isn't fired");
                Check(Tuning.BlastKick(new Vector3(0, 0, 0), new Vector3(1, 0, 0)).Y > 3 && Tuning.BlastKick(Vector3.Zero, new Vector3(10, 0, 0)) == Vector3.Zero, "the blast shoves players near it up and away, and nobody far off");
                v.RocketAmmo = 2; v.Pos = new Vector3(0, 0, 10); a.RocketAmmo = 1;
                Fly(pm, a, v.Pos + new Vector3(0, 1.1f, 0));
                var rd = pm.Drops.Find(d => d.Kind == Tuning.PickupRocket);
                Check(!v.Alive && rd != null && rd.Ammo == 2, "a dropped launcher keeps its rockets");
            }

            Console.WriteLine("Exploding barrels");
            {
                // Two barrels side by side, players near them.
                var bm = new MapData { Symmetry = Symmetry.None };
                bm.Pieces.Add(new Piece { Type = PieceType.Spawn, Pos = new Vector3(0, 0, 15) });
                bm.Pieces.Add(new Piece { Type = PieceType.Barrel, Pos = new Vector3(0, 0, 0) });
                bm.Pieces.Add(new Piece { Type = PieceType.Barrel, Pos = new Vector3(2.5f, 0, 0) });
                bm.Pieces.Add(new Piece { Type = PieceType.Barrel, Pos = new Vector3(15, 0, 0) });
                var bl = new Level(MapData.FromJson(bm.ToJson()));
                Check(bl.Barrels.Count == 3, "barrels save and load in map files");
                Check(bl.Collides(new Vector3(0, 0, 0.3f)) && Math.Abs(bl.FloorBelow(new Vector3(0, 2, 0)) - Level.BarrelH) < 0.01f, "barrels are solid, and you can stand on one");
                Check(!bl.LineOfSight(new Vector3(0, 0.6f, -5), new Vector3(0, 0.6f, 5)), "barrels block shots");
                var mt = new Match(bl, 3);
                Player a = mt.AddPlayer("A", false), v = mt.AddPlayer("V", false), far = mt.AddPlayer("F", false);
                a.Pos = new Vector3(0, 0, 12); v.Pos = new Vector3(4.6f, 0, 0.8f); far.Pos = new Vector3(-8, 0, 0);
                Vector3 eye = a.EyePos, aimAt = new Vector3(0, 0.6f, 0);
                Hitbox.Trace(bl, mt.Players, a.Id, eye, Vector3.Normalize(aimAt - eye), false, out _, out Vector3 end);
                mt.HandleShot(a, eye, end, -1, HitZone.None);
                mt.Tick(0.05f);
                Check(!bl.BarrelUp[0], "one rifle round sets a barrel off");
                Check(bl.BarrelUp[1], "the barrel next to it hasn't gone yet...");
                mt.Tick(0.3f);
                Check(!bl.BarrelUp[1] && bl.BarrelUp[2], "...but goes a moment later in a chain, while one far off stays");
                var kill = mt.Events.Find(e => e.Type == EvType.Kill);
                Check(v.Health < 100 && far.Health == 100 && a.Health == 100, $"the chained blast hurts someone near it ({100 - v.Health + (v.Alive ? 0 : 100)} damage) and nobody far away");
                mt.Tick(Tuning.BarrelRespawn + 0.1f);
                Check(bl.BarrelUp[0] && bl.BarrelUp[1], $"barrels come back after {Tuning.BarrelRespawn} s");
                a.SmgAmmo = 10; int sprays = 0;
                while (bl.BarrelUp[2] && sprays < 5)
                {
                    Vector3 to = new Vector3(15, 0.6f, 0.45f);
                    mt.HandleShot(a, a.EyePos, to, -1, HitZone.None, Weapon.Smg); sprays++; mt.Tick(0.05f);
                }
                Check(!bl.BarrelUp[2] && sprays == 3, $"three SMG rounds set one off ({sprays})");
                v.Pos = new Vector3(1.2f, 0, -1.5f); v.Health = 100; v.Alive = true; v.Armor = 0;
                a.RocketAmmo = 1; mt.Tick(Tuning.RocketInterval);
                mt.FireRocket(a, a.EyePos, new Vector3(0, 0.6f, 0) - a.EyePos);
                for (int i = 0; i < 120; i++) mt.Tick(1f / 60f);
                Check(!bl.BarrelUp[0] && !bl.BarrelUp[1] && (!v.Alive || v.Health < 100), "a rocket sets barrels off too");
            }

            Console.WriteLine("Body armor");
            {
                var pm = Duel(out Player a, out Player v);
                v.Pos = new Vector3(22, 3, 0); pm.Tick(0.01f);
                Check(v.Armor == 100 && pm.Events.Exists(e => e.Type == EvType.Pickup && e.Kind == Tuning.PickupArmor), "walking over the armor gives 100 armor");
                v.Pos = new Vector3(0, 0, 10);
                for (int i = 0; i < 2; i++) { pm.Tick(Tuning.ReloadTime); pm.HandleShot(a, a.EyePos, v.Pos + new Vector3(0, 1.2f, 0), v.Id, HitZone.Chest); }
                Check(v.Alive && v.Armor == 0 && v.Health == 100, "it soaks up damage before health: two chest shots only strip it");
                Check(Kills(HitZone.Chest) == 2, "without armor two chest shots still kill");
                v.Armor = 100; pm.Tick(Tuning.ReloadTime); pm.HandleShot(a, a.EyePos, v.Pos + new Vector3(0, 1.6f, 0), v.Id, HitZone.Head);
                Check(!v.Alive, "a rifle headshot kills through armor");
                pm.Tick(Tuning.RespawnTime + 0.1f); v.Pos = new Vector3(0, 0, 10); v.Armor = 100;
                a.SmgAmmo = 10; pm.HandleShot(a, a.EyePos, v.Pos, v.Id, HitZone.Head, Weapon.Smg);
                Check(v.Alive && v.Armor == 100 - Tuning.SmgHead && v.Health == 100, "SMG headshots are soaked by armor like any other SMG hit");
                a.RocketAmmo = 1; v.Armor = 100; pm.Tick(Tuning.RocketInterval);
                pm.FireRocket(a, a.EyePos, v.Pos + new Vector3(0, 1.1f, 0) - a.EyePos);
                for (int i = 0; i < 240 && pm.Rockets.Count > 0; i++) pm.Tick(1f / 120f);
                Check(!v.Alive, "a direct rocket hit kills through armor");
                Check(v.Armor == 0, "armor is gone after dying");
            }

            Console.WriteLine("Rocket boots");
            {
                var bm = new Mover(); bm.Reset(new Vector3(-20, 0, 0)); bm.GiveBoots();
                float boostTime = 0, minSpeed = 99;
                for (int i = 0; i < 6 * 120; i++)
                {
                    bm.Step(lvl, new MoveInput { Fwd = 1, Yaw = -MathHelper.PiOver2, DashHeld = true }, 1f / 120f);
                    if (bm.Thrusting) { boostTime += 1f / 120f; minSpeed = Math.Min(minSpeed, bm.HorizSpeed); }
                    if (bm.Pos.X > 15) bm.Pos.X = -20; // keep running down the middle tunnel
                }
                Check(Math.Abs(boostTime - Tuning.BootsFuel) < 0.05f && minSpeed >= Tuning.BoostSpeed - 0.01f, $"holding shift boosts at {Tuning.BoostSpeed} m/s for the {Tuning.BootsFuel} s of fuel ({boostTime:0.00} s, slowest {minSpeed:0.0} m/s)");
                for (int i = 0; i < 3 * 120; i++) bm.Step(lvl, new MoveInput { Yaw = 0 }, 1f / 120f);
                Check(bm.Fuel >= Tuning.BootsFuel - 0.01f, "the fuel tops back up on the ground");

                bm.Reset(new Vector3(-12, 0, 0)); bm.GiveBoots();
                float peakY = 0;
                for (int i = 0; i < 5 * 120; i++)
                {
                    bool press = i == 0 || i == 30; // jump, then press again in mid air and hold
                    bm.Step(lvl, new MoveInput { Yaw = 0, Jump = true, JumpPressed = press }, 1f / 120f);
                    peakY = Math.Max(peakY, bm.Pos.Y);
                }
                Check(peakY > 20, $"double jump and hold space flies you up (peak {peakY:0.0} m; a plain double jump peaks near 3 m)");
                bool stayed = Math.Abs(bm.Pos.X) < 24 && Math.Abs(bm.Pos.Z) < 24;
                bm.Reset(new Vector3(-22, 0, 0)); bm.GiveBoots();
                for (int i = 0; i < 6 * 120; i++) bm.Step(lvl, new MoveInput { Yaw = MathHelper.PiOver2, Fwd = 1, Jump = true, JumpPressed = i == 0 || i == 30, DashHeld = i > 200 }, 1f / 120f);
                Check(stayed && Math.Abs(bm.Pos.X) < 24 && Math.Abs(bm.Pos.Z) < 24, $"flying over the outer wall is stopped by an invisible barrier (ended at {bm.Pos})");
                bm.Reset(Vector3.Zero); bm.GiveBoots();
                for (int i = 0; i < 31 * 10; i++) bm.Step(lvl, new MoveInput(), 0.1f);
                Check(bm.Boots == 0, $"the boots wear off after {Tuning.BootsTime} s");

                var pm = Duel(out Player a, out Player v);
                a.Pos = new Vector3(0.3f, 3, 0.3f); pm.Tick(0.01f);
                Check(a.Boots && a.BootsLeft > Tuning.BootsTime - 0.1f && a.SmgAmmo == 0 && (pm.PickupsUp & 2) == 0, "grabbing the boots on the platform puts them on (and not the SMG below)");
                a.Pos = new Vector3(0, 0, 12); pm.Tick(Tuning.BootsTime); Check(!a.Boots, "the host takes them off again after 30 s");
            }

            Console.WriteLine("Dropping pickups");
            {
                var pm = Duel(out Player a, out Player v);
                v.SmgAmmo = 47; v.BootsLeft = 12; v.Boots = true;
                for (int i = 0; i < 2; i++) { pm.Tick(Tuning.ReloadTime); pm.HandleShot(a, a.EyePos, v.Pos + new Vector3(0, 1.2f, 0), v.Id, HitZone.Chest); }
                var smgDrop = pm.Drops.Find(d => d.Kind == Tuning.PickupSmg); var bootDrop = pm.Drops.Find(d => d.Kind == Tuning.PickupBoots);
                Check(!v.Alive && pm.Drops.Count == 2 && smgDrop != null && smgDrop.Ammo == 47 && bootDrop != null && Math.Abs(bootDrop.TimeLeft - (12 - 2 * Tuning.ReloadTime)) < 0.01f
                    && Math.Abs(smgDrop.Pos.Y) < 0.01f && Vector3.Distance(smgDrop.Pos, new Vector3(0, 0, 10)) < 1,
                    "dying drops the SMG with its 47 rounds and the boots with the seconds they had left, where you fell");
                pm.Events.Clear();
                a.Pos = smgDrop.Pos; pm.Tick(0.01f);
                var got = pm.Events.Find(e => e.Type == EvType.Pickup);
                Check(a.SmgAmmo == 47 && got.A == a.Id && (int)got.P2.X == 47 && pm.Drops.Count == 1, "picking the dropped SMG up gives its 47 rounds, and tells the player so");
                a.Pos = new Vector3(0, 0, 20); pm.Tick(6);
                Check(pm.Drops.Count == 1 && pm.Drops[0].TimeLeft < 6.1f, "dropped boots keep counting down on the floor");
                pm.Tick(4);
                Check(pm.Drops.Count == 0, "and vanish when their time runs out");
                a.SmgAmmo = 80; v.Pos = new Vector3(5, 0, 5);
                pm.Drops.Add(new Drop { Kind = Tuning.PickupSmg, Pos = new Vector3(0, 0, 20), Ammo = 30 }); pm.Tick(0.01f);
                Check(a.SmgAmmo == Tuning.SmgMag + Tuning.SmgSpare, "an SMG picked up on top of yours tops up your rounds, to a full load at most");
            }

            Console.WriteLine("Bots");
            {
                // One bot alone in the arena should go and get both pickups: the SMG under the platform and the boots on top.
                var solo = new Match(lvl, 99);
                var sb = solo.AddBot();
                sb.Pos = new Vector3(15, 0, 15); sb.Mover.Reset(sb.Pos);
                float gotSmg = -1, gotBoots = -1, flew = 0;
                for (int i = 0; i < 60 * 60 && (gotSmg < 0 || gotBoots < 0); i++)
                {
                    solo.Tick(1f / 60f);
                    if (sb.Thrust && !sb.Mover.Grounded) flew += 1f / 60f;
                    foreach (var e in solo.Events) if (e.Type == EvType.Pickup) { if (e.Kind == Tuning.PickupBoots) gotBoots = solo.Time; else gotSmg = solo.Time; }
                    solo.Events.Clear();
                }
                Check(gotSmg > 0 && gotBoots > 0 && gotBoots < 25, $"a bot on its own goes and gets the SMG ({gotSmg:0.0} s) and the boots on the platform ({gotBoots:0.0} s)");
                // Bots with boots fly up to pickups that are overhead.
                var flyer = new Match(lvl, 5);
                var fb = flyer.AddBot(); fb.Pos = new Vector3(3, 0, -9); fb.Mover.Reset(fb.Pos);
                flyer.PickupTimer[0] = 1000; // only the boots on top are up for grabs
                fb.BootsLeft = 20; fb.Boots = true; fb.Mover.GiveBoots(20); fb.SmgAmmo = 90;
                fb.BootsLeft = 5; // wants a fresh pair
                float reached = -1;
                for (int i = 0; i < 60 * 20 && reached < 0; i++)
                {
                    flyer.Tick(1f / 60f);
                    foreach (var e in flyer.Events) if (e.Type == EvType.Pickup && e.Kind == Tuning.PickupBoots) reached = flyer.Time;
                    flyer.Events.Clear();
                }
                Check(reached > 0 && reached < 10, $"a bot with rocket boots reaches the boots on top of the platform ({reached:0.0} s)");
            }
            var match = new Match(lvl, 1234);
            for (int i = 0; i < 9; i++) match.AddBot();
            Check(match.Players.Count == 8, "bots stop at 8 players");
            bool sane = true; int shots = 0, swings = 0, heads = 0, rifleKills = 0, smgShots = 0, grabs = 0, bootsGrabs = 0, rocketShots = 0, blasts = 0;
            for (int i = 0; i < 60 * 240; i++)
            {
                match.Tick(1f / 60f);
                foreach (var e in match.Events) { if (e.Type == EvType.Shot && e.Kind == (byte)Weapon.Smg) smgShots++; else if (e.Type == EvType.Shot && e.Kind == (byte)Weapon.Rocket) rocketShots++; else if (e.Type == EvType.Shot) shots++;
                    if (e.Type == EvType.Explode) blasts++; if (e.Type == EvType.Swing) swings++;
                    if (e.Type == EvType.Pickup) { if (e.Kind == Tuning.PickupBoots) bootsGrabs++; else grabs++; }
                    if (e.Type == EvType.Kill && e.Kind == (byte)KillKind.Headshot) { heads++; rifleKills++; }
                    if (e.Type == EvType.Kill && e.Kind == (byte)KillKind.Rifle) rifleKills++; }
                match.Events.Clear();
                foreach (var p in match.Players)
                    if (!NetX.Finite(p.Pos) || Math.Abs(p.Pos.X) > 24 || Math.Abs(p.Pos.Z) > 24 || p.Pos.Y < -0.01f || p.Pos.Y > 80) sane = false;
            }
            int kills = 0; foreach (var p in match.Players) kills += p.Kills;
            Check(sane, "bots stay inside the arena for 4 minutes");
            Check(shots > 20 && swings > 0 && kills > 3, $"bots fight each other ({shots} shots, {swings} swings, {kills} kills)");
            float headShare = shots == 0 ? 0 : heads / (float)shots;
            Check(grabs > 0 && smgShots > 0, $"bots pick up the SMG and use it ({grabs} pickups, {smgShots} SMG shots)");
            Check(bootsGrabs > 0, $"bots pick up rocket boots ({bootsGrabs} times)");
            Check(rocketShots > 0 && blasts >= rocketShots - 3, $"bots fly up for the rocket launcher and fire it ({rocketShots} rockets, {blasts} blasts)");
            Check(headShare < 0.1f, $"bots rarely headshot ({heads} headshots from {shots} shots, {headShare:P0}; 0.2.0 bots: 18%)");
            match.EndGame(); int before = shots; match.Tick(1); Check(match.Ended, "end game stops the match");
            match.Restart(); kills = 0; foreach (var p in match.Players) kills += p.Kills;
            Check(!match.Ended && kills == 0, "new game clears the scoreboard");

            Console.WriteLine("Shipped maps");
            string[] shipped = System.IO.Directory.Exists(MapLibrary.BundledDir) ? System.IO.Directory.GetFiles(MapLibrary.BundledDir, "*.json") : new string[0];
            Check(shipped.Length > 0, $"maps ship with the game ({shipped.Length} in {MapLibrary.BundledDir})");
            foreach (var f in shipped)
            {
                var md = MapData.FromJson(System.IO.File.ReadAllText(f));
                var ml2 = new Level(md);
                string nm = System.IO.Path.GetFileName(f);
                var badSpawns = new System.Collections.Generic.List<string>();
                foreach (var s in ml2.Spawns) if (ml2.Collides(s.Pos) || Math.Abs(ml2.FloorBelow(s.Pos) - s.Pos.Y) > 0.05f) badSpawns.Add(s.Pos.ToString());
                Check(ml2.Spawns.Count >= 8 && badSpawns.Count == 0, $"{nm}: {ml2.Spawns.Count} spawns, all standing on a floor in the open {string.Join(" ", badSpawns)}");
                var badPicks = new System.Collections.Generic.List<string>();
                foreach (var pk in ml2.Pickups) if (ml2.Collides(pk.Pos) || pk.Pos.Y - ml2.FloorBelow(pk.Pos) > 0.6f) badPicks.Add(pk.Pos.ToString());
                Check(ml2.Pickups.Count > 0 && badPicks.Count == 0, $"{nm}: {ml2.Pickups.Count} pickups, all with room to stand on them {string.Join(" ", badPicks)}");
                var bm = new Match(ml2, 77);
                for (int i = 0; i < 8; i++) bm.AddBot();
                bool inside = true; int bgrabs = 0, bkills = 0; float lim = md.Size + 0.01f;
                for (int i = 0; i < 60 * 180; i++)
                {
                    bm.Tick(1f / 60f);
                    foreach (var e in bm.Events) if (e.Type == EvType.Pickup) bgrabs++;
                    bm.Events.Clear();
                    foreach (var p in bm.Players)
                        if (!NetX.Finite(p.Pos) || Math.Abs(p.Pos.X) > lim || Math.Abs(p.Pos.Z) > lim || p.Pos.Y < -0.01f || p.Pos.Y > 80) inside = false;
                }
                foreach (var p in bm.Players) bkills += p.Kills;
                Check(inside && bkills > 0 && bgrabs > 0, $"{nm}: 8 bots stay inside for 3 minutes, fight and grab pickups ({bkills} kills, {bgrabs} pickups)");
            }

            Console.WriteLine("Settings");
            string setPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pm-settings-" + Guid.NewGuid().ToString("N") + ".json");
            new Settings { Name = "Duck Norris", Address = "10.0.0.7", Master = 0.4f, Weapons = 2f, Hits = float.NaN }.Save(setPath);
            var loadedSet = Settings.Load(setPath);
            Check(loadedSet.Name == "DUCK NORRIS" && loadedSet.Address == "10.0.0.7" && loadedSet.Master == 0.4f && loadedSet.Weapons == 1f && loadedSet.Hits == 1f,
                "name, address and volumes survive a restart (out-of-range volumes are fixed)");
            System.IO.File.WriteAllText(setPath, "{ this is not json");
            Check(Settings.Load(setPath).Name == null && Settings.Load(setPath).Master == 0.8f, "a broken settings file falls back to the defaults");
            System.IO.File.Delete(setPath);

            Console.WriteLine("Networking");
            var custom = MapData.Madhouse(); custom.Name = "TEST MAP";
            custom.Pieces.Add(new Piece { Type = PieceType.Box, Min = new Vector3(21, 5, 21), Max = new Vector3(22, 6, 22), Tile = Tiles.Cow });
            var host = new HostSession("Host", 27999, true, 99, map: custom);
            host.AddBot();
            for (int i = 0; i < 6; i++) host.AddBot();
            var client = new ClientSession("Guest", "127.0.0.1", 27999);
            Pump(host, client, () => client.Ready && client.Players.Count == 8);
            Check(host.Notice == null && client.Error == null && client.Ready, "client joins a player-hosted game over UDP " + (client.Error ?? ""));
            Check(host.Players.Count == 8 && host.Match.BotCount == 6, "a bot gives up its slot to the joining player");
            Player guestOnHost = host.Find(client.LocalId);
            Check(guestOnHost != null && guestOnHost.Name == "GUEST" && !guestOnHost.IsBot, "host knows the guest by name");
            if (client.Ready)
            {
                Check(client.Level.Map.Name == "TEST MAP" && client.Level.Boxes.Count == host.Level.Boxes.Count && client.Level.Boxes.Count == 42 && client.Level.Barrels.Count == 8, "guest receives the host's map");
                // Bots are shooting at the guest meanwhile, so keep asserting the position until it lands.
                Pump(host, client, () => { if (client.Local != null) client.Local.Pos = new Vector3(1, 3, 1); return guestOnHost.Pos == new Vector3(1, 3, 1); });
                Check(guestOnHost.Pos == new Vector3(1, 3, 1), "guest's movement reaches the host");
                Player bot = null; foreach (var p in host.Players) if (p.IsBot && p.Alive) bot = p;
                int botId = bot.Id;
                client.Fire(new Vector3(1, 4.6f, 1), bot.Pos + new Vector3(0, 1.6f, 0), botId, HitZone.Head);
                Pump(host, client, () => client.Local.Kills == 1);
                Check(client.Local.Kills == 1, "guest's headshot is scored by the host and shows on the guest's scoreboard");
                Check(client.PickupsUp == host.PickupsUp, "which pickups are up reaches the guest");
                host.EndGame();
                Pump(host, client, () => client.Ended);
                Check(client.Ended, "end game reaches the guest");
            }
            var old = new ClientSession("Oldie", "127.0.0.1", 27999, "0.0.1");
            Pump(host, old, () => old.Error != null);
            Check(old.Error != null && old.Error.Contains("VERSION " + GameVersion.Current) && old.Error.Contains("0.0.1"), "a guest on another version is turned away and told why (" + old.Error + ")");
            Check(host.ShowNotice && host.Notice.Contains("0.0.1"), "the host is told someone on another version tried to join (" + host.Notice + ")");
            old.Close();
            client.Close();
            Pump(host, null, () => host.Players.Count == 7);
            Check(host.Players.Count == 7, "guest leaving frees the slot");
            host.Close();

            // The biggest map allowed, copied four ways, still reaches a guest whole.
            var big = new MapData { Name = "BIG", Size = 60, Symmetry = Symmetry.Rotate4 };
            for (int i = 0; i < MapData.MaxPieces; i++)
                big.Pieces.Add(new Piece { Type = i % 50 == 0 ? PieceType.Spawn : PieceType.Box, Min = new Vector3(2 + i % 40, 0, 2 + i / 40 * 1.5f), Max = new Vector3(2.8f + i % 40, 1 + i % 3, 2.8f + i / 40 * 1.5f), Tile = Tiles.Brick });
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var bigHost = new HostSession("Host", 27998, true, 5, map: big);
            long buildMs = sw.ElapsedMilliseconds;
            var bigGuest = new ClientSession("Guest", "127.0.0.1", 27998);
            Pump(bigHost, bigGuest, () => bigGuest.Ready || bigGuest.Error != null);
            Check(bigGuest.Ready && bigGuest.Level.Boxes.Count == bigHost.Level.Boxes.Count && bigGuest.Level.Spawns.Count == bigHost.Level.Spawns.Count,
                $"a guest receives the largest allowed map ({bigHost.Level.Boxes.Count} boxes, {big.Pack().Length / 1024} KB packed, built in {buildMs} ms) {bigGuest.Error}");
            for (int i = 0; i < 6; i++) bigHost.AddBot();
            sw.Restart(); for (int i = 0; i < 120; i++) bigHost.Update(1f / 120f);
            Check(sw.ElapsedMilliseconds < 2000, $"the host keeps up with bots on the largest map (1 s of play with 6 bots in {sw.ElapsedMilliseconds} ms)");
            bigGuest.Close(); bigHost.Close();

            var lost = new ClientSession("Lost", "127.0.0.1", 27990);
            for (int i = 0; i < 5 && lost.Error == null; i++) { lost.Update(2f); Thread.Sleep(5); }
            Check(lost.Error == ClientSession.Unreachable, "joining an address with no game behind it says to check the address and the firewall");
            lost.Close();

            Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
            return failures == 0 ? 0 : 1;
        }

        static byte[] Deflate(string text)
        {
            using (var ms = new System.IO.MemoryStream())
            {
                using (var z = new System.IO.Compression.DeflateStream(ms, System.IO.Compression.CompressionLevel.Optimal, true))
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(text); z.Write(bytes, 0, bytes.Length);
                }
                return ms.ToArray();
            }
        }

        static void Pump(Session a, Session b, Func<bool> done)
        {
            for (int i = 0; i < 400 && !done(); i++) { a.Update(0.01f); b?.Update(0.01f); Thread.Sleep(10); }
        }

        static Match Duel(out Player a, out Player v)
        {
            var match = new Match(new Level(), 7);
            a = match.AddPlayer("A", false); v = match.AddPlayer("V", false);
            a.Pos = new Vector3(0, 0, 12); v.Pos = new Vector3(0, 0, 10);
            return match;
        }

        static int Kills(HitZone zone)
        {
            var match = Duel(out Player a, out Player v);
            for (int n = 1; n <= 10; n++)
            {
                match.Tick(Tuning.ReloadTime);
                match.HandleShot(a, a.EyePos, v.Pos + new Vector3(0, 1.2f, 0), v.Id, zone);
                if (!v.Alive) return n;
            }
            return -1;
        }

        static int SmgKills(HitZone zone)
        {
            var match = Duel(out Player a, out Player v);
            a.SmgAmmo = 90;
            for (int n = 1; n <= 20; n++)
            {
                match.HandleShot(a, a.EyePos, v.Pos + new Vector3(0, 1.2f, 0), v.Id, zone, Weapon.Smg);
                if (!v.Alive) return n;
            }
            return -1;
        }

        static int Bonks(bool fromBehind)
        {
            var match = Duel(out Player a, out Player v);
            // The attacker stands at +Z of the victim. Yaw 0 looks toward -Z, so that is facing away.
            v.Yaw = fromBehind ? 0 : MathHelper.Pi;
            for (int n = 1; n <= 10; n++)
            {
                match.Tick(Tuning.SwingTime);
                match.HandleSwing(a, v.Id);
                if (!v.Alive) return n;
            }
            return -1;
        }
    }
}
