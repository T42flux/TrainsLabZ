# TrainsLabZ

TrainsLabZ is a private train simulator project for Windows and Android, based on N3V Games’ **Trainz Simulator for Android**. The project uses **Trainz Simulator 1.3.7, build 57908** as its main reference. We compare the same assets and player actions in both games, and record intentional port fixes when the original leaves an asset broken or invisible.

## What you can do

- **Drive trains** in Free Drive, QuickDrive and authored sessions. Use the simple driving dial or interactive cab controls, select a train by clicking it, follow it in Chase view or explore with the free-roaming compass. The map shows trains, track, junctions and route markers. Driver also has trackside cameras, a speed and next-signal HUD, messages, and in-world instructions for session objectives.
- **Operate a railway.** Couple and uncouple wagons, set two- and three-way junctions, use turntables, and assign AI driver commands. The simulation covers signals and route occupancy, speed limits, wheel slip and sanding, derailments, electric pantographs and industry cargo. Session rules can assign drivers and objectives, control timing, or change the world as a scenario progresses.
- **Build and edit in Surveyor.** Create or edit routes and sessions, shape and paint terrain, add baseboards and water, and place scenery, splines, junctions, signals and trains. The editor has asset palettes, layers, a session and rule editor, a mini-map and placement tools for both mouse and touch. Save an edit and press F2 on Windows to try it in Driver.
- **Browse rolling stock and local assets.** Railyard previews supported vehicles. Imported Content groups assets by kind and shows author, date, preview and dependency information when available.
- **Save and resume.** Driver saves preserve the running session, and Surveyor saves preserve route and session edits. Cold-reopen checks exercise restoration after starting a new process.

## How the port has developed

| Area | Work delivered so far |
| --- | --- |
| Routes and sessions | Rebuilt route loading, track and scenery for routes including British Midlands, City and Country USA and Outback Australia. Added Black Forest and Rosworth Vale support. Highland Valley Industries and Northbay County serve as prepared Classic route fixtures for Driver, Surveyor and save/restore checks. Authored scenarios, QuickDrive, tutorials and session-rule editing each have their own test paths. |
| Simulation | Moved stock behaviour into compiled C# owners. Added and refined AI routing, rail occupancy, junction selection, signal aspects, train contacts, coupling, turntables, steam and electric operation. Kept separate checks for stock and imported rolling stock and industries. |
| Rendering and animation | Refined terrain and materials, lighting, fog, weather, water and shadows. Added and corrected signal lamps and coronas, headlights and tail lamps, smoke and scenery effects, animated wheels and rods, and rigged cab and vehicle parts. Route and vehicle LOD, reusable meshes and shared draws help keep large scenes practical. |
| Audio | Reworked locomotive engine loops and throttle transitions, speed-matched steam chuffs, horns, bells, bogie and coupler sounds, junction effects, and route and scenery ambience. Tied playback to vehicle, track and scenery owners so effects follow the relevant source. |
| Interface and controls | Reworked the route/session menus, Railyard, QuickDrive, pause and save flows, driver list and commands, tools and messages, map transitions and settings. Surveyor adds editing panels, spline handles, placement previews and search. Windows pointer and Android touch paths have separate checks. |
| Loading and performance | Reduced repeated route preparation, staged expensive content work, and measured frame time under controlled stock train workloads. Terrain, splines, scenery and rolling stock have separate loading and rendering checks. |
| Windows and Android | Built and tested Windows desktop stages and signed ARM64 Android packages, with compact content manifests and a consistent user-data layout. Added restart-based import staging and Android error display and log export. Release packages are built separately from the source snapshots. |

The comparison work uses the original’s visible behaviour and authored data where available. Comparable saves are checked at the byte or decoded-value level. Rendering, input and gameplay checks exercise the same action in both games. Port additions, including its custom camera transitions and local content browser, remain part of the project.

## Importing Trainz content

The Build 98 importer accepts assets from any Trainz version when it recognises their formats, fields and dependencies. **Trainz 12 (`trainz-build` 3.8) and older** is the full compatibility target. Newer assets may look different than in newer versions of Trainz. Routes and sessions newer than Trainz 12 are unsupported.

In **Imported Content**, choose a loose KUID asset folder or an installed `hash-*` content folder. For Download Station content, use Trainz Content Manager to obtain the asset, then choose its local folder in TrainsLabZ. Import the route, its session and their dependencies together when available. Restart TrainsLabZ to apply queued imports and removals.

Acceptance depends on the exact asset revision, its dependencies and the features it uses. The table shows how many cases in the fixed local test set passed intake on r797 on 4 December 2026.

| Content era | `trainz-build` | Passed intake |
| --- | --- | ---: |
| Ultimate Trainz Collection | 1.x | 193 / 195 |
| Trainz Railroad Simulator 2004 | 2.0–2.4 | 219 / 239 |
| TRS2006 and Trainz Classics | 2.5–2.8 | 50 / 60 |
| Trainz Simulator 2009 and 2010 | 2.9–3.4 | 134 / 153 |
| Trainz 12 | 3.5–3.8 | 42 / 63 |
| Source omits a build tag | — | 213 / 229 |

The importer still requires supported file formats and content rights. PBR materials, SpeedTree, payware and protected scripts are outside its current scope. The user-facing importer takes folders. The lab’s test set also uses archived sources so the same assets can be replayed across builds.

## Build 98 status

**0.9.8 Alpha 1 is packaged for private Android handset testing.** The signed ARM64 APK was built from r798. Package checks verified its signer, 17,223 content paths and the embedded Surveyor assembly. The final Build 98 release remains in development. This repository tracks source snapshots separately from playable builds.

- **Importer intake on r798** passed 851 of the 939 pinned Trainz 12 and older cases, with zero losses from r797. Of those, 769 passed from the selected source and 82 passed with additional local dependency providers. The Build 98 release target is 917. Rendering, gameplay, Save/F2 and cold reopen each have separate checks.
- **Newer assets** have a separate test cohort. The initial on-disk inventory reported 83 assets at builds 3.9–4.6 and 56 at 5.x. A subsequent indexed set on the r799t10 Windows development build passed 5 of 102 at builds 3.9–4.6 and 0 of 45 at 5.x. This is intake evidence for the development build. Alpha 1 remains on r798.
- **Windows checks on r798** passed 33 of 33 stock Save/F2 checks and all 288 full regression checks.
- **Android comparison** uses disposable original and port emulator profiles. Signed r796 passed paired scenery placement and save/reopen checks. Handset testing of Alpha 1 is separate.
- **Current work** includes shared legacy import and dependency support, bringing imported assets into the new event-driven C# GameScript runtime, and continued original-to-port comparisons in Driver and Surveyor. Stock routes, signals and rules continue to use their compiled C# implementations.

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
