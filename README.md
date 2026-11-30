# Intersection-Controller — Windows PC Edition (7 / 10 / 11, Ad-Free)

Original, **100% ad-free**, fully offline Windows PC implementation of
*Intersection Controller* (v1.22.1 gameplay mechanics: manual 4-way traffic
signal control, simulation/auto mode, curved turning lanes, day/night cycle,
crash physics, and progressive traffic density).

**Zero ads · Zero trackers · Zero in-app purchases · Zero network calls.**

## Download Windows PC Build (`.exe`) from GitHub Actions

Every push and workflow run builds a ready-to-run standalone Windows executable
(**`IntersectionController.exe`**, single-file native `.exe` compatible out of
the box with **Windows 7 SP1, Windows 10, and Windows 11**):

1. Open the [**Actions**](../../actions) tab on GitHub.
2. Click the latest **Build** workflow run.
3. Download **`IntersectionController-Windows-PC`** under **Artifacts**, unzip,
   and run **`IntersectionController.exe`**.

## Project Structure

- **`Unity/`** — Complete **Unity PC project** (`Assets/Scenes/Main.unity`,
  `Assets/Scripts/IntersectionController.cs`, `Packages/manifest.json`,
  `ProjectSettings/`). Pinned to Unity `2020.3.48f1` LTS so built players run on
  Windows 7 SP1 as well as Windows 10/11. Also wired up to
  `game-ci/unity-builder@v4` in GitHub Actions when `UNITY_LICENSE` secrets are set.
- **`WindowsPC/IntersectionControllerWin.cs`** — Standalone C# Windows desktop
  build compiled automatically on `windows-latest` in GitHub Actions into
  `IntersectionController.exe` with zero external dependencies.
- **`.github/workflows/build.yml`** — GitHub Actions CI/CD build workflow.

## Controls

| Action | Input |
| --- | --- |
| Switch green traffic light axis | Click any corner traffic light or press **Space** |
| Simulation / Auto mode | **A** (or click **Auto**) |
| Toggle Day / Night | **N** (or click **Day/Night**) |
| Pause / Resume | **P** |
| Restart | **R** |
| Fullscreen toggle | **F11** (`Esc` exits fullscreen) |
