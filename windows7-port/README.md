# Intersection Controller — Windows 7 Desktop Edition

A standalone, offline desktop compatibility edition built from the **60 playable maps and preview art supplied in the APK**. It runs with the Java 8 desktop runtime and does **not** use Android, an emulator, OpenGL, LibGDX native libraries, or any online service.

This is a clean desktop implementation of the core traffic-light gameplay. It is **not a complete recovery of the original LibGDX engine**: online accounts, advertisements, Firebase, the original editor, and other engine-specific features are not included.

## Play on Windows 7

1. Install a **Windows 7-compatible Java 8 runtime** (32-bit or 64-bit, matching Windows).
2. Open the `release` folder.
3. Double-click **`play-windows7.bat`**.

You can also run the JAR directly:

```bat
javaw -Xmx512m -jar release\IntersectionController.jar
```

The package targets **Java 8 bytecode (class-file version 52)** for Windows 7 compatibility.

## Controls

| Input | Action |
| --- | --- |
| Click a traffic light | Toggle that light between red and green |
| `1` | Toggle the east/west light group |
| `2` | Toggle the north/south light group |
| `Space` | Pause or resume |
| `R` | Restart the current map |
| `Esc` | Return to level selection |
| `F` | Fit the whole map back into the window |
| Mouse drag | Pan |
| Mouse wheel | Zoom |

Clear vehicles by letting them leave the road network. The shift lasts three minutes and becomes busier over time. **Three collisions end the shift.** Best scores are stored locally on the computer; there is no account or cloud synchronization.

## Included content

- World 1: 12 maps
- World 2: 12 maps
- World 3: 12 maps
- Simulation 1: 12 maps
- Simulation 2: 12 maps

The original background/editor-only maps are intentionally not listed as playable levels.

## Build from source

A JDK is required only for rebuilding, not for playing.

On Windows:

```bat
build.bat
```

On Linux/macOS:

```sh
./build.sh
```

The build creates `release/IntersectionController.jar`.

## GitHub Actions

`.github/workflows/windows7-build.yml` builds the project on `windows-latest` with Temurin JDK 8, runs verification, checks for Java 8 class-file version 52, renders a gameplay screenshot, and uploads **`IntersectionController-Windows7`** as a downloadable artifact.

The workflow can also be started manually with **Run workflow**. GitHub does not provide a native Windows 7 runner, so a final manual launch on an actual Windows 7 machine is still recommended.

Generated JAR and ZIP files are CI artifacts and are intentionally excluded from Git.

## Verification

Run the headless checks after building:

```sh
java -jar release/IntersectionController.jar --verify
```

The checks load all 60 maps and previews, validate road networks and controllable lights, toggle a signal, confirm that vehicles clear the network in five sixty-second simulations, and complete one full three-minute shift.

Generate a screenshot without opening a window:

```sh
java -jar release/IntersectionController.jar --screenshot screenshots/windows7-edition.png 0
```

## Source layout

- `TrzMap.java` — gzip and original `.trzmap` reader
- `RoadNetwork.java` — directed road graph
- `GameSimulation.java` — vehicles, traffic lights, collisions, scoring, and shift timing
- `GameRenderer.java` — resolution-independent Java 2D renderer
- `GamePanel.java` — gameplay window and controls
- `LevelSelectPanel.java` — world/map browser and original preview thumbnails
- `SmokeTest.java` — headless verification

Original map and preview resources remain the property of their respective rights holders. Their inclusion here does not relicense them as open source.
