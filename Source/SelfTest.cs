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
            Check(lvl.Boxes.Count == 46 && lvl.Ramps.Count == 8 && lvl.Pads.Count == 4 && lvl.Decor.Count == 21,
                $"built-in map expands four ways, centre pieces kept once ({lvl.Boxes.Count} boxes, {lvl.Ramps.Count} ramps, {lvl.Pads.Count} pads, {lvl.Decor.Count} decor)");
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
            Check(MapData.FromJson("{\"pieces\":[{\"type\":\"wat\"},{\"type\":\"box\",\"min\":[0,0,0],\"max\":[1,1,1],\"tile\":\"nope\"},7]}").Pieces.Count == 1, "unknown pieces in a map file are skipped, not fatal");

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

            Console.WriteLine("Bots");
            var match = new Match(lvl, 1234);
            for (int i = 0; i < 9; i++) match.AddBot();
            Check(match.Players.Count == 8, "bots stop at 8 players");
            bool sane = true; int shots = 0, swings = 0;
            for (int i = 0; i < 60 * 240; i++)
            {
                match.Tick(1f / 60f);
                foreach (var e in match.Events) { if (e.Type == EvType.Shot) shots++; if (e.Type == EvType.Swing) swings++; }
                match.Events.Clear();
                foreach (var p in match.Players)
                    if (!NetX.Finite(p.Pos) || Math.Abs(p.Pos.X) > 24 || Math.Abs(p.Pos.Z) > 24 || p.Pos.Y < -0.01f || p.Pos.Y > 12) sane = false;
            }
            int kills = 0; foreach (var p in match.Players) kills += p.Kills;
            Check(sane, "bots stay inside the arena for 4 minutes");
            Check(shots > 20 && swings > 0 && kills > 3, $"bots fight each other ({shots} shots, {swings} swings, {kills} kills)");
            match.EndGame(); int before = shots; match.Tick(1); Check(match.Ended, "end game stops the match");
            match.Restart(); kills = 0; foreach (var p in match.Players) kills += p.Kills;
            Check(!match.Ended && kills == 0, "new game clears the scoreboard");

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
                Check(client.Level.Map.Name == "TEST MAP" && client.Level.Boxes.Count == host.Level.Boxes.Count && client.Level.Boxes.Count == 50, "guest receives the host's map");
                // Bots are shooting at the guest meanwhile, so keep asserting the position until it lands.
                Pump(host, client, () => { if (client.Local != null) client.Local.Pos = new Vector3(1, 3, 1); return guestOnHost.Pos == new Vector3(1, 3, 1); });
                Check(guestOnHost.Pos == new Vector3(1, 3, 1), "guest's movement reaches the host");
                Player bot = null; foreach (var p in host.Players) if (p.IsBot && p.Alive) bot = p;
                int botId = bot.Id;
                client.Fire(new Vector3(1, 4.6f, 1), bot.Pos + new Vector3(0, 1.6f, 0), botId, HitZone.Head);
                Pump(host, client, () => client.Local.Kills == 1);
                Check(client.Local.Kills == 1, "guest's headshot is scored by the host and shows on the guest's scoreboard");
                host.EndGame();
                Pump(host, client, () => client.Ended);
                Check(client.Ended, "end game reaches the guest");
            }
            var old = new ClientSession("Oldie", "127.0.0.1", 27999, "0.0.1");
            Pump(host, old, () => old.Error != null);
            Check(old.Error != null && old.Error.Contains("VERSION " + GameVersion.Current) && old.Error.Contains("0.0.1"), "a guest on another version is turned away and told why (" + old.Error + ")");
            old.Close();
            client.Close();
            Pump(host, null, () => host.Players.Count == 7);
            Check(host.Players.Count == 7, "guest leaving frees the slot");
            host.Close();

            Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
            return failures == 0 ? 0 : 1;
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
