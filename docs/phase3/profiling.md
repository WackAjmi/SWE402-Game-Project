# Phase 3 – Profiling

Evidence for the "profiling and stability" part of the Phase 3 rubric.

## How it was captured

- **Tool:** Unity Profiler (Unity 6000.5.11f1), CPU, GPU and Highlights modules.
- **Build:** Editor Play mode, Arena scene, starting from the Title screen.
- **Session:** two full runs against the Hallowed Summoner. The Profiler keeps the last 2,000 frames,
  which are the frames analysed here (frames 33103–35102).
- **Raw capture:** `The_Hallowed_Summoner_Profiler_Captured_Two_Runs.data` (183 MB, kept out of the
  repository because it is over GitHub's 100 MB file limit; open it in Window > Analysis > Profiler > Load).
- **Extracted data:** per-frame CPU and GPU times from the capture's Highlights data are in
  [`media/frame_times.csv`](media/frame_times.csv).

## Target

**60 FPS, a 16.7 ms frame budget**, on the hardware below.

| | |
|---|---|
| Machine | Desktop PC (ASUS motherboard) |
| CPU | AMD Ryzen 5 5600X |
| GPU | NVIDIA GeForce RTX 3070 |
| RAM | 32 GB DDR4 |
| OS | Windows 11 (build 26300) |
| Display | 165 Hz monitor |

## Results

![Frame times over the last 2,000 profiled frames](media/frame_times.png)

| Per frame | Median | 95th percentile | 99th percentile | Worst | Frames over 16.7 ms |
|---|---|---|---|---|---|
| CPU, main thread (active time) | 1.70 ms | 2.22 ms | 7.24 ms | 834 ms | 17 of 2,000 |
| GPU | 1.59 ms | 2.17 ms | 2.80 ms | 41.8 ms | 6 of 1,796 timed |

- **1,977 of 2,000 frames (98.9%) finished within the 16.7 ms budget** on both CPU and GPU. The 23 that
  didn't are Editor work and scene loading, not gameplay (see Findings).
- In normal play a frame uses about **1.7 ms of CPU and 1.6 ms of GPU, roughly 10% of the budget**,
  so the 60 FPS target is met with a large margin.
- The test monitor runs at 165 Hz (6.1 ms per frame): **1,962 of 2,000 frames (98.1%) also fit that
  tighter budget**, so outside the hitches below the game keeps up with the display's full refresh rate.
- GPU timings were not reported for 204 frames; this is normal for the Editor's GPU profiler and those frames
  are left out of the GPU figures.

## Findings

1. **Steady state is cheap.** The arena, the boss, post-processing (bloom, vignette, colour grade) and the
   custom sprite shader together stay around 1.5–1.8 ms per frame. The second run (after frame 34070)
   was slightly lighter than the first (median 1.49 ms against 1.83 ms).
2. **A periodic hitch of about 40 ms, caused by the Editor, not the game.** Eight times in the capture,
   2–3 consecutive frames take 38–41 ms, roughly every 220–280 frames. Inspecting one of them (frame 33303)
   in the Profiler's Hierarchy view shows where the time goes
   ([screenshot](media/hitch_frame_33303.png)):

   | Main thread, frame 33303 | Time | Share |
   |---|---|---|
   | EditorLoop (the Unity Editor's own work) | 37.38 ms | 96.8% |
   | PlayerLoop (the game) | 0.86 ms | 2.2% |
   | Profiler overhead | 0.33 ms | 0.8% |

   The game itself used under 1 ms in that frame, the same as any other frame. The hitch is periodic Editor
   work during Play mode and does not exist in a standalone build, so it is logged as
   [P3-06 in the bug triage log](bug_log.md), closed as Editor-only. Every frame of actual gameplay is within budget.
3. **Two long frames that are not gameplay.**
   - **399 ms at frame 34070:** most likely the arena reloading between the two runs (it happens behind
     the fade to black).
   - **834 ms at frame 35102:** the last frame of the capture, when Play mode was stopped.

## Limits of this capture

- It was recorded in the Editor, which adds its own overhead. A Development Build would give cleaner numbers.
- The Highlights data records how long the CPU and GPU were busy each frame, not the time between frames,
  so it shows the budget is met rather than measuring frames per second directly. With VSync on, every
  frame that fits the budget is shown at the monitor's refresh rate (165 Hz on the test machine).
