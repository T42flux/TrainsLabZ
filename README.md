# TrainzLab Build 98 source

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
