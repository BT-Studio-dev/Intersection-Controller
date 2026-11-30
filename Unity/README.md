# Intersection Controller — Unity PC (Windows) Project

Original, **100% ad-free** Unity PC implementation of the intersection
traffic-light controller game. Zero external art assets, zero analytics, zero
ad SDKs (`Packages/manifest.json` excludes Unity Ads / Analytics / IAP).

## Ready to Open & Build

`Assets/Scenes/Main.unity` is already configured in
`ProjectSettings/EditorBuildSettings.asset`, and
`Assets/Scripts/IntersectionController.cs` boots automatically on scene load via
`[RuntimeInitializeOnLoadMethod]`.

### Local Build in Unity Hub

| Target OS | Recommended Unity Version |
| --- | --- |
| **Windows 7 SP1 / 10 / 11** | **Unity 2020.3 LTS** (`2020.3.48f1`, pinned in `ProjectSettings/ProjectVersion.txt`) |
| **Windows 10 / 11** | Unity 2021.3 LTS / 2022.3 LTS / Unity 6 |

1. Open **Unity Hub → Add → Add project from disk** and select this `Unity/` folder.
2. Open `Assets/Scenes/Main.unity` and press **Play**, or go to **File → Build Settings → PC, Mac & Linux Standalone (Windows x86_64) → Build**.

### Automated GitHub Actions Build

`.github/workflows/build.yml` includes a `unity-windows` job powered by
`game-ci/unity-builder@v4`. To enable automated Unity Engine player builds in
GitHub Actions, add these three repository secrets (**Settings → Secrets and variables → Actions**):

- `UNITY_LICENSE` (contents of your `.ulf` Unity Personal/Plus/Pro license file)
- `UNITY_EMAIL`
- `UNITY_PASSWORD`

Even without Unity secrets configured, the `windows-pc` job in the same workflow
automatically compiles a standalone native Windows PC `.exe`
(`IntersectionController.exe` for Windows 7 / 10 / 11) on every run.
