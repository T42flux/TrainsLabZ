# TrainsLabZ

TrainsLabZ is a private train simulator project for Windows and Android, based on N3V Games’ **Trainz Simulator for Android**. The project uses **Trainz Simulator 1.3.7, build 57908** as its main reference. We compare the same assets and player actions in both games, and record intentional port fixes when the original leaves an asset broken or invisible.

- **Driver and QuickDrive** let you run a session or explore a route, drive from the cab, switch views, operate junctions and manage consists.
- **Surveyor** is the route and session editor for terrain, scenery, track, signals, rolling stock and session rules. Save a route and use F2 on Windows to test it in Driver.
- **Railyard and Imported Content** let you browse rolling stock and local assets, preview supported vehicles and inspect missing dependencies.

## Importing Trainz content

The compatibility target is legacy Trainz content through **Trainz 12 (`trainz-build` 3.8)**. In **Imported Content**, choose a loose KUID asset folder or an installed `hash-*` content folder. For Download Station content, use Trainz Content Manager to obtain the asset, then choose its local folder in TrainsLabZ. Import the route, its session and their dependencies together when available. Restart TrainsLabZ to apply queued imports and removals.

Acceptance depends on the exact asset revision, its dependencies and the features it uses. The table shows how many cases in the fixed local test set passed intake on r797 on 4 December 2026.

| Content era | `trainz-build` | Passed intake |
| --- | --- | ---: |
| Ultimate Trainz Collection | 1.x | 193 / 195 |
| Trainz Railroad Simulator 2004 | 2.0–2.4 | 219 / 239 |
| TRS2006 and Trainz Classics | 2.5–2.8 | 50 / 60 |
| Trainz Simulator 2009 and 2010 | 2.9–3.4 | 134 / 153 |
| Trainz 12 | 3.5–3.8 | 42 / 63 |
| Source omits a build tag | — | 213 / 229 |

The current scope excludes TANE and newer formats, including TRS19 and TRS22 formats, PBR materials, SpeedTree, payware and protected scripts. The user-facing importer takes folders. The lab’s test set also uses archived sources so the same assets can be replayed across builds.

## Build 98 status

**0.9.8 is in development.** The 0.9.8 Alpha 1 Android APK is planned as a private handset test after the current batch passes. This repository tracks source snapshots separately from playable builds.

- **Importer intake on r797** passed 851 of 939 cases, up from 846 with zero losses. Of those, 769 passed from the selected source and 82 passed when tested with additional local dependency providers. This measures intake on the pinned sample. Rendering, gameplay, Save/F2 and cold reopen each have separate checks.
- **Windows checks** passed 33 of 33 stock Save/F2 checks and 69 of 69 targeted regression checks on r797. The previous r796 build passed all 288 checks in the full Windows regression.
- **Android comparison** uses disposable original and port emulator profiles. Signed r796 passed paired scenery placement and save/reopen checks. Handset testing of Alpha 1 is separate.
- **Current work** includes shared legacy import and dependency support, an event-driven C# GameScript runtime for imported assets, and continued original-to-port comparisons in Driver and Surveyor. Stock routes, signals and rules continue to use their compiled C# implementations.

This private repository carries project source and manifests. Build dependencies, third-party content, player data, signing material and APKs live outside Git.

## About this source snapshot

This snapshot records the .NET 8 desktop compile inputs for r98-526, the Android host sources
pinned by the r98-521 offline preflight, and the selected guarded Northbay and Highland
suppliers. `source-manifest.json` records each source's SHA-256 and the external desktop
dependencies. Source blobs preserve their original bytes.

## Desktop build

Use the existing TrainzLabZ artifact store and the .NET 8 SDK. Set the local path before compiling.

    $env:TrainzLabLocalArtifacts = 'D:\path\to\TrainsLabZ\artifacts'
    dotnet build .\Game93.csproj -c Release -m:1 -p:UseSharedCompilation=false

The build reads the 12 assemblies and 24 embedded resources at the manifest's artifact-relative
paths. Use the existing staged TrainzResources for gameplay. Android packaging still uses the
workspace's verified local preflight and layout recipe with its local content and signer.

For new Build 98 revisions, use the guarded suppliers in the working workspace and its usual
composition workflow. Review their output with the pinned compile manifest before bringing new
source changes into this repository. The included supplier files record the r525–r526 changes
and expect the existing workspace composer.
