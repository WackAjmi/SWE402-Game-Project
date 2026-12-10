# The Hallowed Summoner

A 2D boss-encounter vertical slice for SWE402 (Game Development), built in Unity and inspired by *Hollow Knight*.
The Knight enters a Deepnest arena, the gates slam shut, and the Hallowed Summoner descends to fight. Each kill earns an upgrade from a totem and a rematch against a stronger boss.

**Play in the browser (desktop or phone):** https://play.unity.com/en/games/993ce3a2-8a61-4013-abf7-d761ea22b69c/phase3web

**Windows build:** [release v1.0-final](https://github.com/WackAjmi/SWE402-Game-Project/releases/tag/v1.0-final) · **Demo video:** https://www.youtube.com/watch?v=eybw06y1Cu8

- Phase 1 proposal: [`docs/phase1/proposal.md`](docs/phase1/proposal.md)
- Phase 2 checkpoint: [`docs/phase2/checkpoint.md`](docs/phase2/checkpoint.md)
- Phase 3 final report: [`docs/phase3/final_report.md`](docs/phase3/final_report.md)
- Bug log and profiling: [`docs/phase3/bug_log.md`](docs/phase3/bug_log.md), [`docs/phase3/profiling.md`](docs/phase3/profiling.md)
- Asset credits: [`docs/credits.md`](docs/credits.md)

## Requirements

- Unity **6000.5.11f1** (Unity 6.5) with the Windows Build Support module (and Web Build Support for the browser build)
- Packages (installed automatically): Universal RP (2D Renderer), Input System 1.20, Cinemachine 3.1.7

## Setup

1. Clone the repository: `git clone https://github.com/WackAjmi/SWE402-Game-Project.git`
2. Open the folder in Unity Hub with Unity 6000.5.11f1. The first import takes a few minutes.
3. Open `Assets/_Project/Scenes/Title.unity` and press **Play**.

## Controls

| Action | Keyboard / mouse | Gamepad (PlayStation / Xbox) | Touch |
| --- | --- | --- | --- |
| Move | A / D or arrow keys | Left stick | Joystick (bottom left) |
| Aim nail up / down | W / S or arrow keys | Left stick | Joystick |
| Jump (press again in the air to double jump) | Space | ✕ / A | **Jump** |
| Nail | Left mouse button or Enter | □ / X | **Attack** |
| Dash | Left Shift | R2 / RT | **Dash** |
| Heal (1 mask for 33 soul) | F | ○ / B | **Heal** |
| Interact (talk to the totem) | E | △ / Y | **Interact** |
| Pause | Esc | Options / Start | **II** (top right) |
| Back (in menus) | Esc | ○ / B | ← on the totem menu |
| Menus | Arrow keys + Enter, or mouse | Left stick + ✕ / A | Tap |

Down-slash the boss or a closed gate to pogo off it. The controls are also shown after **Start Game** and under **Controls** in the pause menu.

Touch controls appear automatically on phones and tablets, and on a touchscreen PC once you touch the screen. To test them in the Editor, tick **Force Touch Controls** on **Game Menus → Pause Menu** in the Arena scene.

## The boss

**The Hallowed Summoner**: two phases and three attacks, driven by a finite state machine (`BossSide/Boss/Scripts/HallowedSummoner.cs`).

| Attack | Warning | How to avoid |
| --- | --- | --- |
| Flame Throw | Floats down while a flame grows in its hands | The flame flies low and straight toward your side: jump over it |
| Rising Slam | Flies up, raises its arms; glowing marks appear on the floor | Flames erupt upward from every mark. Phase 1: fixed spots with safe gaps. Phase 2: random spots, one under you |
| Dash | Sinks to the floor and shimmers | It lunges low across the arena, past where you stand: jump over it |

At half health the boss cries out and the camera turns to it while the Knight is held still. Phase 2 follows: every charge-up gets faster.

## The run

1. Kill the boss and the right gate opens. Double jump up to the totem and press **Interact**.
2. Choose **Mask** (+1 maximum mask, up to 4) or **Nail** (+1 damage, up to 4 upgrades). The arena restarts against a stronger boss.
3. From the second kill the totem also offers **Leave**, which ends the run on the victory screen (total fight time and kills).
4. Dying resets the run: upgrades are lost and the boss returns to fight 1.

| Fight | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9+ |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Boss health | 40 | 60 | 80 | 100 | 140 | 160 | 180 | 220 | 260 |
| Damage per hit (masks) | 1 | 1 | 1 | 2 | 2 | 2 | 3 | 3 | 3 |

## Building

Check that the scene list in **File > Build Profiles** is `Scenes/Title` (index 0) followed by `Scenes/Arena` (index 1).

**Windows**
1. Select **Windows** and click **Build**. Choose an empty folder outside `Assets` (for example `Builds/Phase3`).
2. Run `The Hallowed Summoner.exe` from that folder.

**Web**
1. Select **Web** and click **Switch Platform**.
2. In **Player Settings**, use the **PWA** template and turn on **Decompression Fallback** (Publishing Settings).
3. Click **Build** into an empty folder (for example `Builds/Phase3Web`), then upload the folder to a web host such as Unity Play. The page must be served over the web; opening `index.html` from disk won't work.

Untick **Force Touch Controls** before building. Leave the `*_BurstDebugInformation_DoNotShip` folder out of anything you share.

## Project layout

| Folder | Contents |
| --- | --- |
| `Assets/_Project/Core` | Shared contracts: `GameEvents`, `Hitbox` / `Hurtbox`, `Services` (including the run state, `GameSession`), `GameSettings`, and the `Hollow/Sprite Lit FX` shader (`Shaders/`) |
| `Assets/_Project/PlayerSide` | The Knight, camera and feedback, HUD, menus and game flow (`GameFlow/`: title, pause, death and victory screens, controls screen, upgrade totem, touch controls) |
| `Assets/_Project/BossSide` | The boss (`Boss/`: state machine, sounds, flames, sprites, materials), the arena (`Arena/`: gates, trigger, music, parallax, post-processing, builder tools), boss audio (`Audio/`) and the old test dummy (`Testing/`) |
| `Assets/_Project/Scenes` | `Title`, `Arena`, and the two sandbox scenes |

The player side and boss side are separate assembly definitions that never reference each other. They communicate only through `Core`.

Editor tools (under **Tools > Hollow Warden**): **Build Deepnest Arena**, **Add Arena Music**, **Make Gates Tinkable**, **Add Hallowed Summoner**, **Add Summoner Sounds**, **Build Totem Room**, **Set Up Visual Polish**, **Build Menus**, **Add Dummy Boss** (testing only).

## Team

| Member | Role |
| --- | --- |
| Mohammed Alajmi (202065020) | Phase 2: player, arena, boss. Phase 3: boss AI and audio, upgrade loop and difficulty, visual and audio passes, documentation |
| Ayman Al Johani (202016260) | Phase 2: game flow, UI, documentation. Phase 3: touch controls and web build, profiling |

## Known issues

- **Quit Game** does nothing in the web build (browsers don't let a page close itself).
- On a phone in the browser, sound starts after the first tap and the screen doesn't lock to landscape: turn the phone sideways.
- On iPhones with a notch, the touch controls may sit partly under it in landscape.

See section 6 of the [final report](docs/phase3/final_report.md) for the full bug triage log.
