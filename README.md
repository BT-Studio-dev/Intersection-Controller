# Intersection-Controller

## Windows PC Edition (Unity) — ad-free

The primary PC build is a **Unity project** in [`Unity/`](Unity/) — original
code, **no ads, no in-app purchases, no trackers, no network calls**.
Build it for Windows 7 (Unity 2019.4/2020.3 LTS) or Windows 10/11 (any newer
LTS). See [`Unity/README.md`](Unity/README.md) for step-by-step instructions.

## Browser fallback (7 / 10 / 11)

An original, fully offline single-file HTML build of the same game:
**`index.html`** (launch via `Launch Intersection-Controller.bat`).

### Run it

- Double-click **`Launch Intersection-Controller.bat`**, or
- open **`index.html`** in any browser (it is a single self-contained file).

Browser notes:

- **Windows 10 / 11** — any modern browser (Edge, Chrome, Firefox) works.
- **Windows 7** — use a browser that still supports Windows 7 (e.g. Firefox ESR
  or Supermium); the game itself only needs HTML5 canvas.

### How to play

Take control of the traffic lights and keep traffic flowing without crashes.

| Action | Control |
| --- | --- |
| Switch green direction | Click a traffic light, a HUD button, or press **Space** |
| Auto mode (AI cycles lights) | **A** or the Auto button |
| Day / night | **N** or the Day/Night button |
| Pause | **P** |
| Restart | **R** |

- Cars stop at red/yellow lights; green lets them through.
- Each car that completes its route scores **10 points**.
- **3 crashes = game over.** Best score is saved locally.
- Traffic gets denser every 30 seconds (level up).

### Files

- `index.html` — the complete game (HTML + CSS + JS, single file, offline)
- `Launch Intersection-Controller.bat` — one-click launcher for Windows

> Note: the Android release (`v1.22.1` XAPK on the `a` release tag) is a
> third-party app; this repository instead ships an original Windows
> implementation that is ad-free by design.
