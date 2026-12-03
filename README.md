# Intersection-Controller — Windows PC Edition (7 / 10 / 11, Ad-Free)

Original, **100% ad-free**, fully offline Windows PC & Unity PC implementation
of a multi-intersection traffic-signal control game.

> **Note on `Intersection Controller_1.22.1/`:** That folder is an unpacked
> copy of the third-party Android app by ShadowTree Software. The Windows PC
> executable (`WindowsPC/`) and Unity PC project (`Unity/`) in this repository
> do **not** decompile, patch, or bundle any bytecode or assets from that APK;
> they are 100% original clean-room C# implementations that are ad-free by
> design.

## Download Windows PC Builds (`.exe`) from GitHub Actions

Every push and workflow run compiles three ready-to-run standalone Windows
executables (with embedded Windows 7 / 8.1 / 10 / 11 compatibility manifest,
Per-Monitor DPI awareness, custom `.ico` icon, and procedural WAV audio — zero
external DLLs required):

- **`IntersectionController.exe`** — Universal AnyCPU build (Windows 7 SP1 / 10 / 11)
- **`IntersectionController-x64.exe`** — Dedicated 64-bit build (Windows 7 / 10 / 11 x64)
- **`IntersectionController-x86.exe`** — Dedicated 32-bit build (Windows 7 / 10 x86)

1. Open the [**Actions**](../../actions) tab on GitHub.
2. Click the latest **Build Windows PC** workflow run.
3. Download **`IntersectionController-Windows-PC`** under **Artifacts**, unzip,
   and launch **`IntersectionController.exe`**.

## Gameplay Features

- **4 Worlds / 8 Built-in Maps + Custom Map Editor**:
  - **Suburb:** *Maple Cross*, *Twin Elm Blvd*, *Oak Avenue*
  - **Downtown:** *Central Grid (2×2 4-intersection network)*, *Broadway Triple*
  - **Industrial:** *Harbor Rail Line* (with live trains), *Freight Depot*
  - **Highway:** *Metro Interchange*
  - **Map Editor:** Place road nodes, connect lanes, configure traffic signals,
    save `.icmap` files locally, and test-play immediately.
- **3 Game Modes:**
  - **Target Score** (reach target points within the time limit)
  - **High Score** (escalating traffic + **driver patience** rings at red lights)
  - **Simulation** (sandbox traffic flow, adjustable spawn rate, no crash game-over)
- **Vehicles & Rail:** Cars, Taxis, Buses, Semi-Trucks, Emergency Vehicles, and
  Trains. Click any vehicle to highlight its planned route or hold/release it.

## Controls

| Action | Input |
| --- | --- |
| Toggle individual traffic light | **Left-click** a signal |
| Toggle multiple traffic lights at once | **Left-click + drag (swipe)** across signals |
| Inspect vehicle route / stop vehicle | **Left-click** a vehicle |
| Pan / Zoom map camera | **Right-drag** (or Arrow keys) / **Mouse Wheel** |
| All signals Red / Flip all signals | **X** / **Space** |
| Automatic timed signal phases | **A** |
| Sound effects mute / unmute | **M** |
| Night mode / Rain weather | **N** / **W** |
| Traffic flow scale | **+** / **-** |
| Pause / Restart / Recenter / Fullscreen | **P** / **R** / **C** / **F11** |
