#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorDesktop
    {
        private bool _splineMoveStroke98;
        private Vector2? _splineMoveSamplePixel98;
        internal bool UsesBrush98 => !ModalOpen &&
            (_tool96 is "HTAD" or "HTUS" or "HTPL" ||
                _tool96 is null && Tool is SurveyorEditorTool.Paint or SurveyorEditorTool.Raise or
                    SurveyorEditorTool.Lower or SurveyorEditorTool.Water or SurveyorEditorTool.RemoveWater);
        internal Vector3? HeldHeightBrush98 =>
            _tool96 == "HTAD" && _pointer96 && _stroke96Terrain ? _anchor96 : null;

        private void MoveSplineGesture98(SurveyorWorldRay ray)
        {
            if(_trackMoveDown98 is not { } start||_trackPoint18 is not { } point||
                (!_splineMoveStroke98&&(_viewPixel90-start).LengthSquared<
                    PointerRouter.CameraGestureSlopPixels*PointerRouter.CameraGestureSlopPixels)||
                Ground(ray) is not { } position)return;
            var previous=_editor.SplineDragPointPosition98(point);
            if(Preferences93.Values.FixedTrackVertexHeight)position=position with{ZBits=previous.ZBits};
            if(position.Equals(previous))
            {
                if(_splineMoveStroke98) _splineMoveSamplePixel98=_viewPixel90;
                return;
            }
            if(!_splineMoveStroke98)
            {
                if (!_editor.TryBeginHighlandEndpointStroke98(point, ActiveLayer))
                {
                    _editor.CheckPointMovable96(point);
                    _editor.BeginSplineMoveStroke98(ActiveLayer);
                }
                _splineMoveStroke98=true;
            }
            _editor.MovePointInStroke96(point,position);
            _splineMoveSamplePixel98=_viewPixel90;
        }

        private void CancelSplineMove98()
        {
            _trackMoveDown98=null;
            _splineMoveSamplePixel98=null;
            if(!_splineMoveStroke98)return;
            _splineMoveStroke98=false;
            _trackPoint18=null;
            if (_editor.InStroke && _editor.CanCancelSplineRelease98) _editor.CancelStroke();
        }
    }
}

namespace TrainzLab.Engine
{
    using Surveyor.EditorIntegration;

    public sealed partial class TrainzLabWindow
    {
        private SurveyorWorldRay? _surveyorBrushRay98;
        internal int SurveyorBrushSegmentsDrawn98 { get; private set; }

        private void UpdateSurveyorBrush98(SurveyorEditorDesktop desktop,bool world,SurveyorWorldRay ray)
        {
            _surveyorBrushRay98=world&&desktop.UsesBrush98?ray:null;
            desktop.UpdatePastePreview98(world?ray:null);
        }

        private void DrawSurveyorBrush98(SurveyorEditorDesktop desktop,float density)
        {
            SurveyorBrushSegmentsDrawn98=0;
            if(!desktop.UsesBrush98||SurveyorDialogBlocksWorld97f11||_surveyorNavigationHelp93||
                _camera is null||_ui is null||ClientSize.X<=0||ClientSize.Y<=0||
                _surveyorEditor90 is not { HasFault:false } editor)return;
            // ANG1 locks pointer-world position during Height Adjust. Use the
            // same stroke anchor for the brush even if the pointer leaves it.
            var centre = desktop.HeldHeightBrush98 ??
                (_surveyorBrushRay98 is { } ray ? editor.PickTerrain96(ray)?.Position : null);
            if (centre is not { } brush) return;

            int width=ClientSize.X,height=ClientSize.Y;
            float scale=MathF.Max(.1f,_ui.Scale);
            var matrix=_camera.ViewMatrix*_camera.ProjectionMatrix((float)width/height);
            if (_ui.Res97f10("sv98_radius.png") is { } radiusTexture)
            {
                DrawSurveyorBrushBands98(matrix, brush, desktop.BrushRadius, width, height, scale, radiusTexture);
                return;
            }
            const int segments=64;
            Vector2? previous=null;
            for(int i=0;i<=segments;i++)
            {
                float angle=i*MathF.Tau/segments;
                var position=brush+new Vector3(MathF.Cos(angle)*desktop.BrushRadius,0f,
                    MathF.Sin(angle)*desktop.BrushRadius);
                position.Y=(TerrainHeightAt(position.X,position.Z)??brush.Y)+.05f;
                Vector2? projected=JunctionOverlay.TryProject(matrix,position,width,height,out var point,out _)
                    ?point/scale:null;
                if(previous is { } a&&projected is { } b)
                {
                    SurveyorLine96(a,b,MathF.Max(1f,density),Vector4.One);
                    SurveyorBrushSegmentsDrawn98++;
                }
                previous=projected;
            }
        }

        private void DrawSurveyorBrushBands98(Matrix4 matrix, Vector3 centre, float radius,
            int width, int height, float scale, UiImage texture)
        {
            // ANG1 0x471658–0x471a5c binds radius.texture and submits one
            // independently terrain-sampled quad per 1/32 turn.
            const int bands = 32;
            float phase = (float)_surveyorHostWall28.Elapsed.TotalSeconds * .4f;
            var previous = ProjectBand(phase);
            for (int index = 1; index <= bands; index++)
            {
                var next = ProjectBand(phase + (index / (float)bands) * MathF.Tau);
                if (previous.Outer is { } a && next.Outer is { } b &&
                    next.Inner is { } c && previous.Inner is { } d)
                {
                    _ui!.ImageQuadUv97f10(texture, d, c, b, a, 0, .01f, 1, .24f, Vector4.One);
                    SurveyorBrushSegmentsDrawn98++;
                }
                previous = next;
            }

            (Vector2? Inner, Vector2? Outer) ProjectBand(float angle)
            {
                var axis = new Vector3((float)Math.Sin(angle), 0, -(float)Math.Cos(angle));
                return (Project(radius), Project(radius * 1.05f));

                Vector2? Project(float distance)
                {
                    var position = centre + axis * distance;
                    if (TerrainHeightAt(position.X, position.Z) is not float floor) return null;
                    position.Y = floor + 1f;
                    return JunctionOverlay.TryProject(matrix, position, width, height, out var screen, out _)
                        ? screen / scale : null;
                }
            }
        }
    }
}
#endif
