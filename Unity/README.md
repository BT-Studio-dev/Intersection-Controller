# Intersection Controller — Unity PC (Windows) edition

Original, **ad-free** Unity implementation of the intersection traffic-light
controller. No external assets are needed — the whole scene (roads, lights,
cars) is generated at runtime by a single script.

## 1. Install Unity

| Target | Recommended Unity version |
| --- | --- |
| **Windows 7** build | **Unity 2019.4 LTS or 2020.3 LTS** (last versions whose *players* run on Windows 7 SP1, DX11) — this project ships `ProjectVersion.txt` = `2020.3.48f1` |
| **Windows 10 / 11** build | Any newer LTS (2021.3 / 2022.3 / 6) |

Install via Unity Hub.

## 2. Create the project

1. Unity Hub → **New project** → template **2D** → pick any Unity version above.
2. Copy this `Unity/Assets` folder into the new project (replace `Assets`).
3. Open the default empty scene, create an empty GameObject named **`Game`**,
   and attach **`Assets/Scripts/IntersectionController.cs`** to it.
4. Press **Play** — the game builds the intersection automatically.

## 3. Build for Windows

**File → Build Settings → PC, Mac & Linux Standalone → Target Platform: Windows,
Architecture: x86_64 → Build.** Run the produced `.exe` — no ads, no network,
works fully offline.

## Controls

| Action | Input |
| --- | --- |
| Switch green direction | Click a traffic light or press **Space** |
| Auto mode (AI cycles lights) | **A** or the Auto button |
| Day / night | **N** |
| Pause / resume | **P** |
| Restart | **R** |

Score 10 points per car that completes its route; 3 crashes = game over.
Best score is stored in PlayerPrefs.
