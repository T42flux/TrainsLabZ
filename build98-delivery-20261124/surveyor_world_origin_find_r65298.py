"""Supplier edits added with wq.py."""

edit('SurveyorS1Source.cs', r'''    private SurveyorNativeActor ActorFromSnapshot04(SurveyorNativeRecord row)''',
    r'''    internal IEnumerable<SurveyorNativeCoordinate?> WorldOriginMarkers98()
    {
        Ready();
        foreach (var row in _currentObsRows98)
        {
            // ANG1 startup 0x181f58 binds this exact stock scenery asset.
            if (row.Asset is not { Content: 60014, PackedUser: 44179 }) continue;
            SurveyorNativeCoordinate? position = null;
            if (row.Tag == 0x6d4f424a)
            {
                try { position = SurveyorNativeRecords.ReadActorFrame98(_bytes, row).Position; }
                catch (Exception error) when (error is InvalidDataException or NotSupportedException or ArgumentException) { }
            }
            yield return position;
        }
    }

    private SurveyorNativeActor ActorFromSnapshot04(SurveyorNativeRecord row)''')

edit('SurveyorEditorSession.Tools96.cs', r'''    internal (SurveyorEditorActor Actor,string Name,Vector3 World)[] FindIndustryRows98(bool session)''',
    r'''    internal SurveyorNativeCoordinate? WorldOriginMarker98()
    {
        Ready(false);
        var markers = Source(false).WorldOriginMarkers98().Concat(Source(true).WorldOriginMarkers98()).Take(2).ToArray();
        return markers.Length == 1 ? markers[0] : null;
    }

    internal (SurveyorEditorActor Actor,string Name,Vector3 World)[] FindIndustryRows98(bool session)''')

edit('TrainzLabWindow.SurveyorDialogs96.cs', r'''        d.Commands["WOFD"] = () => { CloseSurveyorDialog96(false); if (SurveyorRoamAdopt96()) { var origin = new Vector3(0, TerrainHeightAt(0, 0) ?? 0, 0); _svRoam96.SetTarget(origin); PlaceFreeRoamCompassAt(origin); } };''',
    r'''        d.Commands["WOFD"] = () => { CloseSurveyorDialog96(false); FindSurveyorWorldOrigin98(); };''')

edit('SurveyorBookmarks98.cs', r'''        private void RestoreSurveyorBookmark98(SurveyorNativeBookmark98 source)''',
    r'''        private void FindSurveyorWorldOrigin98()
        {
            if (_surveyorEditor90?.WorldOriginMarker98() is { } marker)
            {
                // ANG1 WOFD leads to 0x211e68. Frame the actual marker from
                // ten metres west when that coordinate is on loaded terrain.
                var pivot = marker;
                float east = marker.X - 10f;
                int sector = marker.SectorX;
                if (east < 0f) { east += 720f; sector--; }
                if (sector >= short.MinValue)
                {
                    var west = SurveyorNativeCoordinate.FromLocal((short)sector, marker.SectorY, east, marker.Y, marker.Z);
                    var world = SurveyorSourcePacketView96.World(west);
                    if (TerrainHeightAt(world.X, world.Z) is float height && float.IsFinite(height)) pivot = west;
                }
                ApplySurveyorBookmarkOrbit98(new(pivot, 30f, 1f, MathF.PI * .5f), showCompass: true);
                return;
            }
            if (!SurveyorRoamAdopt96()) return;
            var fallback = new Vector3(0, TerrainHeightAt(0, 0) ?? 0, 0);
            _svRoam96.SetTarget(fallback);
            PlaceFreeRoamCompassAt(fallback);
        }

        private void RestoreSurveyorBookmark98(SurveyorNativeBookmark98 source)''')

edit('SurveyorBookmarks98.cs', r'''using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;''',
    r'''using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;''')
