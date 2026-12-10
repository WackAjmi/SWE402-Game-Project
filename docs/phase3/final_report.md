# Phase 3 Final Report: The Hallowed Summoner

**Project:** The Hallowed Summoner (Phase 1 working title: *The Hollow Warden*)  
**Course:** SWE402 - Game Development  
**Engine:** Unity 6000.5.11f1, URP 2D Renderer, Input System 1.20, Cinemachine 3  
**Date:** December 2026  
**Repository:** https://github.com/WackAjmi/SWE402-Game-Project (final release: [`v1.0-final`](https://github.com/WackAjmi/SWE402-Game-Project/releases/tag/v1.0-final))

| Member | Phase 3 contribution |
| --- | --- |
| Mohammed Alajmi (202065020) | Boss AI, boss audio, upgrade loop and difficulty, visual and audio production passes, documentation |
| Ayman Al Johani (202016260) | Touch controls and web build, profiling |

Related documents: [bug triage log](bug_log.md) · [profiling report](profiling.md) · [credits](../credits.md) · [Phase 2 checkpoint](../phase2/checkpoint.md) · [Phase 1 proposal](../phase1/proposal.md)

---

## Competency map

Where each course competency is applied in the game, and where this report gives the evidence.

| Competency | How it is applied | Evidence | Section |
| --- | --- | --- | --- |
| Core gameplay systems engineering | Full Knight move set; a run loop of boss fight, upgrade totem and rematch; win, fail and retry flow; per-run state that survives scene reloads but resets on death | `PlayerController`, `UpgradeTotem`, `GameSession`, `SceneFlow` | 1, 2.1 |
| Physics and collision systems | Separate movement and damage layers; hitboxes that hit each target once per swing; pogo surfaces; a hurtbox that changes shape during the dash; damage clamped at the phase threshold | `Hitbox`, `Hurtbox`, layer matrix, `HallowedSummoner` | 2.2 |
| AI behavior design | An explicit 17-state finite state machine with three attacks, weighted and distance-aware attack choice, a scripted phase change and a per-run difficulty table | `HallowedSummoner` | 2.3 |
| Real-time graphics pipeline | URP 2D lights on every sorting layer, a custom lit sprite shader (white flash and HDR glow), an HDR post-processing profile tuned for readability | `SpriteLitFX.shader`, `Deepnest PostFX.asset` | 3.1–3.2, 3.6 |
| Technical art and polish | Frame-based boss animation, pooled VFX, a camera that pans to the boss at the phase change, post-processing that reacts to the fight | `SpriteAnimator`, `CameraTargetFinder`, `ArenaPostFX` | 3.3–3.6 |
| Audio systems design | 13 processed boss sounds driven by state events, charge-ups lined up to their attacks, a voice pool, music crossfades and partly positional boss audio | `SummonerAudio`, `ArenaMusic`, `KnightAudio` | 4 |
| UI/UX feedback | HUD, boss health bar, device-aware prompts, a controls screen, the totem choice menu, touch controls, and a layer of hit feedback | `PlayerHud`, `BossHealthBar`, `ControlsCard`, `TouchControls` | 2.4 |
| Performance optimization and debugging | Profiler capture analysed frame by frame, hitches traced to their cause, pooling and shared-material techniques, a stability log | [`profiling.md`](profiling.md), [`bug_log.md`](bug_log.md) | 5, 6 |
| Production and collaboration practices | Feature branches with merge commits, a Project board with one issue per planned task, milestone tags, Editor tools that rebuild scenes reproducibly, documentation per phase | GitHub repository and board | 7, 8 |

---

## 1. Final build summary

### 1.1 Release-candidate builds

| Build | Where | How to run |
| --- | --- | --- |
| **Windows** (x64, Direct3D 12) | GitHub release [`v1.0-final`](https://github.com/WackAjmi/SWE402-Game-Project/releases/tag/v1.0-final) | Unzip and run `The Hallowed Summoner.exe`. No installation needed. |
| **Web** (desktop and mobile browsers) | Unity Play: https://play.unity.com/en/games/993ce3a2-8a61-4013-abf7-d761ea22b69c/phase3web | Open the link in Chrome, Edge, Firefox or Safari. Phones: Safari on iOS 15 or later, Chrome on Android. Turn the phone sideways. |
| **From source** | `git clone https://github.com/WackAjmi/SWE402-Game-Project.git` | Open the folder in Unity Hub with Unity **6000.5.11f1**, open `Assets/_Project/Scenes/Title.unity`, press **Play**. |

Both builds are made from the commit tagged `v1.0-final`.

The web build uses Unity's PWA template with decompression fallback, so it also works on hosts that don't send compression headers. It downloads about 28 MB (20.8 MB of data, 7.1 MB of code).

### 1.2 Controls

| Action | Keyboard / mouse | Gamepad (PlayStation / Xbox) | Touch |
| --- | --- | --- | --- |
| Move | A / D or arrow keys | Left stick | Joystick (bottom left) |
| Aim the nail up / down | W / S or arrow keys | Left stick | Joystick |
| Jump (again in the air: double jump) | Space | ✕ / A | **Jump** |
| Attack (nail) | Left mouse or Enter | □ / X | **Attack** |
| Dash | Left Shift | R2 / RT | **Dash** |
| Heal (33 soul for 1 mask) | F | ○ / B | **Heal** |
| Interact (talk to the totem) | E | △ / Y | **Interact** |
| Pause | Esc | Options / Start | **II** (top right) |
| Back / close a menu | Esc | ○ / B | ← arrow on the totem menu |

The controls are also shown in game: on a full-screen controls page after **Start Game**, and under **Controls** in the pause menu. Prompts follow the player's rebinding and the device in use.

### 1.3 What the player does

1. **Title → controls screen → entrance tunnel.** Walking into the arena slams both gates shut and the boss music starts.
2. **The Hallowed Summoner descends** and attacks with **Flame Throw**, **Rising Slam** and **Dash**.
3. **At half health** the boss becomes untouchable and cries out. The Knight is held still and the camera turns to the boss. Phase 2 follows: faster charge-ups and a random slam pattern.
4. **The Knight dies** → **Defeated** screen → **Retry** starts a new run from the first difficulty tier, without upgrades.
5. **The boss dies** → only the right gate opens, onto a floating platform that needs a double jump. A totem there says *"Make your choice"*:
   - **Mask:** +1 maximum mask, up to 4 extra.
   - **Nail:** +1 damage, through four nail upgrades.
   - **Leave:** offered from the second kill. It ends the run on the **Victory** screen, which shows total fight time and the number of kills.
   - **←** closes the menu without choosing.
6. **Choosing an upgrade fades out and restarts the arena** against a stronger boss:

| Fight | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9+ |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Boss health | 40 | 60 | 80 | 100 | 140 | 160 | 180 | 220 | 260 |
| Damage per hit (masks) | 1 | 1 | 1 | 2 | 2 | 2 | 3 | 3 | 3 |

### 1.4 Scope against the plan

Everything in the Phase 1 plan's required scope is in the build: three attacks, two phases, Focus heal, HUD, pause, volume controls, outcome flow and retry. Beyond the plan:

- the **Dash** attack, a third attack built from the throw frames;
- the **totem upgrade loop** with per-run difficulty;
- the **phase-change cinematic** (held Knight, camera pan, cry);
- **touch controls and a web build**. The proposal listed mobile releases as out of scope. They were added in the last week, after the game was finished and playtested, and didn't take time from the required features.

### 1.5 Evidence

| | |
| --- | --- |
| ![Controls screen](media/controls_screen.png) | ![The Dash](media/boss_dash.png) |
| **Controls screen** after Start Game: controller picture, PlayStation prompts and keyboard keys | **Dash:** the boss lunges low across the arena in its dash pose |
| ![Phase change](media/phase_change.png) | ![Totem room](media/totem_room.png) |
| **Phase change** at half health: the camera has turned to the boss, and the chromatic aberration shows the moment | **Totem room** behind the right gate, reached with a double jump |
| ![Totem choice](media/totem_choice.png) | |
| **Totem choice:** Mask or Sharpened Nail, with the ← exit arrow in the corner | |

---

## 2. Core systems

### 2.1 Gameplay systems and game-state flow

```mermaid
flowchart TD
    Title[Title screen] -->|Start Game| Controls[Controls screen]
    Controls -->|Continue| Tunnel[Entrance tunnel]
    Tunnel -->|Cross the trigger| Fight[Gates slam - boss fight]
    Fight <-->|Esc / Options / II| Paused[Pause menu]
    Fight -->|Boss at half health| Shift[Phase change: boss untouchable, Knight held, camera pans]
    Shift --> Fight
    Fight -->|Knight at 0 masks| Defeat[Defeated screen]
    Defeat -->|Retry: run reset| Tunnel
    Fight -->|Boss at 0 HP| Totem[Right gate opens - totem room]
    Totem -->|Mask or Nail| Next[Fade and restart: next difficulty tier]
    Next --> Tunnel
    Totem -->|Leave, from kill 2| Victory[Victory screen]
    Victory -->|Fight Again: run reset| Tunnel
    Victory -->|Quit to Title| Title
    Paused -->|Quit to Title| Title
```

- **Player kit** (`PlayerController`, `PlayerHealth`, `PlayerSoul`):
  - Run 8.3 u/s; variable-height jump with coyote time (0.1 s) and jump buffer (0.12 s); one double jump.
  - Dash: 20 u/s for 0.25 s, 0.6 s cooldown, 0.15 s invulnerability.
  - Nail in three directions, with pogo on down-slashes and recoil on side hits.
  - 5 masks plus upgrades, 1.3 s invulnerability after a hit; instant Focus heal (33 soul, +1 mask).
- **Run state** (`GameSession` in `Core/Scripts/Services.cs`): a static class that survives scene reloads. It holds bonus masks, nail level, boss kills and total fight time.
  - The totem's restart keeps it; **Retry** and **Fight Again** call `ResetRun()`.
  - The player and the boss read it in `Awake`, so every restart starts from a clean scene with the right upgrades and tier.
- **Restarts are full scene reloads.** Health, flames, gates, music and timers are rebuilt from scratch, so nothing can leak from one fight into the next. `SceneFlow.ResetRuntimeState` restores time scale, audio pause and input before every load.
- **Exclusive outcomes:** the death screen, victory screen, pause menu and totem each check the others' "showing" flag. Only one can be open, and pausing is blocked while the totem menu is open.
- **Decoupling:** the player side and the boss side are separate assemblies that never reference each other. They communicate through static events in `GameEvents`: encounter start, boss health and phase, boss death, and the Phase 3 `BossSpotlight` event that holds the Knight and moves the camera.

### 2.2 Physics and collision

- **Layer matrix.** Only four pairs collide:

  | Layers | Purpose |
  | --- | --- |
  | Ground–Player, Ground–Boss | Movement |
  | PlayerHitbox–BossHurtbox | The Knight damaging the boss |
  | BossHitbox–PlayerHurtbox | The boss damaging the Knight |

  Movement collision and damage are fully separate.
- **Deterministic hits** (`Hitbox`, `Hurtbox`):
  - A hitbox damages each hurtbox at most once per activation, using a per-activation set.
  - Team checks stop friendly fire; invulnerable targets are skipped.
  - One nail swing can never hit twice, and a flame can't hit through invulnerability frames.
- **Boss collision in Phase 3:**
  - **Dash:** while lunging, the boss's hurtbox and contact hitbox change to a low, wide shape (3 × 1.3 units) that matches the dash pose. The lunge targets a point past the Knight and is clamped to the arena bounds (x 3–43), so the boss can't leave the room.
  - **Flames** use the `Ground` layer to stop at walls and floors. They come from a pool and are cleared at the phase change and on death.
  - **Phase threshold (bug P3-05):** the hit that reaches half health is clamped to exactly half, and the phase change starts that frame. The contact hitbox is disarmed until it ends, so no damage meant for phase 2 lands in phase 1, and the Knight can't be hurt while held.
- **Pogo:** down-slashes bounce off any hurtbox marked pogoable: the boss and the closed gates.

### 2.3 Boss AI: finite state machine

`HallowedSummoner` is an explicit finite state machine. Each state has an entry action, a duration and a single exit, and every transition goes through one `Enter(state)` function. That function also raises the C# events that drive animation-independent systems such as the boss's sounds.

| Group | States |
| --- | --- |
| Encounter | `Dormant` → `Intro` (notice, descend) → `Idle` (drift to a preferred distance of 6–10 units, 0.9–1.5 s) |
| Flame Throw | `ThrowCharge` (floats down to the Knight's height) → `ThrowRelease` → `ThrowRecover` |
| Rising Slam | `Rise` → `SlamCharge` (floor markers appear) → `SlamDrop` → `Slam` (flames erupt from each marker) → `SlamRecover` → `Return` |
| Dash | `DashCharge` (sinks to the Knight's height and shimmers) → `Dash` (30 u/s lunge, 5 units past the Knight) → `DashRecover` |
| Phase and end | `PhaseShift` (once, at half health) · `Dead` |

**Attack selection** (`ChooseAttack`) works in four steps:
1. **Distance:** above 7 units, Flame Throw is favoured (0.65 of the non-dash weight); closer, Rising Slam is.
2. **Room:** the Dash has a fixed 0.3 weight, but only when the boss has room to run at the Knight.
3. **Variety:** no attack can be chosen more than twice in a row.
4. A weighted random draw picks the attack.

**Phase 2** (from 50% health):
- Every charge-up takes 0.6× as long and idle pauses 0.75× as long.
- The slam changes from fixed eruption spots with safe gaps (4 per side, 2.6 units apart) to 8 random spots at least 2.2 units apart, with one under the Knight.

**Difficulty by run:** a serialized table indexed by `GameSession.BossKills` sets maximum health, damage and the phase-2 threshold, and logs the active tier for testing (table in section 1.3).

**Debugging aids:** an optional state log prints every transition with its duration. The two sandbox scenes test the player and the boss in isolation.

### 2.4 UI/UX feedback

| Element | Implementation |
| --- | --- |
| HUD | Soul vessel and masks; masks pop when lost or refilled. Extra masks from upgrades appear automatically. |
| Boss health bar | The boss's name and a bar at the top, shown when its intro ends. A trailing "damage" segment shows each hit's size. It fades out on death. |
| Prompts | "**E** Listen" appears over the totem when the Knight is close. It shows the Interact key for the device in use (keyboard or gamepad) and follows rebinding. |
| Controls screen | Full-screen, solid black page after Start Game and in the pause menu: a controller picture and a legend with PlayStation prompts and keyboard keys. |
| Totem menu | Speech bubble with typewriter text, then two large icons (Mask and the next Nail). Spent options are greyed out and can't be selected. |
| Touch | On-screen joystick and buttons (section 1.2), hidden whenever a menu is open. They show at once on phones and tablets, and on a PC only after the screen is touched. |
| Combat feedback | White flash on every hit, for the boss (0.12 s) and the Knight (0.18 s, then the red invulnerability flicker); hit sparks; dash afterimages. Hit-stop: 0.08 s when the Knight is hurt, 0.03 s on nail hits. Camera shake on gates, slams and hits. Post-processing reactions (section 3.6). |
| Telegraphs | Every boss attack has a visual and an audio warning before it is dangerous: the throw's charging flame, the slam's floor markers, the dash's sinking shimmer. |

Usability changes made during Phase 3 development:
- the separate controls screen after Start Game;
- the totem's ← exit arrow for touch players, who have no Back button;
- the rename of "Focus" to "**Heal**", which says what the button does.

### 2.5 Playtesting

Four external testers played the Windows build.

| Tester | Device | Attempts to first kill | Time to first kill | Confusing moments |
| --- | --- | --- | --- | --- |
| Tester 1 | Windows | 1 | 41 s | Unsure where to go after the first kill; found the way |
| Tester 2 | Windows | 1 | 34 s | None |
| Tester 3 | Windows | 1 | 53 s | Unsure where to go after the first kill; found the way |
| Tester 4 | Windows | 1 | 33 s | None |

- **Results:** every tester beat the boss on the first attempt, in 40 s on average (33–53 s).
- **Attacks:** no tester reported a confusing attack, which suggests the telegraphs read clearly.
- **Navigation:** the one confusing moment was the way forward after the first kill: 2 of 4 testers weren't sure where to go, but both found the open right gate on their own.
- **Comments** were uniformly positive, for example "It's amazing!", "Loved it!", "Great art on the boss", and "When will you make Silksong 2?".

**Changes:** none were made after the playtests. The navigation confusion resolved itself each time, so it is noted as future work (section 9) rather than fixed.

The first kill came quickly for everyone, at fight 1's 40 health. The per-run difficulty table (section 1.3) is what keeps later fights challenging: by fight 4 the boss has 100 health and hits for 2 masks.

---

## 3. Visual production pass

### 3.1 Lighting

- **URP 2D lights.** The arena uses a global 2D light that lights every sorting layer (intensity 0.8; Phase 2 fix #4), plus pale blue point lights on the Deepnest lamps (radius 7, intensity 1.3) and softer glows on the mushrooms (radius 3.5, intensity 0.7). The cool palette matches the boss's flames, so the whole room shares one light colour.
- **Depth:** parallax background layers give the room depth without lighting cost.
- **The flames are the brightest things in the room.** Their glow comes from the material (section 3.2), not from extra lights, so the effect costs nothing per light.

### 3.2 Materials and shaders

- **Custom shader `Hollow/Sprite Lit FX`** (`Core/Shaders/SpriteLitFX.shader`): a copy of URP's 2D Sprite-Lit-Default with two additions.
  - **White flash** (`_FlashColor`, `_FlashAmount`). It is applied after lighting, so a hit reads as pure white even in dark parts of the arena.
  - **HDR glow** (`_GlowColor`, `_GlowStrength`). It adds unlit colour on top of the lit sprite, so the flames reach the bloom threshold.
- **Flash without extra materials.** Flash values are set per renderer with a `MaterialPropertyBlock`, so a hit creates no material instances and the sprites keep sharing one material.
- **Three materials use the shader:**

  | Material | Settings |
  | --- | --- |
  | `Summoner Body` | Flash only |
  | `Summoner Flame` | Pale blue glow at strength 1.6 |
  | `Knight Body` | Flash only |

- **Tooling:** `Tools → Hollow Warden → Set Up Visual Polish` creates the materials and the post-processing profile, assigns them, and keeps any manual tweaks when run again.

### 3.3 VFX

| Effect | Purpose |
| --- | --- |
| Charge glow in the boss's hands | Shows that a throw is coming and how close it is |
| Floor markers | Show where the slam's flames will erupt. In phase 2 one lands under the Knight. |
| Erupting and thrown flames | The danger itself. The glow material and bloom make it the brightest element. |
| Dash shimmer | The boss's flash pulses rapidly (about 5 times a second) while it sinks, a warning that reads even without sound |
| Hit sparks, dash afterimages | Hit confirmation and movement readability. Both come from fixed pools. |
| White hit flashes | Clear hit confirmation for both characters (section 2.4) |

### 3.4 Animation

- **The Knight** uses an Animator: Idle, Run, Airborne, Double Jump, Dash, three slash directions and Death.
- **The boss** uses a lightweight frame animator (`SpriteAnimator`) with 31 hand-drawn frames by Jawaher Aldahayam:

  | Frames | Animation |
  | --- | --- |
  | 0–2 | Idle |
  | 6–10 | Notice (intro) |
  | 11–12 | Throw charge |
  | 13–15 | Throw release |
  | 16 | Throw recover |
  | 17–20 | Rise |
  | 21–26 | Slam charge |
  | 27–30 | Slam |

- **Idle trimmed:** frames 3–5 were removed from Idle in Phase 3 because they read as an attack starting.
- **Frames reused for the Dash.** It reuses frames 11–16 (charge → release → recover) with its own timing and movement, so a new attack needed no new art.
- **Facing:** sprites face right and are mirrored to face the Knight. Their pivot is at the bottom centre, so the pose changes don't make the boss jump.

### 3.5 Camera

- **Follow:** a Cinemachine 3 follow camera with a 2D confiner. It never shows past the rock walls and follows through both tunnels and up to the totem platform.
- **Phase-change pan:**
  - The camera moves from the Knight to a point 2.5 units above the boss (0.6 s) and holds there.
  - It returns when the boss is ready (0.5 s).
  - The Knight is held still for the same time, so the moment can't be used against the player.
- **Camera shake:** on gate slams, Rising Slam impacts, the start of the Dash, and hits.

### 3.6 Post-processing

The global profile is `Deepnest PostFX`, with HDR on.

| Effect | Settings | Why |
| --- | --- | --- |
| Bloom | Threshold 0.95, intensity 1.1, scatter 0.65, pale blue tint | Only the glow material and bright highlights bloom, so the light marks danger instead of washing over the arena |
| Vignette | Intensity 0.32, smoothness 0.45 | Frames the fight and darkens the edges, where nothing important happens |
| Colour adjustments | Contrast +10, saturation −8 | A slightly colder, muted Deepnest. The telegraphs stay the most saturated things on screen. |
| Chromatic aberration | 0 at rest | Used only for events (below) |

`ArenaPostFX` changes these during the fight:

| Moment | Change |
| --- | --- |
| Phase change | The vignette closes in (+0.2) and chromatic aberration rises to 0.8 |
| Knight hit | A short 0.3 s chromatic jolt |
| Knight on his last mask | A tighter, slowly breathing red vignette |

It works on a runtime copy of the profile, so play sessions never change the asset.

---

## 4. Audio production pass

### 4.1 Mix and balance

| Layer | Sounds | Volume (0–1) | Notes |
| --- | --- | --- | --- |
| Boss voice | Notice, phase-2 cry, death cry, death fall | 0.8–1.0 | Loudest layer: the story beats |
| Attacks | Throw charge and release, slam warning, drop and impact, eruption, dash charge and whoosh | 0.6–0.9 | The release and impact are louder than their warnings |
| Movement | Rise and return whooshes | 0.4–0.6 | Under the attacks |
| Fireball loop | Crackle carried by each thrown flame | 0.35 | Locates flames without masking attacks |
| Presence | Low drone around the boss | 0.25 | A bed under the fight. It fades in and out with the boss. |
| Knight | Swings (5 variants), jumps, dash, hurt, heal, landings, footsteps | Phase 2 levels | Unchanged in Phase 3, except for the `sword_5` click fix (P3-02) |
| Music | Deepnest theme, Pure Vessel (boss), Boss Defeat sting, title theme | Music slider | Streamed from disk |

- **Two independent sliders:** **Sound** drives `AudioListener.volume`; music sources ignore it and follow **Music**. Both are saved in `PlayerPrefs`.
- **Mastering:** every boss sound was trimmed and faded, resampled to 48 kHz, and dithered to 16-bit.
  - The fireball loop and drone were given equal-power crossfades so they loop without clicks.
  - The phase-2 cry is layered: a high voice, a detuned chorus and an echo.
  - The cry's pitch was raised so it reads as a high, feminine cry rather than a monster's roar.

### 4.2 Event-driven SFX

- **Event-driven:** `SummonerAudio` listens to the boss's state events (`StateEntered`, `Noticed`, `FlameThrown`). It never polls the boss.
- **Charge-ups are lined up to their attack.** Each charge clip has an "align point", the moment its swell peaks. The clip starts so that point lands exactly as the attack fires. Phase 2's shorter charges therefore start later into the same clip, and the sound always matches the timing.
- **The flame's crackle travels with it.** Each thrown flame carries its own looping source. It stops on impact, and is reset when the flame returns to the pool.
- **Six-voice pool.** One-shots rotate through six sources, so overlapping sounds don't cut each other off and no sources are created during play.
- **Sounds outlive the boss.** The voice object follows the boss but isn't its child, so the death cry keeps playing after the boss fades out.
- **Timing offsets:** the phase-2 cry starts 0.35 s into the camera pan, and the death fall starts 0.3 s after the cry, as the boss sinks.

### 4.3 Music integration

- **Gate slam:** the area theme fades out and the boss music starts 0.6 s later.
- **Boss death:** the victory sting plays, then the area theme returns for the totem room.
- **Knight death:** the music fades.
- **Pause:** sound effects pause; music continues at half volume.
- **Totem restart:** fades to black and reloads, so the music restarts with the fight.
- **No stretching:** all fades use unscaled time, so hit-stop and pause don't stretch them.

### 4.4 Spatial audio

- **The Knight's sounds are 2D**, since the camera always follows him.
- **The boss's sounds are partly positional** (spatial blend 0.7, linear roll-off from 14 to 45 units). They pan left and right with the boss, so the player can hear which side an attack comes from.
- **They never get quieter in the arena.** The camera is about 10 units away, inside the 14-unit minimum distance.
- **The full 3D model isn't needed.** It would only add distance falloff, which a single-room side view doesn't need.
- **Web build:** browsers support only Unity's basic audio features. The game uses no AudioMixer effects (all processing is baked into the files), so it sounds the same in the browser.

---

## 5. Performance and optimization report

Full analysis: [`profiling.md`](profiling.md).

### 5.1 Method and target

- **Target:** 60 FPS (16.7 ms per frame) at 1920 × 1080.
- **Test machine:** Ryzen 5 5600X, RTX 3070, 32 GB DDR4, Windows 11, 165 Hz monitor.
- **Capture:** Unity Profiler (CPU, GPU, Highlights). It covers two full fights, the last 2,000 frames, from Editor Play mode. The per-frame data is in [`media/frame_times.csv`](media/frame_times.csv).

### 5.2 Results

![Frame times over the last 2,000 profiled frames](media/frame_times.png)

| Per frame | Median | 95th percentile | 99th percentile |
| --- | --- | --- | --- |
| CPU (main thread) | 1.70 ms | 2.22 ms | 7.24 ms |
| GPU | 1.59 ms | 2.17 ms | 2.80 ms |

- **98.9% of frames** fit the 16.7 ms budget; 98.1% fit the monitor's 6.1 ms (165 Hz).
- A normal frame uses about **10% of the budget**, including post-processing and the custom shader.

### 5.3 Bottlenecks identified and fixes

| Finding | Analysis | Outcome |
| --- | --- | --- |
| Periodic 40 ms hitch (8 times, every 220–280 frames) | Profiler Hierarchy for frame 33303: EditorLoop 37.38 ms (96.8%), PlayerLoop 0.86 ms ([screenshot](media/hitch_frame_33303.png)) | Editor-only work; no game change needed (P3-06) |
| 399 ms frame | The arena reloading between runs | Hidden behind the fade to black (P3-07) |
| Phase 2 recurring allocation (368 B/frame) | From `CinemachineBrain.OnGUI`, which runs only in the Editor | No game allocation per frame |

![Profiler hierarchy for hitch frame 33303](media/hitch_frame_33303.png)

Optimizations built into the game:

- **No gameplay allocations.**
  - **Pooling:** boss flames, floor markers, hit sparks, dash afterimages and the boss's audio voices all come from fixed pools.
  - **Shared materials:** hit flashes use a `MaterialPropertyBlock`, so no material is ever copied per hit.
- **Cheap effects:** the flames' glow is part of their material and bloom, not extra 2D lights.
- **Audio memory:** music streams from disk (Vorbis); the boss's loops stay compressed in memory.
- **UI:** menus, HUD and touch controls are built once when the scene loads, then shown and hidden.
- **Web build size:** about 28 MB to download, so it loads quickly on phones.

---

## 6. Bug triage and stability log

Full log, with causes: [`bug_log.md`](bug_log.md). Severity: Blocker, High, Medium, Low.

### 6.1 Phase 3 issues

| # | Issue | Severity | Resolution | Status |
| --- | --- | --- | --- | --- |
| P3-01 | Commercial font (Trajan Pro) in a public repository | Medium | Replaced with Cinzel Decorative (SIL OFL); license and credit added | Fixed |
| P3-02 | Click at the end of a nail swing sound | Low | Trimmed before the click | Fixed |
| P3-03 | Nail-upgrade pictures imported as fragments | Medium | Totem tool switches them to single sprites | Fixed |
| P3-04 | Stray sprite piece in the controller picture | Low | Erased and cropped | Fixed |
| P3-05 | Boss stayed hittable after reaching half health | Medium | Damage clamped at the threshold; phase change starts at once | Fixed |
| P3-06 | 40 ms periodic hitch | Medium | Editor work, not the game | Closed (Editor only) |
| P3-07 | 399 ms frame | Low | Scene reload behind the fade | Closed (expected) |
| P3-08 | 2 of 4 playtesters unsure where to go after the first kill | Low | Left as is for v1.0; signposting is future work (section 9) | Open (known issue) |
| P3-09 | Windows build showed touch controls on a PC that reports touch hardware | Medium | On PCs the controls now wait for a real touch before appearing | Fixed |

The Phase 2 open issues are resolved as follows:
- **Real boss:** done.
- **Boss health bar and intro:** done.
- **Placeholder font:** done.
- **External playtests:** done (section 2.5).
- **Development-build capture and retry time:** closed. The Editor capture's only spikes were the Editor itself and the scene reload, which is also the cost of a retry.

### 6.2 Stability measures

- **Full scene reloads.** Every restart (retry, totem upgrade, fight again) reloads the arena, so encounter state can't go stale.
- **Global state reset before every scene load:** time scale, audio pause and the input map are restored in one place.
- **Static events and statics are cleared** when Play mode starts (`RuntimeInitializeOnLoadMethod`), so no subscriber or flag survives between sessions.
- **Clean shutdown:** the boss's background drone stops when the boss is disabled. Menus stop only the specific fade they replace, never all coroutines, so a fade in progress can't freeze (a Phase 3 fix in the title menu).

### 6.3 Known issues in the release

| Issue | Severity | Note |
| --- | --- | --- |
| **Quit Game** does nothing in the web build | Low | Browsers don't let a page close itself |
| Touch controls may sit partly under an iPhone's notch in landscape | Low | Not yet tested on a notched iPhone |
| Web: no sound until the first tap; orientation not locked | Low | Browser rules; the player turns the phone sideways |
| The way to the totem after a kill isn't signposted (P3-08) | Low | Players find the open right gate on their own |

---

## 7. Final presentation package

### 7.1 Demo plan (about 6 minutes)

| Time | Show | Point to make (competency) |
| --- | --- | --- |
| 0:00 | Title → controls screen → tunnel | Game-state flow, UI/UX |
| 0:40 | Gates slam, music change, boss intro and health bar | Event-driven audio, music integration |
| 1:10 | Phase 1: throw, slam, dash; pogo and heal | Boss FSM, collision, player kit, telegraphs |
| 2:30 | Half health: held Knight, camera pan, cry, post-processing | Camera, post-processing, spatial audio |
| 3:10 | Phase 2 random slam; win | AI phase scaling |
| 3:40 | Totem: choose Nail → restart at fight 2 (60 HP) | Run loop, difficulty table |
| 4:30 | Pause → Controls; Settings sliders | UI, mixing |
| 5:00 | Phone: web build with touch controls | Touch input, web build |
| 5:30 | Profiler graph and bug log | Performance, debugging |

**Backup plan:** if the live build fails, play the fallback video below. Keep the Windows build on a USB drive as well.

### 7.2 Fallback video

https://www.youtube.com/watch?v=eybw06y1Cu8

### 7.3 Repository cleanup notes

- **Removed from the project:**
  - Trajan Pro font files (P3-01)
  - the original, unedited Sonniss source files
  - unused egg, cocoon and corpse props
  - `boss_battle.wav` and the unused Sisters of Battle track
- **Kept out of the repository:**
  - builds (`/Builds/` is ignored)
  - the 183 MB profiler capture (over GitHub's 100 MB limit). `/ProfilerCaptures/` is ignored, and the capture is attached to the release instead.
  - Unity's `*_BurstDebugInformation_DoNotShip` folders, which are left out of the release zips
  - Editor-generated folders
- **Large binaries** (`.png`, `.wav`, `.ogg`, `.mp3`, `.psd`) are stored with Git LFS.
- **Documentation:**
  - README updated for Phase 3: boss attacks, run loop, touch controls, web build, team
  - credits complete, including the boss artist, the Sonniss libraries and the font license

---

## 8. Production and collaboration

- **Branches:**
  - **Phase 2:** each side was built on its own feature branch and merged into `main` through pull requests with merge commits (not squash), so each feature's history stays readable.
    - `a/player-knight`: the player
    - `b/hallowed-summoner`: the boss
  - **Phase 3:** the changes go directly onto `main`. The two sides were already integrated, and every Phase 3 feature touched both.
- **Tags:** `v0.2-phase2` marks the checkpoint and `v1.0-final` the release.
- **Tracking:** the Project board **The Hallowed Summoner - Production** (Backlog, Ready, In Progress, Review, Done) has one issue per planned task, T01–T14: https://github.com/users/WackAjmi/projects/1
- **Milestones** followed the Phase 1 plan:

  | Milestone | Status |
  | --- | --- |
  | Feature complete | Done (three attacks, two phases, heal, HUD, pause, audio) |
  | Presentation pass | Done (visual and audio passes) |
  | Validation and release | Playtests, profiling, bug log, builds, this report |

- **Reproducible scenes.** Editor tools under **Tools → Hollow Warden** rebuild each part of a scene from code:
  - arena, menus and boss
  - boss sounds
  - totem room
  - visual polish

  A broken scene can therefore be rebuilt, and changes are reviewable as code rather than scene diffs.
- **Documentation per phase:** proposal, checkpoint, this report, bug log, profiling report and credits, all in `docs/`.
- **Process rule (from Phase 2):** input and project-settings files are edited only inside Unity, never on disk while the Editor is open.

### Task status against the Phase 1 plan

| ID | Task | Status |
| --- | --- | --- |
| T05, T06, T08 | Boss state machine, attacks, phase transition, attack selection | Done (plus the Dash) |
| T09 | HUD, prompts, pause, volume controls | Done (boss bar, controls screen, touch) |
| T10 | Sprites, animation, effects | Done |
| T11 | Music, warning cues, credits | Done |
| T12 | Profiling and restart stability | Done (section 5) |
| T13 | External playtests | Done: 4 testers (section 2.5) |
| T14 | Final build and documentation | Done: Windows and web builds, README and this report |

---

## 9. Team postmortem

### What worked

- **Decoupling through events.** Because the boss only talks through `GameEvents`, the real boss replaced the Phase 2 placeholder with no changes to gates, music, HUD or menus. The Phase 3 phase-change cinematic needed one new event.
- **One state machine with events.** The single `Enter(state)` function made new behaviour cheap to add:
  - the boss's audio was added without touching attack code;
  - the Dash was three new states, one weight and one sound setup.
- **Data-driven tuning.** The difficulty table, attack weights, phase-2 multipliers and sound volumes are Inspector fields, so balancing needed no code changes.
- **Full scene reloads for every restart** made the new run loop (upgrade → restart) safe almost for free.
- **Building scenes and UI from code** made every change reviewable and repeatable, and let the same menus serve keyboard, gamepad, mouse and touch.
- **Evidence-first debugging.** The "lag" was traced to the Editor rather than tuned blindly, and each bug was logged with its cause.

### What failed or went less well

- **Commits came in large batches.** Most Phase 3 work stayed uncommitted until the end of the phase instead of being committed feature by feature. Smaller commits would have given better history and safer rollbacks.
- **The way forward after the first kill isn't signposted.** Two of four playtesters weren't sure where to go once the boss died. Only the right gate opens, but nothing draws the eye to it.
- **Licensing was checked late.** A commercial font sat in a public repository until Phase 3 (P3-01). Asset licences should be checked when an asset is added.
- **Scope grew past the plan:** a third attack, upgrades, difficulty tiers, touch and web. Each was done after the required scope was stable, but the plan said "no new systems in the release weeks", and these were added then.

### What would be next

- **Signposting:** draw attention to the open right gate after a kill, for example a short camera pan to it or a light over the doorway.
- **Measurement:** profile a development build on a mid-range laptop and on a phone.
- **Mobile polish:** keep touch controls inside the notch's safe area, hide **Quit Game** on the web, and make native Android and iOS builds.
- **Audio:** move to an AudioMixer with music ducking under the boss's cry and the victory sting.
- **Content:** a third phase or a second boss; save the run between sessions; accessibility options (rebinding menu, high-contrast telegraphs).
- **Process:** small, frequent commits (or one pull request per feature) with the issue linked, from the start of a phase.
