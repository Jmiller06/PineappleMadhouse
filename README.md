# Pineapple Madhouse

A multiplayer arena FPS with an emphasis on mobility and arcadey action. This is the first prototype: two maps (the Madhouse, and the big, lopsided Junkyard Heights) and an editor for making more, two weapons plus SMG, rocket launcher and rocket-boot pickups, bots, and player-hosted games for 1 to 8 players.

Built with C# and [MonoGame](https://monogame.net/) (DesktopGL). All textures, the font and the sounds are generated in code, so there is no content pipeline to set up.

## Run it

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download) or newer.

```
dotnet run -c Release
```

## Play

| Input | Action |
| --- | --- |
| W A S D, mouse | Move and look |
| Space | Jump. Press again in mid air for a double jump. Hold it to bunny hop. |
| Left Shift | Dash |
| Left click | Fire the rifle, swing the shillelagh, or hold to spray the SMG |
| Right click | Zoom the rifle |
| R | Load a round (clicking with an empty rifle does the same), or change the SMG's magazine |
| 1 to 4, Q or mouse wheel | Swap weapons (3 is the SMG and 4 the rocket launcher, once you have them) |
| Tab | Scoreboard |
| Esc | Menu: add or remove bots, end the game, leave |
| B / N | Host only: add or remove a bot |
| F11 | Fullscreen |

Strafing in the air while turning builds speed, the way it does in the old arena shooters. The corner pads launch you up to the walkways.

### Weapons

- **Bolt-action rifle.** No magazine. It holds one round and you load each one by hand. One headshot kills, two chest shots kill, four shots anywhere else kill.
- **Shillelagh.** Two hits from the front kill, one from behind. You run a little faster with it out.
- **Submachine gun (pickup).** Walk over the gun spinning above a blue star to grab it. Fully automatic and very fast, with a 30-round magazine and two spare magazines. No zoom, and it sprays: the shots spread wider the longer you hold the trigger and when you're in the air. Four headshots, six chest hits or nine other hits kill. If you die holding it, it drops where you fell with the rounds it had left, and stays there until someone grabs it. It's gone for good if you run it dry. The pickup on the map comes back 20 seconds after someone takes it.

- **Rocket launcher (pickup).** Three rockets, about a second apart. A direct hit kills outright; a near miss does splash damage to enemies within 4 m (85 right next to the blast, down to 15 at the edge, and walls block it). The blast shoves everyone nearby, you included, so you can rocket jump, but your own rockets never hurt you. If you die holding it, it drops with the rockets it had left. In Madhouse it floats high over the big pineapple: you need the rocket boots to reach it.

- **Body armor (pickup, yellow star).** Adds 100 armor on top of your 100 health, and you wear a vest until it's used up. Armor takes damage before health does, so a full set means two rifle chest shots only strip it. It doesn't save you from a rifle headshot or a direct rocket hit: those still kill. In Madhouse there's one on each side walkway.

### Exploding barrels

The red barrels with the yellow caution stripes go up when shot: one rifle round or three SMG rounds does it, and so does any rocket or other explosion nearby. The blast is the same as a rocket's splash (up to 85 damage within 4 m, blocked by walls), shoves everyone nearby, and sets off other barrels in range a moment later, so they chain. Whoever set off the first barrel gets the kills. Barrels are solid (you can stand on them and hide behind them) and come back 30 seconds after they blow. Place them in the map editor with tool 8.

### Rocket boots (pickup)

Steel-toed work boots with space-shuttle boosters, hovering over a green star. They last 30 seconds and hold 3 seconds of fuel, which tops back up while you're on the ground and off the boost. Hold **Shift** to keep a dash going at boost speed, or double jump and keep holding **Space** to fly straight up. Flames and smoke blast out of the back while they fire. If you die wearing them, they drop where you fell, still counting down, and vanish when their time runs out. An invisible barrier above the outer walls keeps fliers in the arena.

### Multiplayer

One player picks **Host a game**. Everyone else types that player's address and picks **Join a game**. The host's menu (Esc) shows the addresses to hand out. The game uses UDP port 27015. When you host, the game asks your router to open that port by itself (UPnP or NAT-PMP, `Source/PortForward.cs`), and the Esc menu says whether it worked and which internet address friends should use. If the router won't, forward UDP 27015 to the host by hand, or use a VPN such as Tailscale or ZeroTier. `--no-upnp` turns the automatic try off.

Your name, the last address you joined and the volume sliders (**Options**) are kept in `%APPDATA%/PineappleMadhouse/settings.json`.

Bots fill empty slots when the host adds them, and a bot gives up its slot when a real player joins a full game. There is no timer or score limit yet. The host ends the match with **End game**, which shows the final scoreboard to everyone, and can then start a new one.

## Releases and auto update

Friends install the game once with `PineappleMadhouse-win-Setup.exe` from the repo's [Releases page](https://github.com/Jmiller06/PineappleMadhouse/releases). After that the game updates itself: each time it starts it asks GitHub for the newest release, downloads it while the menu is up, and restarts into it. If you're already in a game by then, the update is applied the next time the game starts. The version is shown in the menu's bottom-left corner.

To publish a new version:

1. Merge what you want released into `main`.
2. On GitHub: **Actions > Publish release > Run workflow**, type the new version (three numbers, bigger than the last one, for example `0.2.0`) and press **Run workflow**.
3. A few minutes later the release is on the Releases page and installed copies pick it up on their next start.

Good to know:

- The repository has to be public for this to work. The game asks GitHub for releases without signing in, and a private repository hides its releases from anyone who isn't signed in.
- The installer isn't code-signed, so Windows shows "Windows protected your PC" the first time; choose **More info > Run anyway**.
- A host only lets in players on the same version, and tells the others which version each side has.
- A copy run with `dotnet run` (not installed) never updates itself, and `--no-update` turns the check off. It uses [Velopack](https://velopack.io) (`Source/Updater.cs`, `.github/workflows/release.yml`).

## Junkyard Heights

A large map (68 m across) that ships with the game. No symmetry: every corner is different, there is cover everywhere, and most of the fighting happens on several levels at once.

- **The spire** in the middle is 14 m tall. Jump up the spiral of ledges for the rocket launcher on top.
- **The tower** in the north west has a long ramp up its side, a jump pad to its second tier (rocket boots up there) and a tunnel through its base. A girder runs from its top east to a sniper nest.
- **The scaffold** in the north east climbs in three stages to a hut with an SMG inside, past a platform of barrels. The big jump pad below shortcuts straight up.
- **The catwalk** along the south wall is reached from the bridge off the tower or a jump pad.
- **The container yard** in the south east, with barrels around it.
- **Hidden:** armor deep in the tower's tunnel, an SMG inside a closed container (door on its east side), and armor in a secret room under the catwalk, through a narrow gap in its brick front.

## Map editor

Pick **Map editor** on the main menu. It opens whichever map the menu is showing, so use the arrows next to the map name first if you want to start from a different one.

You fly around the arena and build it out of six kinds of piece: boxes, ramps, jump pads, spawn points, decor and weapon pickups. The **symmetry** setting copies everything you place around the centre, so you only build one side. It can be off, mirrored left to right, mirrored both ways, rotated two ways or rotated four ways, and you can change it at any time.

| Input | Action |
| --- | --- |
| Hold right mouse, W A S D, E / Q | Look, fly, up / down. Shift flies faster. T jumps to a top view. |
| 1 to 8 | Tools: select, box, ramp, pad, spawn, decor, pickup, barrel |
| Left drag (box, ramp) | Draw the footprint on whatever surface is under the mouse. A plain click makes a 2 by 2. |
| Left click (pad, spawn, decor, pickup) | Place one |
| Left click or drag (select) | Pick a piece, or drag it around. Clicking a copy picks the piece it came from. |
| Mouse wheel | Height of the next piece or the selected one (hold Alt for 0.1 m steps). On a pad it sets the boost. |
| [ and ], or click a swatch in the panel | Texture (the keys also change the kind of decor) |
| R | Turn a ramp, a spawn or decor |
| Arrows, PgUp / PgDn | Move the selected piece by one grid step |
| Shift + arrow, Alt + arrow | Grow or shrink the selected piece on that side |
| Ctrl+D, Del | Duplicate, delete |
| G, Y | Grid size, symmetry |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Ctrl+S | Save |
| F5 | Play the map right now. F5 or Esc brings you back. |
| Esc | Map menu: name, arena size (with NORMAL and LARGE presets), wall height, open another map, new map or new large map, exit |

Maps are small JSON files, one piece per line, so they are easy to read and to edit by hand. The editor saves them to your own maps folder (`%APPDATA%\PineappleMadhouse\Maps` on Windows, `~/.config/PineappleMadhouse/Maps` on Linux); the map menu has a button that opens it. To ship a map with the game, copy its file into the `Maps` folder of this repo.

Arenas come in two preset sizes: **NORMAL** is the Madhouse's 48 m across, and **LARGE** is 68 m across, about twice the floor, with 14 m walls. The + and - buttons still set any size in between or beyond.

To play on a map, pick it with the arrows on the main menu and host. The host sends the map to everyone who joins, so the other players do not need the file.

## Code map

| File | What is in it |
| --- | --- |
| `Source/MapData.cs` | Maps: the pieces, symmetry, the JSON format, the built-in arena and the map folders |
| `Source/Level.cs` | A map made solid (pieces copied by symmetry, floor and walls), collision and ray casts |
| `Source/Editor.cs` | The map editor |
| `Source/Sim.cs` | Tuning numbers, movement, hit zones, the host's match rules and the bot brain |
| `Source/Session.cs` | Networking (LiteNetLib): host and client sessions behind one interface |
| `Source/Game1.cs`, `Source/Game1.Draw.cs` | Input, the local player, rendering, HUD and menus |
| `Source/Updater.cs` | The version number and the self-updater |
| `Source/Art.cs` | Generated textures, font and sound effects |
| `Source/SelfTest.cs` | Headless checks |

The host is the authority on health, kills and respawns. Each player simulates their own movement and reports their own hits, which the host sanity-checks. That keeps shooting feeling instant at any ping, at the cost of trusting clients more than a competitive game should.

## Checks

```
dotnet run -- --selftest
```

runs headless checks of the damage rules, movement through the level, bots and a real host and client talking over UDP.
