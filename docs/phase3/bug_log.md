# Phase 3 – Bug triage log

Every problem found during Phase 3, with its severity, cause and outcome. Phase 2's findings (#1–#11)
are in [`../phase2/checkpoint.md`](../phase2/checkpoint.md#42-findings-and-fixes); this log continues from there.

## Severity scale

| Severity | Meaning |
|---|---|
| **Blocker** | The game or the Editor can't be used until it's fixed. |
| **High** | A core feature is broken or the project is at risk (lost work, broken scene). |
| **Medium** | A feature misbehaves or something needs fixing before release, but the game is playable. |
| **Low** | Cosmetic or minor polish. |

**Status:** *Fixed* (fixed and re-tested), *Fixed – to verify* (fixed, waiting for a playtest),
*Closed* (investigated, not a game bug), *Open*.

## Log

| # | Found | Area | Finding | Severity | Cause | Fix / outcome | Status |
|---|---|---|---|---|---|---|---|
| P3-01 | 2026-12-08 | Licensing / UI | The menus used Trajan Pro, a commercial font, committed to a public repository. | Medium | Placeholder font picked before the repository went public. | Replaced with Cinzel Decorative (SIL Open Font License) in `MenuArt`; the Trajan files are removed from the project, and the license (`OFL.txt`) and a credits entry are added. | Fixed |
| P3-02 | 2026-12-08 | Audio / Knight | A click at the end of one nail swing sound (`sword_5.wav`, at 0.356 s). | Low | A pop left at the end of the recording. | Trimmed in Audacity before the click. | Fixed |
| P3-03 | 2026-12-08 | Art import / Totem | The four nail-upgrade pictures were imported as several fragments each, so the totem menu would have shown pieces of a nail. | Medium | Imported with Sprite Mode "Multiple", which auto-sliced each picture into separate pieces. | The Build Totem Room tool switches those pictures to Sprite Mode "Single" before using them. | Fixed |
| P3-04 | 2026-12-08 | Art / Controls screen | The controller outline picture had part of another sprite under it. | Low | The picture was cut from a sprite sheet with a neighbour too close. | Stray piece erased and the picture cropped. | Fixed |
| P3-05 | 2026-12-08 | Boss / Phase 2 | After the Summoner reached half health it stayed hittable until its current attack finished, so damage meant for phase 2 landed in phase 1 and the transition could start at an awkward moment. | Medium | The phase change waited for the attack to end (a "pending" flag). | The hit that reaches half health stops there; the phase change starts at once, interrupts the attack, clears the flames and makes the boss untouchable while the Knight is held and the camera turns to it. | Fixed |
| P3-06 | 2026-12-08 | Performance | A repeating hitch of about 40 ms (2–3 frames, 8 times in 2,000 frames, every 220–280 frames) in the Editor Profiler capture. | Medium (investigated) | Profiler Hierarchy for frame 33303: EditorLoop 37.38 ms (96.8%), PlayerLoop 0.86 ms (2.2%). The Unity Editor's own periodic work during Play mode, not the game. | No game change needed; it does not occur in a standalone build. Evidence: [`profiling.md`](profiling.md), [screenshot](media/hitch_frame_33303.png). | Closed – Editor only |
| P3-07 | 2026-12-08 | Performance | One 399 ms frame in the capture (frame 34070). | Low (investigated) | The arena scene reloading between the two runs. | Expected: it happens behind the fade to black, so the player never sees a frozen frame. | Closed – expected |
| P3-08 | 2026-12-08 | UX / Game flow | In external playtests, 2 of 4 testers weren't sure where to go after the first kill. Both found the open right gate on their own. | Low | Only the right gate opens after a kill, but nothing draws the player's eye to it. | Not changed for v1.0, since every tester found the way unaided. Future work: a short camera pan to the open gate or a light over the doorway ([final report](final_report.md#9-team-postmortem), section 9). | Open – known issue |
| P3-09 | 2026-12-09 | Input / Touch | The Windows release build showed the touch controls on a friend's PC, though nobody played on a touchscreen. | Medium | The controls appeared whenever Windows reported a touch device, and many PCs report one (touch monitors, drawing tablets, some drivers). | On PCs and desktop browsers the controls are still created but stay hidden until the screen is actually touched; phones and tablets show them at once. | Fixed |

## Carried over from Phase 2 (§4.3 open issues)

| Phase 2 priority | Issue | Phase 3 outcome | Status |
|---|---|---|---|
| P1 | Placeholder boss: one attack, no phases | The Hallowed Summoner: state machine, Flame Throw, Rising Slam and Dash, two phases, half-health transition, per-run difficulty | Fixed |
| P1 | No external playtests | Four external testers played the Windows build; all beat the boss on the first attempt (33–53 s). Results in the [final report](final_report.md#25-playtesting), section 2.5; the one finding is P3-08. | Fixed (T13) |
| P2 | No development-build profiler capture | The Editor capture was analysed frame by frame in [`profiling.md`](profiling.md). Its only spikes were traced to the Editor itself (P3-06) and the scene reload (P3-07), and gameplay frames used about 10% of the budget, so a separate development-build capture was not needed. | Closed (T12) |
| P2 | No boss health bar or intro | Boss health bar and intro (notice, descent) added | Fixed |
| P3 | Built-in placeholder font | Cinzel Decorative (see P3-01) | Fixed |
| P3 | Retry time not measured | A retry is a full scene reload. Its cost appears in the capture as the single 399 ms reload frame (P3-07), which happens behind the fade to black. | Closed (T12) |

## Verification

Every Phase 3 feature was checked in play on 2026-12-08: the totem room and upgrades, the boss sounds,
the half-health transition, post-processing and the white hit flashes, the difficulty table through
fight 9, the controls screen, the Dash, the touch controls and the totem's exit arrow, and the fixes above.
The four external playtests (P3-08) used the Windows build.
