#!/usr/bin/env python3
"""Compile the live World Origin selector and Find callback against source cases."""

import argparse
import json
from pathlib import Path
import runpy
import shutil
import subprocess
import tempfile

from verify_r649_surveyor_camera_tools98 import ARTIFACTS, HERE, STAGE, between, digest


BASE = ARTIFACTS / "desktop-r98-652/files/src/Game"
SUPPLIER = HERE / "surveyor_world_origin_find_r65298.py"
LEGACY_SUPPLIER = HERE / "surveyor_world_origin_legacy_r65398.py"
ORIGINAL = HERE / "r652-original-world-origin-marker98.json"
STOCK = HERE / "r652-stock-world-origin-actors98.json"
PATHS = ["src/Engine/Surveyor/ManagedS1/SurveyorS1Source.cs", "Build96/SurveyorEditorSession.Tools96.cs",
         "Build96/TrainzLabWindow.SurveyorDialogs96.cs", "Build98/SurveyorBookmarks98.cs"]


FIXTURE = r'''
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

static class SurveyorNativeRecords
{
    public static Dictionary<uint,SurveyorNativeCoordinate> Poses = new();
    public static SurveyorNativeActor ReadActorFrame98(byte[] data,SurveyorNativeRecord row) =>
        new(row.Id,row.Tag,row.Asset,Poses.TryGetValue(row.Id,out var pos) ? pos : throw new InvalidDataException(),0,0,0,0,[]);
}

sealed class SourceBank(params SurveyorNativeRecord[] records)
{
    private byte[] _bytes = [];
    private readonly SurveyorNativeRecord[] _currentObsRows98 = records;
    private static void Ready() { }
__READ_MARKERS__
}

sealed class Editor(SourceBank route, SourceBank profile)
{
    private static void Ready(bool mutation) { }
    private SourceBank Source(bool session) => session ? profile : route;
__FIND_SINGLETON__
}

static class SurveyorSourcePacketView96
{
    public static Vector3 World(SurveyorNativeCoordinate p) => new((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));
}

readonly record struct View(SurveyorNativeCoordinate Pivot,float Distance,float Inclination,float NativeYaw);

sealed class Window(Editor editor,bool loaded)
{
    private readonly Editor _surveyorEditor90 = editor;
    public View? Orbit;
    public bool Compass;
    private bool SurveyorRoamAdopt96() => true;
    private float? TerrainHeightAt(float x,float z) => loaded || x == 0 && z == 0 ? 7f : null;
    private void PlaceFreeRoamCompassAt(Vector3 point) => Compass = true;
    private void ApplySurveyorBookmarkOrbit98(View source,bool showCompass) => (Orbit,Compass) = (source,showCompass);
    internal sealed class Roam { public Vector3? Goal; public void SetTarget(Vector3 value) => Goal = value; }
    internal readonly Roam _svRoam96 = new();
    internal void Find() => FindSurveyorWorldOrigin98();
__FIND_CALLBACK__
}

static class CheckFind
{
    static SurveyorNativeRecord Record(uint id,uint tag=0x6d4f424a,uint author=44179) => new(id,tag,new(60014,author),0,0,0);
    static SurveyorNativeCoordinate Read(JsonElement p) => SurveyorNativeCoordinate.FromLocal(
        p[0].GetInt16(),p[1].GetInt16(),p[2].GetSingle(),p[3].GetSingle(),p[4].GetSingle());
    static void Require(bool passed,string name)
    {
        if(!passed)throw new InvalidOperationException(name);
        Console.WriteLine(name);
    }
    static int Main(string[] args)
    {
        using var original = JsonDocument.Parse(File.ReadAllText(args[0]));
        foreach (var c in original.RootElement.GetProperty("find").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString()!;
            var events = c.GetProperty("events");
            var marker = SurveyorNativeCoordinate.FromLocal(0,2,4.5f,60,38.25f);
            SurveyorNativeRecords.Poses[117] = marker;
            var window = new Window(new(new SourceBank(events.GetArrayLength() == 1 ? [] : [Record(117)]), new SourceBank()),
                name == "ten metres west");
            window.Find();
            if (events.GetArrayLength() == 1)
                Require(window.Orbit is null && window._svRoam96.Goal == new Vector3(0,7,0) && window.Compass,
                    "Absent original binding keeps the port fallback");
            else
                Require(window.Orbit == new View(Read(events[2][1]),30f,1f,MathF.PI*.5f) && window.Compass && window._svRoam96.Goal is null,
                    $"Original Find {name}");
        }

        using var stock = JsonDocument.Parse(File.ReadAllText(args[1]));
        foreach (var row in stock.RootElement.GetProperty("rows").EnumerateArray())
        {
            if (row.GetProperty("count").GetInt32() != 1) continue;
            var pose = row.GetProperty("poses")[0];
            uint id = pose.GetProperty("id").GetUInt32();
            var marker = Read(pose.GetProperty("position"));
            SurveyorNativeRecords.Poses[id] = marker;
            uint tag = Convert.ToUInt32(pose.GetProperty("tag").GetString(), 16);
            var latest = new Editor(new SourceBank(Record(id,tag)), new SourceBank());
            var window = new Window(latest,true);
            window.Find();
            var expected = marker with { XBits=BitConverter.SingleToUInt32Bits(marker.X-10f) };
            Require(latest.WorldOriginMarker98() == marker && window.Orbit == new View(expected,30f,1f,MathF.PI*.5f),
                $"Stock typed actor {id} supplies the Find orbit");
        }

        var sessionOnly = new Editor(new SourceBank(),new SourceBank(Record(117)));
        Require(sessionOnly.WorldOriginMarker98() == SurveyorNativeRecords.Poses[117], "Unique admitted session-bank marker");
        var both = new Editor(new SourceBank(Record(117)),new SourceBank(Record(117)));
        Require(both.WorldOriginMarker98() is null, "Duplicate marker families are ambiguous");
        var unknownTag = new Editor(new SourceBank(Record(117,0)),new SourceBank());
        Require(unknownTag.WorldOriginMarker98() is null, "Unexpected actor tag keeps fallback");
        var unreadable = new Editor(new SourceBank(Record(0)),new SourceBank());
        Require(unreadable.WorldOriginMarker98() is null, "Unparseable actor keeps fallback");
        var otherRevision = new Editor(new SourceBank(Record(117,author:44179u | 1u<<25)),new SourceBank());
        Require(otherRevision.WorldOriginMarker98() is null, "Other asset revision keeps fallback");
        return 0;
    }
}
'''


def main(legacy_marker):
    sources = {Path(path).name: (BASE / path).read_text(encoding="utf-8-sig") for path in PATHS}

    def edit(name, old, new):
        assert sources[name].count(old) == 1, (name, old)
        sources[name] = sources[name].replace(old, new, 1)

    runpy.run_path(str(SUPPLIER), init_globals={"edit": edit})
    if legacy_marker:
        runpy.run_path(str(LEGACY_SUPPLIER), init_globals={"edit": edit})
    fixture = FIXTURE.replace("__READ_MARKERS__", between(sources["SurveyorS1Source.cs"],
        "    internal IEnumerable<SurveyorNativeCoordinate?> WorldOriginMarkers98", "    private SurveyorNativeActor ActorFromSnapshot04"))
    fixture = fixture.replace("__FIND_SINGLETON__", between(sources["SurveyorEditorSession.Tools96.cs"],
        "    internal SurveyorNativeCoordinate? WorldOriginMarker98", "    internal (SurveyorEditorActor Actor,string Name,Vector3 World)[] FindIndustryRows98"))
    fixture = fixture.replace("__FIND_CALLBACK__", between(sources["SurveyorBookmarks98.cs"],
        "        private void FindSurveyorWorldOrigin98", "        private void RestoreSurveyorBookmark98"))
    assert 'd.Commands["WOFD"] = () => { CloseSurveyorDialog96(false); FindSurveyorWorldOrigin98(); };' in sources["TrainzLabWindow.SurveyorDialogs96.cs"]

    dotnet = Path(shutil.which("dotnet")).resolve()
    version = subprocess.check_output([dotnet, "--version"], text=True).strip()
    compiler = dotnet.parent / "sdk" / version / "Roslyn/bincore/csc.dll"
    pack = max((dotnet.parent / "packs/Microsoft.NETCore.App.Ref").glob("8.0.*"),
               key=lambda p: tuple(map(int, p.name.split(".")))) / "ref/net8.0"
    refs = [STAGE / name for name in ("TrainzLab.dll", "OpenTK.Mathematics.dll")]
    with tempfile.TemporaryDirectory(prefix="b98-origin-find-") as temp:
        work = Path(temp)
        source = work / "FindFixture.cs"
        source.write_text(fixture, encoding="utf-8")
        output = work / "FindFixture.dll"
        for ref in refs:
            shutil.copyfile(ref, work / ref.name)
        (work / "FindFixture.runtimeconfig.json").write_text(
            '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}', encoding="ascii")
        compile_run = subprocess.run([dotnet, compiler, "-nologo", "-nullable:enable", f"-out:{output}",
            *[f"-r:{path}" for path in [*pack.glob("*.dll"), *refs]], source], capture_output=True, text=True, timeout=45)
        assert compile_run.returncode == 0, compile_run.stdout + compile_run.stderr
        result = subprocess.run([dotnet, output, ORIGINAL, STOCK], capture_output=True, text=True, timeout=30)
        assert result.returncode == 0, result.stdout + result.stderr
        print(json.dumps(dict(baseRevision="r652", compilerSha256=digest(compiler), fixtureSha256=digest(source),
                          originalSha256=digest(ORIGINAL), stockSha256=digest(STOCK),
                          supplierSha256=digest(SUPPLIER), legacySupplierSha256=digest(LEGACY_SUPPLIER) if legacy_marker else None,
                          checks=result.stdout.splitlines()), indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--before-legacy-fix", action="store_true")
    main(not parser.parse_args().before_legacy_fix)
