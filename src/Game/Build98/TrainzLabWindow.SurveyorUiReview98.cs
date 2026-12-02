#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine
{
    /// <summary>Build 98 Surveyor UI review (28 November 2026): the original panel border, list ellipses, the original
    /// inset dialog frame, the original Mini Map window and the search pane's bookmark art. Values come from the original
    /// definitions and art (Surveyor/*.txt, Surveyor/GUI) or were measured on the user's original captures at 2.4 pixels
    /// per unit. Evidence: TrainsLabZ/docs/plans/build98-remaining-20261127.md section 5a and VERIFICATION.md.</summary>
    public sealed partial class TrainzLabWindow
    {
        // ---- panel border ------------------------------------------------------------------------------------------
        // Surveyor/GUI/border_top/bottom/left/right.tga (8 x 8) and border_corners.tga (16 x 16, one 8 x 8 corner per
        // quadrant) are drawn one texel per unit at the panel edge. Their inner rows carry the panel colour (54,91,108),
        // so the pieces are opaque (IMG_20261020_203429 and IMG_20261020_203116 edge profiles: 111, 213, 126/144/153).
        private void DrawSurveyorPanelBorder98(float x, float y, float w, float h, float d)
        {
            var ui = _ui!;
            float b = MathF.Min(8 * d, MathF.Min(w, h) / 2);
            if (b <= 0) return;
            if (Art("hud_sv93_border_top.png") is { } top) ui.Image(top, x + b, y, w - 2 * b, b, Vector4.One);
            if (Art("hud_sv93_border_bottom.png") is { } bottom) ui.Image(bottom, x + b, y + h - b, w - 2 * b, b, Vector4.One);
            if (Art("hud_sv93_border_left.png") is { } left) ui.Image(left, x, y + b, b, h - 2 * b, Vector4.One);
            if (Art("hud_sv93_border_right.png") is { } right) ui.Image(right, x + w - b, y + b, b, h - 2 * b, Vector4.One);
            if (Art("hud_sv93_border_corners.png") is not { } corners) return;
            ui.ImageRegion(corners, x, y, b, b, 0, 0, 8, 8, Vector4.One);
            ui.ImageRegion(corners, x + w - b, y, b, b, 8, 0, 8, 8, Vector4.One);
            ui.ImageRegion(corners, x, y + h - b, b, b, 0, 8, 8, 8, Vector4.One);
            ui.ImageRegion(corners, x + w - b, y + h - b, b, b, 8, 8, 8, 8, Vector4.One);
        }

        // ---- asset lists end long names with "..." (Trains "ATSF Baggage C...", Objects "Catenary Double Cent...") -----
        private void DrawSurveyorEllipsisText98(SurveyorOriginalVisual93 v, float d)
        {
            if (v.Text.Length == 0) return;
            var ui = _ui!;
            float scale = v.Angle > 0 ? v.Angle * d : MathF.Min(d * .95f, v.H / 16f * .95f);
            uint rgba = v.Rgba;
            var colour = v.Enabled
                ? new Vector4(((rgba >> 24) & 255) / 255f, ((rgba >> 16) & 255) / 255f, ((rgba >> 8) & 255) / 255f, (rgba & 255) / 255f)
                : new Vector4(.55f, .6f, .65f, 1);
            string text = SurveyorEllipsis98(v.Text, v.W, value => ui.AndroidTextWidth(value, scale));
            ui.AndroidText(v.X, v.Y + (v.H - 14 * scale) / 2, text, colour, scale);
        }

        internal static string SurveyorEllipsis98(string text, float width, Func<string, float> measure)
        {
            if (measure(text) <= width) return text;
            for (int length = text.Length - 1; length > 0; length--)
            {
                string shortened = text[..length] + "...";
                if (measure(shortened) <= width) return shortened;
            }
            return "...";
        }

        // ---- search pane bookmarks -----------------------------------------------------------------------------------
        // DlgSearchPanelMobile's bookmark radios use texture 6328 = Surveyor/GUI/bookmark_but_off/on/down.tga. The staged
        // railyard_bookmark_*.png files decode to the same RGBA pixels, so they are reused instead of a second copy; the
        // shell loads railyard art only when the Railyard opens, so Surveyor loads these three itself.
        private static readonly string[] SurveyorBookmarkArt98 = ["railyard_bookmark_off.png", "railyard_bookmark_on.png", "railyard_bookmark_down.png"];

        private void EnsureSurveyorBookmarkArt98()
        {
            foreach (string file in SurveyorBookmarkArt98)
            {
                if (_shellArt.ContainsKey(file)) continue;
                string path = Path.Combine(AppContext.BaseDirectory, "ui", file);
                if (File.Exists(path)) _shellArt[file] = _ui!.Load(path);
            }
        }

        // ---- the original inset dialog frame -------------------------------------------------------------------------
        // Edit Route, New Route, Add/Delete Layer, Warning, Properties, Environment and Mini Map use the inset window skin.
        // Measured against the frame atlas rims on IMG_20261020_203633 (Delete Layer) and IMG_20261020_203830
        // (Environment) at 2.4 px per unit: frame = dialogdims + (67, 66); content origin (36.5, 47.5) from the frame's
        // top-left (Delete Layer 36.4, 47.1; Environment 36.8, 47.7). Rule pickers and Edit Session keep their own frame.
        private const float SurveyorInsetLeft98 = 36.5f, SurveyorInsetTop98 = 47.5f, SurveyorInsetWidth98 = 67f, SurveyorInsetHeight98 = 66f;

        private static bool SurveyorInsetDialog98(SvDialog96 dialog)
            => !dialog.RulePicker98 && (dialog.Def.Name is "EditMap" or "NewMap" or "DlgAddLayer" or "DlgDeleteLayer" or
                "Warning" or "Properties" or "EditWorld" or "MiniMap");

        // The title plate is the title's width plus 30 units (Delete Layer 115, Properties and Edit Route about 102 units on
        // the originals; Environment's measured 117 matches the same rule). The original Warning has no title plate.
        private void DrawSurveyorInsetDialog98(SvDialog96 dialog, float k)
        {
            NativeInsetDialogFrame(dialog.X, dialog.Y, dialog.W, dialog.H, k);
            if (dialog.Def.Name == "Warning" || dialog.Title.Length == 0) return;
            var ui = _ui!;
            float titleWidth = ui.AndroidTextWidth(dialog.Title, k), plate = titleWidth + 30 * k;
            if (Art("hud_standard-dialog.png") is UiImage frame)
                ui.ImageRegion(frame, dialog.X + (dialog.W - plate) / 2, dialog.Y + 3 * k, plate, 17 * k, 96, 156, 127, 18, Vector4.One);
            ui.AndroidText(dialog.X + (dialog.W - titleWidth) / 2, dialog.Y + 3 * k, dialog.Title, Vector4.One, k);
        }

        // The original Warning grows to its message (static MESS at x 50, "gettitle"); on IMG_20261020_203708 the longest
        // line ends 28 units before the content's right edge.
        private float SurveyorWarningWidth98(string message)
        {
            float widest = 0;
            foreach (string line in message.Replace("\r", "").Split('\n'))
                widest = MathF.Max(widest, _ui?.AndroidTextWidth(line, 1) ?? 0);
            return MathF.Max(420, 50 + widest + 28);
        }

        // ---- the original Mini Map ------------------------------------------------------------------------------------
        // Surveyor/MiniMap.txt: dialogdims 640,480, dialog-grow 320,200 to 1280,960, one "minimap NORM" widget over the
        // client (attach rb), no "ismodal". IMG_20261020_204011 (2.4 px per unit) shows the inset window with minimize and
        // close, the map turned to the camera heading, Minimap_Compass.tga at the top right and the
        // "$minimap_options_heading" text at the top left. Measured there: the compass is 92 units wide (126 of its 128
        // texels visible, 91 units), centred 65.5 units from the client's right edge and 54 units below its top; the
        // heading's glyphs start 24.2 units in and 38.6 units down and are 132.5 units wide; a 720 m board spans 180 units
        // (4 m per unit). The crosshair is Crosshair_Minimap.tga at the camera target.
        private SvDialog96? _svMiniMapMinimized98;
        private object? _svMiniMapMinimizedDesktop98;
        private Vector2 _svMiniMapResizeFrom98, _svMiniMapResizeSize98;
        private const float MiniMapMinWidth98 = 320, MiniMapMinHeight98 = 200, MiniMapMaxWidth98 = 1280, MiniMapMaxHeight98 = 960;
        private const float MiniMapMetresPerUnit98 = 4, MiniMapCompassSize98 = 92, MiniMapCompassRight98 = 65.5f, MiniMapCompassTop98 = 54;
        private const float MiniMapLabelLeft98 = 24.2f, MiniMapLabelTop98 = 38.6f, MiniMapLabelWidth98 = 132.5f, MiniMapCrosshairSize98 = 32;

        private SvDialog96? MinimizedSurveyorMiniMap98
        {
            get
            {
                if (_svMiniMapMinimized98 is not null && !ReferenceEquals(_svMiniMapMinimizedDesktop98, _surveyorDesktop90))
                {
                    _svMiniMapMinimized98 = null;
                    _svMiniMapMinimizedDesktop98 = null;
                }
                return _svMiniMapMinimized98;
            }
        }

        private void OpenOrRestoreSurveyorMiniMap98()
        {
            if (_svDialog96 is { Def.Name: "MiniMap" }) return;
            if (MinimizedSurveyorMiniMap98 is not null) RestoreSurveyorMiniMap98();
            else OpenSurveyorDialog96("MiniMap", null);
        }

        private void MinimizeSurveyorMiniMap98()
        {
            if (_svDialog96 is not { } dialog || dialog.Def.Name != "MiniMap") return;
            _svMiniMapMinimized98 = dialog;
            _svMiniMapMinimizedDesktop98 = _surveyorDesktop90;
            _svDialog96 = null;
            _svDialogDrag96 = null;
            try { _surveyorDesktop90?.SetModal(false); }
            catch (Exception error) when (SurveyorInputFailure90(error)) { _shellMessage = error.Message; }
        }

        private void RestoreSurveyorMiniMap98()
        {
            if (MinimizedSurveyorMiniMap98 is not { } dialog || SurveyorDialogBlocksWorld97f11) return;
            _svMiniMapMinimized98 = null;
            _svMiniMapMinimizedDesktop98 = null;
            ShowSurveyorDialog96(dialog);
        }

        // The minimized window's tab, drawn as the Environment window's tab.
        private void DrawSurveyorMiniMapTab98(float d)
        {
            var control = _shellControls.FirstOrDefault(c => c.Id == "editor-host:sv98-minimap");
            if (control is null) return;
            bool hot = UiHover(control) || UiDown(control);
            SkinSlice("hud_elements.png", control.X, control.Y, control.W, control.H, hot ? 21 : 0, 75, 21, 21, 4, 4, 5, 5, d);
            string label = SurveyorDialogs96.All["MiniMap"].Title;
            float width = _ui!.AndroidTextWidth(label, d);
            _ui.AndroidText(control.X + (control.W - width) / 2, control.Y + 4 * d, label, Vector4.One, d);
        }

        private void OpenSurveyorMiniMap98(SurveyorEditorSession editor)
        {
            var dialog = NewSurveyorDialog96("MiniMap");
            bool widePhone = ShellUiW >= 2 * ShellUiH;
            dialog.Width = widePhone ? 408 : dialog.Def.W;
            dialog.Height = widePhone ? 288 : dialog.Def.H;
            _svMiniMapScale350 = MiniMapDefaultScale350;
            _svMiniMapInitialCameraScale350 = SurveyorMiniMapCameraScale350();
            _svMiniMapBearingOffset350 = 0;
            _svMiniMapPan350 = Vector2.Zero;
            InitializeSurveyorMapOptions98(dialog, editor.Preferences93?.Values.MiniMapDisplayMask98);
            string heading = "Map Display Options";
            try { heading = NativeDriverMessageText.Load(_options.AssetsDir).InterfaceText98("$minimap_options_heading"); }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
                System.Text.Json.JsonException or KeyNotFoundException) { }
            dialog.Custom = (_, _, _, _, k) => DrawSurveyorMiniMap98(dialog, editor, heading, k);
            dialog.Commands["zoom-in"] = () => _svMiniMapScale350 = ScrollSurveyorMiniMapScale350(_svMiniMapScale350, 1);
            dialog.Commands["zoom-out"] = () => _svMiniMapScale350 = ScrollSurveyorMiniMapScale350(_svMiniMapScale350, -1);
            ShowSurveyorDialog96(dialog);
        }

        private static Vector4 SurveyorMiniMapClient98(SvDialog96 dialog)
        {
            var origin = SurveyorDialogOrigin97f11(dialog);
            float width = dialog.Width > 0 ? dialog.Width : dialog.Def.W, height = dialog.Height > 0 ? dialog.Height : dialog.Def.H;
            return new(origin.X, origin.Y, width * dialog.K, height * dialog.K);
        }

        // Centre (east, north) on the camera target, bearing of the view (radians clockwise from north), UI pixels per metre.
        private (Vector2 Centre, float Bearing, float Scale) SurveyorMiniMapView98(SvDialog96 dialog)
        {
            var pivot = _svRoam96.CurrentGroundPivot;
            var centre = new Vector2(pivot.X, -pivot.Z);
            float bearing = 0;
            if (_camera is not null)
            {
                var forward = new Vector2(_camera.Forward.X, -_camera.Forward.Z);
                if (forward.LengthSquared > 1e-8f) bearing = MathF.Atan2(forward.X, forward.Y);
            }
            float cameraScale = SurveyorMiniMapCameraScale350() / _svMiniMapInitialCameraScale350;
            float scale = dialog.K * cameraScale * (_svMiniMapScale350 / MiniMapDefaultScale350) / MiniMapMetresPerUnit98;
            return (centre + _svMiniMapPan350, bearing + _svMiniMapBearingOffset350, scale);
        }

        private static Vector2 SurveyorMiniMapPoint98(Vector2 world, (Vector2 Centre, float Bearing, float Scale) view, Vector2 middle)
        {
            var relative = world - view.Centre;
            float sin = MathF.Sin(view.Bearing), cos = MathF.Cos(view.Bearing);
            float right = relative.X * cos - relative.Y * sin, forward = relative.X * sin + relative.Y * cos;
            return middle + new Vector2(right, -forward) * view.Scale;
        }

        private void DrawSurveyorMiniMap98(SvDialog96 dialog, SurveyorEditorSession editor, string heading, float k)
        {
            var ui = _ui!;
            var client = SurveyorMiniMapClient98(dialog);
            var view = SurveyorMiniMapView98(dialog);
            var middle = new Vector2(client.X + client.Z / 2, client.Y + client.W / 2);
            var boards = editor.MinimapTiles06();
            ui.BeginClip(client.X, client.Y, client.Z, client.W);
            try
            {
                // Each board's 64 x 64 ground minimap tile: north-west corner at the image's top-left.
                if (SurveyorMapOption98(dialog, "map-background")) foreach (var board in boards)
                {
                    if (SurveyorMinimapTile96(board.Pixels, board.X, board.Y, board.Hash) is not { } tile) continue;
                    float west = board.X * 720f, south = board.Y * 720f;
                    ui.ImageQuadUv97f10(tile,
                        SurveyorMiniMapPoint98(new(west, south + 720), view, middle),
                        SurveyorMiniMapPoint98(new(west + 720, south + 720), view, middle),
                        SurveyorMiniMapPoint98(new(west + 720, south), view, middle),
                        SurveyorMiniMapPoint98(new(west, south), view, middle),
                        0, 0, 1, 1, Vector4.One);
                }
                DrawSurveyorMapOverlays98(dialog, editor, view, middle, client);
                float cross = MiniMapCrosshairSize98 * k;
                if (Art("hud_sv96_crosshair_minimap.png") is { } crosshair)
                    ui.Image(crosshair, middle.X - cross / 2, middle.Y - cross / 2, cross, cross, Vector4.One);
                if (_camera is not null)
                {
                    // The port's camera marker, kept: the eye position, pointing along the view (up on this map).
                    var eye = SurveyorMiniMapPoint98(new(_camera.Position.X, -_camera.Position.Z), view, middle);
                    ui.Triangle(eye + new Vector2(0, -12 * k), eye + new Vector2(6 * k, 0), eye - new Vector2(6 * k, 0), new Vector4(1, .25f, .2f, 1));
                }
                float labelScale = MiniMapLabelWidth98 * k / MathF.Max(1, ui.AndroidTextWidth(heading, 1));
                ui.AndroidText(client.X + MiniMapLabelLeft98 * k, client.Y + MiniMapLabelTop98 * k - 2 * labelScale, heading, Vector4.One, labelScale);
                if (Art("hud_sv96_minimap_compass.png") is { } compass)
                {
                    // North on the compass follows north on the map.
                    var centre = new Vector2(client.X + client.Z - MiniMapCompassRight98 * k, client.Y + MiniMapCompassTop98 * k);
                    float half = MiniMapCompassSize98 * k / 2, sin = MathF.Sin(-view.Bearing), cos = MathF.Cos(-view.Bearing);
                    Vector2 Corner(float x, float y) => centre + new Vector2(x * cos - y * sin, x * sin + y * cos) * half;
                    ui.ImageQuadUv97f10(compass, Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), 0, 0, 1, 1, Vector4.One);
                }
                DrawSurveyorMapOptionRows98(dialog, client);
            }
            finally { ui.EndClip(); }
        }

        // Resizing within dialog-grow: the bottom-right corner of the frame (below the client) drags the size. The window
        // stays centred, so the corner moves by half of the size change; the size stays within the screen at full density.
        private void LayoutSurveyorMiniMapResize98(SvDialog96 dialog)
        {
            float k = dialog.K;
            var box = new Vector4(dialog.X + dialog.W - 30 * k, dialog.Y + dialog.H - 18 * k, 30 * k, 18 * k);
            _svDialogHits96["resize98:MiniMap"] = (box, () => { });
            AddControl(new UiControl { Id = "editor-host:sv96dlg:resize98", Text = "", X = box.X, Y = box.Y, W = box.Z, H = box.W,
                HitOnly = true, Enabled = true, OnClick = () => { } });
        }

        private void DragSurveyorMiniMapResize98(SvDialog96 dialog, Vector2 pointer, bool pressed)
        {
            if (pressed)
            {
                _svMiniMapResizeFrom98 = pointer;
                _svMiniMapResizeSize98 = new(dialog.Width > 0 ? dialog.Width : dialog.Def.W, dialog.Height > 0 ? dialog.Height : dialog.Def.H);
                return;
            }
            float k = MathF.Max(.05f, dialog.K), density = MathF.Max(.05f, SurveyorOriginalDensity93(ShellUiW));
            var change = (pointer - _svMiniMapResizeFrom98) * 2 / k;
            float maxWidth = MathF.Max(MiniMapMinWidth98, MathF.Min(MiniMapMaxWidth98, (ShellUiW - 24) / density - SurveyorInsetWidth98));
            float maxHeight = MathF.Max(MiniMapMinHeight98, MathF.Min(MiniMapMaxHeight98, (ShellUiH - 24) / density - SurveyorInsetHeight98));
            dialog.Width = Math.Clamp(_svMiniMapResizeSize98.X + change.X, MiniMapMinWidth98, maxWidth);
            dialog.Height = Math.Clamp(_svMiniMapResizeSize98.Y + change.Y, MiniMapMinHeight98, maxHeight);
        }
    }
}

namespace TrainzLab.Engine.Surveyor.EditorIntegration
{
    public sealed partial class SurveyorEditorSession
    {
        /// <summary>Build 98: Create Session names the new session through the authoring store before any edit, which left
        /// an "Edit Session properties" step on the Undo stack. The original opens a new session with Undo disabled, so
        /// that naming step is not kept when it is the only entry.</summary>
        internal void ForgetCreateSessionNaming98()
        {
            if (_cursor != 1 || _history.Count != 1 || _history[0].Domain != Domain.Authoring93) return;
            _history.Clear();
            _cursor = 0;
        }
    }
}
#endif
