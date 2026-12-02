#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SaveIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        private SurveyorNativeBookmarks98? _bookmarks98;
        private readonly bool _canCreateBookmarkBank98;
        private long _bookmarkRevision98;
        private SurveyorNativeBookmark98? _savedBookmarkOpening98;

        private byte[] BookmarkBankBytes98()=>_bookmarks98?.Encode()??Array.Empty<byte>();

        private byte[] BookmarkFileBytes98()
        {
            if(_savedBookmarkOpening98 is not { } opening)return BookmarkBankBytes98();
            if(_bookmarks98 is { } bank)return bank.EncodeWithOpening(opening);
            return _canCreateBookmarkBank98?SurveyorNativeBookmarks98.Create(opening).Encode():Array.Empty<byte>();
        }

        internal SurveyorNativeBookmark98? SavedOpeningView98 => _savedBookmarkOpening98??_bookmarks98?.OpeningView();

        internal bool MatchesManualSave98(long generation,Func<SurveyorNativeBookmark98>? capture)
        {
            if (ManualSaveGeneration93 != generation) return false;
            Ready();
            if (RecoveryNeedsManualSave93 || _expected.Fingerprint != _savedStateFingerprint) return false;
            if (capture is null || _bookmarks98 is null && !_canCreateBookmarkBank98) return true;
            var current = capture();
            return _savedBookmarkOpening98 is { } saved && saved.Pivot == current.Pivot &&
                BitConverter.SingleToUInt32Bits(saved.Distance) == BitConverter.SingleToUInt32Bits(current.Distance) &&
                BitConverter.SingleToUInt32Bits(saved.Inclination) == BitConverter.SingleToUInt32Bits(current.Inclination) &&
                BitConverter.SingleToUInt32Bits(saved.NativeYaw) == BitConverter.SingleToUInt32Bits(current.NativeYaw);
        }

        internal SurveyorSaveArtifactReceipt SaveWithOpeningView98(string destination,
            Func<SurveyorNativeBookmark98>? capture)
        {
            if(capture is null||_bookmarks98 is null&&!_canCreateBookmarkBank98)
                return SaveNewDirectory(destination);
            Ready();
            var opening=capture();
            var previous=_savedBookmarkOpening98;
            _savedBookmarkOpening98=opening;
            _bookmarkRevision98++;
            try { return SaveNewDirectory(destination); }
            catch
            {
                _savedBookmarkOpening98=previous;
                _bookmarkRevision98++;
                throw;
            }
        }

        private void RestoreBookmarkBank98(byte[] bytes)
        {
            if(bytes.Length==0 && _canCreateBookmarkBank98) _bookmarks98=null;
            else if(_bookmarks98 is { } bookmarks) bookmarks.Restore(bytes);
            else if(_canCreateBookmarkBank98)
            {
                SurveyorNativeBookmarks98.ValidateNew(bytes);
                _bookmarks98=SurveyorNativeBookmarks98.Open(bytes);
            }
            else throw new InvalidDataException("Missing native route bookmark owner.");
            _bookmarkRevision98++;
        }

        internal SurveyorNativeBookmark98? Bookmark98(int slot)
        {
            Thread();
            return _bookmarks98?.Slot(slot);
        }

        internal void SetBookmark98(int slot,SurveyorNativeBookmark98? value)
        {
            Ready();
            Bank(false);
            if(_bookmarks98 is null && !_canCreateBookmarkBank98)
                throw new NotSupportedException("This route has no admitted version-7 bookmark stream.");
            if(_bookmarks98 is null && value is null)return;
            var before=_expected;
            byte[] previous=BookmarkBankBytes98();
            var bookmarks=_bookmarks98??SurveyorNativeBookmarks98.Create(value!.Value);
            if(!bookmarks.Change(slot,value))return;
            _bookmarks98=bookmarks;
            _bookmarkRevision98++;
            var after=Capture();
            Remember(Domain.Bookmarks98,before,after,Selection,value.HasValue?"Set route bookmark":"Clear route bookmark");
            _history[_cursor-1]=_history[_cursor-1] with {BeforeBookmarks98=previous,AfterBookmarks98=bookmarks.Encode()};
            Observe(after);
        }
    }

    public sealed partial class SurveyorEditorDesktop
    {
        internal bool CanReuseManualSave98(long generation)
            => !HasLiveEditorGesture98 && !_modal && !HasUnpublishedEditorTools97f11 &&
                _editor.MatchesManualSave98(generation,CaptureBookmarkCamera98);

        internal Func<SurveyorNativeBookmark98>? CaptureBookmarkCamera98 {get;set;}
        internal Action<SurveyorNativeBookmark98>? RestoreBookmarkCamera98 {get;set;}

        partial void ReadAdvancedBookmark98(int slot,ref bool populated)
            => populated=_editor.Bookmark98(slot).HasValue;

        partial void ActivateAdvancedBookmark98(int slot,string action)
        {
            try
            {
                switch(action)
                {
                    case "Set":
                        if(CaptureBookmarkCamera98 is not { } capture)throw new InvalidOperationException("No active Surveyor camera.");
                        _editor.SetBookmark98(slot,capture());
                        break;
                    case "Go":
                        if(RestoreBookmarkCamera98 is { } restore&&_editor.Bookmark98(slot) is { } camera)restore(camera);
                        break;
                    case "Clear":
                        _editor.SetBookmark98(slot,null);
                        break;
                }
            }
            catch(Exception error) when(InputError(error)) { Status=error.Message; }
        }
    }
}

namespace TrainzLab.Engine
{
    public sealed partial class TrainzLabWindow
    {
        private SurveyorNativeBookmark98 CaptureSurveyorBookmark98()
        {
            if(!SurveyorRoamAdopt96())throw new InvalidOperationException("No active Surveyor camera orbit to bookmark.");
            return SurveyorNativeBookmark98.Capture(_svRoam96);
        }

        private void FindSurveyorWorldOrigin98()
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

        private void RestoreSurveyorBookmark98(SurveyorNativeBookmark98 source)
            => ApplySurveyorBookmarkOrbit98(source,showCompass:true);

        private void ApplySurveyorBookmarkOrbit98(SurveyorNativeBookmark98 source,bool showCompass)
        {
            if(_camera is null)return;
            var pivot=source.WorldPivot;
            // Original Go re-samples the saved XY coordinate and uses zero
            // as the terrain fallback before placing the camera orbit.
            pivot.Y=TerrainHeightAt(pivot.X,pivot.Z)??0;
            float pitch=source.PortPitch,yaw=source.PortYaw;
            var direction=new Vector3(MathF.Cos(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),MathF.Sin(yaw)*MathF.Cos(pitch));
            var eye=pivot-direction*source.Distance;
            var snapshot=new NativeRoamingCamera.Snapshot
            {
                Schema=NativeRoamingCamera.SnapshotSchema,Version=NativeRoamingCamera.SnapshotVersion,
                CurrentGroundPivot=[pivot.X,pivot.Y,pivot.Z],DesiredGroundPivot=[pivot.X,pivot.Y,pivot.Z],
                CurrentDollyDistance=source.Distance,DesiredDollyDistance=source.Distance,
                Yaw=yaw,Pitch=pitch,Eye=[eye.X,eye.Y,eye.Z],
                IsAdopted=true,AutoSteer=true,AllowLargeDollyRange=true,
                PreviousRawEyeHeight=eye.Y,SmoothedEyeHeight=eye.Y
            };
            if(!_svRoam96.Restore(snapshot,out string reason))throw new InvalidOperationException(reason);
            _svDirectional96=_svRightHeld96=_svNativeStickTerrain98=false;
            _svRoamEye96=_camera.Position=eye;
            _svRoamYaw96=_camera.Yaw=yaw;
            _svRoamPitch96=_camera.Pitch=pitch;
            if(showCompass)PlaceFreeRoamCompassAt(pivot);
        }
    }
}
#endif
