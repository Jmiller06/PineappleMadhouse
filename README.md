# Pineapple Madhouse

A multiplayer arena FPS with an emphasis on mobility and arcadey action. This is the first prototype: one map, two weapons, bots, and player-hosted games for 1 to 8 players.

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
| Left click | Fire the rifle, or swing the shillelagh |
| Right click | Zoom the rifle |
| R | Load a round (clicking with an empty rifle does the same) |
| 1, 2, Q or mouse wheel | Swap weapons |
| Tab | Scoreboard |
| Esc | Menu: add or remove bots, end the game, leave |
| B / N | Host only: add or remove a bot |
| F11 | Fullscreen |

Strafing in the air while turning builds speed, the way it does in the old arena shooters. The corner pads launch you up to the walkways.

### Weapons

- **Bolt-action rifle.** No magazine. It holds one round and you load each one by hand. One headshot kills, two chest shots kill, four shots anywhere else kill.
- **Shillelagh.** Two hits from the front kill, one from behind. You run a little faster with it out.

### Multiplayer

One player picks **Host a game**. Everyone else types that player's address and picks **Join a game**. The host's menu (Esc) shows the addresses to hand out. The game uses UDP port 27015, so playing over the internet means forwarding that port on the host's router, or using a VPN such as Tailscale or ZeroTier.

Bots fill empty slots when the host adds them, and a bot gives up its slot when a real player joins a full game. There is no timer or score limit yet. The host ends the match with **End game**, which shows the final scoreboard to everyone, and can then start a new one.

## Code map

| File | What is in it |
| --- | --- |
| `Source/Level.cs` | The arena (defined for one quadrant, rotated four ways), collision and ray casts |
| `Source/Sim.cs` | Tuning numbers, movement, hit zones, the host's match rules and the bot brain |
| `Source/Session.cs` | Networking (LiteNetLib): host and client sessions behind one interface |
| `Source/Game1.cs`, `Source/Game1.Draw.cs` | Input, the local player, rendering, HUD and menus |
| `Source/Art.cs` | Generated textures, font and sound effects |
| `Source/SelfTest.cs` | Headless checks |

The host is the authority on health, kills and respawns. Each player simulates their own movement and reports their own hits, which the host sanity-checks. That keeps shooting feeling instant at any ping, at the cost of trusting clients more than a competitive game should.

## Checks

```
dotnet run -- --selftest
```

runs headless checks of the damage rules, movement through the level, bots and a real host and client talking over UDP.
