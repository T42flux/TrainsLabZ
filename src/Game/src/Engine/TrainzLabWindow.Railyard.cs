using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageWriteSharp;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private Task<RailyardCatalog>? _railyardLoad;
    private RailyardCatalog? _railyardCatalog;
    private RailyardPreview? _railyardPreview;
    private Renderer? _railyardRenderer;
    private RailyardPreferences? _railyardPreferences;
    private List<RailyardEntry> _railyardRows=new();
    private bool _railyardCollapsed,_railyardInfo;
    private int _railyardScroll,_railyardInfoScroll;
    private const string RailyardEmptyFavoritesLabel98 = "No favorites selected";
    private int RailyardVisibleRows=>MobileRailyardActive87
        ? MobileRailyardGeometry87(ShellUiW,ShellUiH).Count
        : DesktopRailyardVisibleRows98(ShellUiW,ShellUiH);
    private static float DesktopRailyardListBottom98(float w,float h)
        => MathF.Min(1183,h/MathF.Max(.001f,w/3020f)*1183/1440f);
    private static int DesktopRailyardVisibleRows98(float w,float h)
        => Math.Max(0,(int)MathF.Floor((DesktopRailyardListBottom98(w,h)-RailyardRowY(0))/RailyardRowHeight));
    private static float DesktopRailyardInfoBottom98(float w,float h)
        => .8f*MathF.Min(1,h/MathF.Max(.001f,w/3020f)/1440f);
    private static float DesktopRailyardInfoScrollExtent98(float w,float h)
        => MathF.Max(0,DesktopRailyardInfoBottom98(w,h)-.24f-RailyardInfoHeader-.05f);
    // IRailyardList3983ec / cell3904f0 use normalized480-high UI rows.
    // Retain the native fractions instead of rounding each row to49px.
    private const float RailyardRowHeight=.034f*1440;
    private static float RailyardRowY(int index)=>(.125f+.04f+index*.034f)*1440;
    private const float RailyardFavoriteColumn=(420f/640-.47f+.4f)*3020;
    // MenuCollectInfo385ef8 / DLCollectInfo385154: terminal open fraction1.
    // TextLine38280c ->38270c uses a.2 style, the640x480 source canvas,
    // white ink and the original 'railyard' font (flags181).
    private const float RailyardInfoLeft=625f/640-.73f;
    private const float RailyardInfoPitch=.034f;
    private const float RailyardInfoHeader=.036f;
    private const uint RailyardInfoFontFlags=0x181u;
    // C++ named "railyard" -> Android TTFontTexture -> fixed14 N3vFont JNI.
    // TTFont.Print expands glyphs by3; context.2 projects through640x480.
    //13px was only the compressed reference's bright core, not its full glyph.
    internal const float RailyardInfoTextDensity93=3*.2f*1440/480;
    internal const float RailyardInfoTextXScale93=(3020f/640)/(1440f/480);
    internal const float RailyardCppWrapDensity93=3f;
    internal static float RailyardCppTitleY93(float scale)
    {
        //39e270: scale=.8/3, then TTFont.Print centres its16px native cell.
        float context=.8f/3;return(.1f*480+context*context*16*3*.5f-context*16*3*.5f)*(1440f/480)*scale;
    }
    // build97: the Railyard list (rows and column headers) uses a smaller list font than its help text and buttons:
    // measured on the original at the same scale it is ~0.72x as tall and ~0.62x as wide as the help-text font.
    internal const float RailyardListDensity97=RailyardInfoTextDensity93*.72f,RailyardListXScale97=1.35f,RailyardListDrop97=4f;
    private void RailyardListText97(float x,float y,string text,Vector4 colour,float density)
        =>_ui!.AndroidText(x,y,text,colour,density,RailyardListXScale97,1,0x181u);
    private float RailyardListTextWidth97(string text,float density)=>_ui!.AndroidTextWidth(text,density,0x181u)*RailyardListXScale97;
    private void RailyardCppText93(float x,float y,string text,Vector4 colour,float density,uint flags=0x181u)
        =>_ui!.AndroidText(x,y,text,colour,density,RailyardInfoTextXScale93,1,flags);
    private float RailyardCppTextWidth93(string text,float density,uint flags=0x181u)
        =>_ui!.AndroidTextWidth(text,density,flags)*RailyardInfoTextXScale93;
    private string? _railyardInfoText;
    private List<string>? _railyardInfoLines;
    private float _railyardInfoWrapDensity98;
    private object? _railyardInfoFontOwner98;
    private List<string> PrepareRailyardInfoLines98(string text,float density)
    {
        if(_railyardInfoText!=text||_railyardInfoLines is null||_railyardInfoWrapDensity98!=density||
            !ReferenceEquals(_railyardInfoFontOwner98,_ui))
        {
            _railyardInfoLines=RailyardSourceInfoLines(text,c=>c<' '?0:_ui!.AndroidTextWidth(c.ToString(),density,RailyardInfoFontFlags));
            _railyardInfoText=text;_railyardInfoWrapDensity98=density;_railyardInfoFontOwner98=_ui;
        }
        return _railyardInfoLines;
    }
    private Dictionary<string,string>? _railyardThumbnails;
    private Dictionary<string,string>? _railyardAssetThumbnails93;
    private string? RailyardThumbnail(RailyardEntry entry)
    {
        // The release has source-identified Class47 PNGs and name aliases, but
        // its exact-KUID preview index omitted both imported Class47 assets.
        // Prefer the repaired stable identity index; display-name changes must
        // never borrow another locomotive's picture.
        if(_railyardAssetThumbnails93 is null)
        {
            string index=Path.Combine(_options.AssetsDir,"ui","hud_train_asset_icons83.json");
            try
            {
                _railyardAssetThumbnails93=File.Exists(index)
                    ?System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(index))??new():new();
            }
            catch(Exception error) when(error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                DebugLog.Add(DebugSeverity.Warning,"railyard",error.Message);
                _railyardAssetThumbnails93=new();
            }
        }
        if(_railyardAssetThumbnails93.TryGetValue(entry.Kuid,out string? sourceImage)&&
            !string.IsNullOrEmpty(sourceImage)&&Art(sourceImage) is not null)return sourceImage;
        // The source ATSF SD40-2 name includes trailing whitespace. Both the
        // original metadata and icon index retain it; normalize only that
        // insignificant edge whitespace, never select a different car by a
        // partial display-name match. Ambiguous names are rejected.
        _railyardThumbnails??=_driverTrainIcons.GroupBy(p=>p.Key.Trim(),StringComparer.Ordinal)
            .Where(g=>g.Select(p=>p.Value).Distinct(StringComparer.Ordinal).Count()==1)
            .ToDictionary(g=>g.Key,g=>g.Select(p=>p.Value).Distinct(StringComparer.Ordinal).Single(),StringComparer.Ordinal);
        return _railyardThumbnails.GetValueOrDefault(entry.Name);
    }
    private bool RailyardOwnsPreview=>_railyardLoad is not null||_railyardPreview is not null;
    private void OpenRailyard()
    {
        if(_shellState==ShellStateKind.Railyard)return;
        try
        {
            _railyardHelp78=NativeRailyardHelp78.Load(_options.AssetsDir);
            LoadRailyardArt98();
        }
        catch(Exception error)
        {
            _railyardHelp78=null;
            ReportRailyardLoadError98(error);
            return;
        }
        _shellMessage="";_railyardSelectionError98=null;_railyardPreferencesNotSaved98=_railyardPreferencesUnreadable98=false;_railyardCollapsed=_railyardInfo=false;_railyardScroll=_railyardInfoScroll=0;
        ResetRailyardInput93();
        OpenRailyardPanel93();
        _railyardHelpPaintFrame78=-1;_railyardHelpDelta78=0;
        _railyardLoad=Task.Run(()=>RailyardCatalog.Load(_options.AssetsDir, UserSessionSourceCoordinator93.StateRoot(_options.StateDir)));
        SetShellState(ShellStateKind.Railyard,"open-railyard");
    }
    private void LoadRailyardArt98()
    {
        string artDir=Path.Combine(AppContext.BaseDirectory,"ui");
        foreach(string path in Directory.EnumerateFiles(artDir,"railyard_*.png"))
            if(!_shellArt.ContainsKey(Path.GetFileName(path)))_shellArt[Path.GetFileName(path)]=_ui!.Load(path);
    }
    private void ReportRailyardLoadError98(Exception error)
    {
        DebugLog.Add(DebugSeverity.Error, "railyard-load", error.ToString());
        Console.Error.WriteLine("Railyard load: "+error);
        SetShellState(ShellStateKind.Error,"Railyard could not be loaded: "+error.Message);
    }
    private void CloseRailyard()
    {
        if (_importedRailyardRequest98 is not null) ReturnFromImportedRailyard98();
        else SetShellState(ShellStateKind.MainMenu, "close-railyard");
    }
    private void DisposeRailyard()
    {
        ResetRailyardInput93();
        // Background decode owns only managed memory. A completed or abandoned
        // task cannot publish GPU resources after this owner is retired.
        _railyardLoad=null;
        _railyardPreview?.Dispose();_railyardPreview=null;_railyardCatalog=null;
        _railyardRenderer?.Dispose();_railyardRenderer=null;
        _railyardPreferences=null;_railyardRows.Clear();
        _railyardInfoText=null;_railyardInfoLines=null;_railyardInfoFontOwner98=null;
        _railyardAssetThumbnails93=null;
        _railyardHelp78=null;
        _railyardHelpWrapCanvas98=null;_railyardHelpWrapText98=null;_railyardHelpWrapLines98=null;
    }
    private bool _railyardPreferencesNotSaved98,_railyardPreferencesUnreadable98;
    private string? _railyardSelectionError98;
    private RailyardPreferences ReadRailyardPreferences98(RailyardCatalog catalog)
    {
        try { return RailyardPreferences.Load(_options.StateDir,catalog); }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            _railyardPreferencesUnreadable98=true;
            DebugLog.Add(DebugSeverity.Warning,"railyard",error.Message);
            return RailyardPreferences.FromCatalog98(catalog);
        }
    }
    private void SaveRailyardPreferences()
    {
        if(_railyardPreferences is null||_railyardPreferencesUnreadable98)return;
        try
        {
            _railyardPreferences.Save(_options.StateDir);
            _railyardPreferencesNotSaved98=false;
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException)
        {
            _railyardPreferencesNotSaved98=true;
            DebugLog.Add(DebugSeverity.Warning,"railyard",error.Message);
        }
    }
    private void DrawRailyardPreferenceStatus98(float h,float density)
    {
        if(_railyardSelectionError98 is {} error)
            _ui!.AndroidText(20*density,h-104*density,error,ShellAmber,.8f*density);
        else if(_railyardPreferencesUnreadable98)
            _ui!.AndroidText(20*density,h-104*density,"Railyard preferences could not be read. Changes apply until you leave.",ShellAmber,.8f*density);
        else if(_railyardPreferencesNotSaved98)
            _ui!.AndroidText(20*density,h-104*density,"Railyard preferences could not be saved.",ShellAmber,.8f*density);
    }
    private void RefreshRailyardRows()
    {
        if(_railyardCatalog is null||_railyardPreferences is null)return;
        _railyardRows=_railyardCatalog.Sort(_railyardPreferences).ToList();
        _railyardScroll=Math.Clamp(_railyardScroll,0,Math.Max(0,_railyardRows.Count-RailyardVisibleRows));
    }
    private static int RailyardRestoredScroll98(int selectedIndex,int visibleRows)
        =>Math.Max(0,selectedIndex-Math.Max(1,visibleRows)+1);
    private void SelectRailyard(RailyardEntry entry) => TrySelectRailyard98(entry);

    private bool TrySelectRailyard98(RailyardEntry entry)
    {
        ResetRailyardInput93();
        try { _railyardPreview!.Select(entry); }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException)
        {
            _railyardSelectionError98="Could not preview "+entry.Name+".";
            DebugLog.Add(DebugSeverity.Warning,"railyard",error.Message);
            return false;
        }
        _railyardSelectionError98=null;
        _railyardPreferences!.SelectedKuid=entry.Kuid;
        _railyardInfoScroll=0;SaveRailyardPreferences();
        return true;
    }
    private void ToggleRailyardFavorite(RailyardEntry entry)
    {
        var favorites=_railyardPreferences!.Favorites;
        if(!favorites.Remove(entry.Kuid))favorites.Add(entry.Kuid);
        SaveRailyardPreferences();RefreshRailyardRows();
    }
    private void SetRailyardSort(RailyardSort sort)
    {
        var prefs=_railyardPreferences!;
        if(prefs.Sort==sort)prefs.Descending=!prefs.Descending;
        else {prefs.Sort=sort;prefs.Descending=false;}
        _railyardScroll=0;SaveRailyardPreferences();RefreshRailyardRows();
    }
    private void UpdateRailyard(double seconds)
    {
        if(_shellState!=ShellStateKind.Railyard)return;
        UpdateRailyardSlide93(seconds);
        _railyardHelpDelta78=(float)Math.Max(0,seconds);
        if(_railyardLoad is {IsCompleted:true} pending)
        {
            try
            {
                _railyardCatalog=pending.GetAwaiter().GetResult();
                _railyardPreferences=ReadRailyardPreferences98(_railyardCatalog);
                _railyardPreview=new(_railyardCatalog);
                _railyardRenderer=new Renderer();
                RefreshRailyardRows();
                var selected = _importedRailyardRequest98 is not null
                    ? ExactImportedRailyardEntry98(_railyardCatalog)
                    : _railyardCatalog.Entries.FirstOrDefault(e=>e.Kuid==_railyardPreferences.SelectedKuid)
                        ?? _railyardRows.FirstOrDefault() ?? _railyardCatalog.Entries.First();
                if (!TrySelectRailyard98(selected))
                {
                    string firstError = _railyardSelectionError98!;
                    if (_importedRailyardRequest98 is not null) throw new InvalidDataException(firstError);
                    var fallback = _railyardRows.Concat(_railyardCatalog.Entries).DistinctBy(entry => entry.Kuid)
                        .FirstOrDefault(entry => entry.Kuid != selected.Kuid && TrySelectRailyard98(entry));
                    selected = fallback ?? throw new InvalidDataException(firstError + " No other preview could be opened.");
                    _railyardSelectionError98 = firstError;
                }
                _railyardScroll=RailyardRestoredScroll98(_railyardRows.IndexOf(selected),RailyardVisibleRows);
                _railyardLoad=null;
            }
            catch(Exception error)
            {
                if (_importedRailyardRequest98 is not null)
                {
                    DebugLog.Add(DebugSeverity.Warning, "imported-content-railyard", error.ToString());
                    ReturnFromImportedRailyard98(error.Message);
                }
                else ReportRailyardLoadError98(error);
                return;
            }
        }
        UpdateRailyardVehicleControls78();
        if(_railyardPreview is null)return;
        // Retire held ownership even while unfocused; returning early used to
        // leave the preview's Held bits armed until focus came back.
        if(!_shellFocus||_pointerRouter.Cancelled||SourceHelpOwnsInput78)
        {
            ResetRailyardInput93();
            if(_shellFocus)_railyardPreview.AdvanceAudioOnly98(seconds);
            return;
        }
        UpdateRailyardInput93(seconds);
        var held=_shellControls.FirstOrDefault(c=>c.Id==_uiPressedControl);
        _railyardPreview.Motion.Held=!_railyardTouch93.SuppressTap&&held is not null&&UiDown(held)?held.Id switch
        {
            "railyard-rotate-left"=>RailyardCameraInput.RotateLeft,"railyard-rotate-right"=>RailyardCameraInput.RotateRight,
            "railyard-zoom-in"=>RailyardCameraInput.ZoomIn,"railyard-zoom-out"=>RailyardCameraInput.ZoomOut,_=>RailyardCameraInput.None
        }:RailyardCameraInput.None;
        _railyardPreview.Advance(seconds);
        float wheel=MouseState.ScrollDelta.Y;
        if(wheel==0)return;
        if(!RailyardWheelOverPanel98(UiPointer,ShellUiW,ShellUiH))
        {
            _railyardPreview.Zoom(-wheel*2);
            return;
        }
        int rows=(int)MathF.Round(-3*wheel);
        if(rows==0)rows=-MathF.Sign(wheel);
        if(_railyardInfo)
            _railyardInfoScroll=Math.Clamp(_railyardInfoScroll+rows,0,RailyardThumbGeometry88(ShellUiW,ShellUiH).Max);
        else
        {
            int scroll=Math.Clamp(_railyardScroll+rows,0,Math.Max(0,_railyardRows.Count-RailyardVisibleRows));
            if(scroll!=_railyardScroll)
            {
                // A recycled row ID now names another vehicle. Retire a tap
                // or list drag tied to the rows before moving the inventory.
                if (_railyardListCapture87 || _uiPressedControl?.StartsWith("railyard-row-", StringComparison.Ordinal) == true ||
                    _uiPressedControl?.StartsWith("railyard-favorite-", StringComparison.Ordinal) == true)
                    ResetRailyardInput93();
                _railyardScroll=scroll;
            }
        }
    }
    private bool RailyardWheelOverPanel98(Vector2 point,float w,float h)
    {
        if(_railyardCollapsed)return false;
        float shift=RailyardPanelShift93(w);
        if(MobileRailyardActive87)
        {
            var g=MobileRailyardGeometry87(w,h);
            return point.X>=g.X+shift&&point.X<g.X+g.W+shift&&point.Y>=g.Y&&point.Y<g.Y+g.H;
        }
        float s=w/3020f;
        if(_railyardInfo)
            return point.X>=(RailyardInfoLeft+.15f)*w+shift&&point.X<w&&point.Y>=.23f*1440*s&&point.Y<DesktopRailyardInfoBottom98(w,h)*1440*s;
        return point.X>=260*s+shift&&point.X<2952*s+shift&&point.Y>=180*s&&point.Y<DesktopRailyardListBottom98(w,h)*s;
    }
    private bool RenderRailyard()
    {
        if(_shellState!=ShellStateKind.Railyard)return false;
        if(ClientSize.X<=0||ClientSize.Y<=0)return true;
        BeginShellSurface(ClientSize.X,ClientSize.Y,"railyard");
        if(_railyardPreview is {} preview&&_railyardRenderer is not null)
        {
            _railyardRenderer.Shadows98 = _shellSettings.Shadows;
            _railyardRenderer.DrawRailyard(preview,ClientSize.X/(float)ClientSize.Y);
        }
        else {GL.ClearColor(.04f,.05f,.06f,1);GL.Clear(ClearBufferMask.ColorBufferBit|ClearBufferMask.DepthBufferBit);}
        PresentWorldForUi97f2();ShellDrawHud();CompleteShellSurface();ShellPostDraw();SwapBuffers();return true; // build97-fix2: UI at full resolution
    }
    private void StepRailyardInfo98(int rows)
        =>_railyardInfoScroll=Math.Clamp(_railyardInfoScroll+rows,0,RailyardThumbGeometry88(ShellUiW,ShellUiH).Max);

    private static float RailyardFooterY98(float preferred,float visibleHeight,float height)
        =>MathF.Max(0,MathF.Min(preferred,visibleHeight-height-6));

    private void LayoutRailyard(float w,float h)
    {
        if(MobileRailyardActive87){LayoutMobileRailyard87(w,h);return;}
        float s=w/3020f;
        void Hit(string id,float x,float y,float width,float height,Action action,bool enabled=true)
        {
            bool sliding=RailyardSlidingControl93(id);
            AddControl(new(){Id=id,X=x*s+(sliding&&!_railyardCollapsed?RailyardPanelShift93(w):0),Y=y*s,W=width*s,H=height*s,HitOnly=true,
                Enabled=enabled&&(!sliding||!_railyardCollapseTarget93&&_railyardPanelFraction93<=0||id=="railyard-collapse"),OnClick=action});
        }
        Hit("railyard-menu",10*2.4f,6*2.4f,118*2.4f,25*2.4f,CloseRailyard);
        float visibleHeight=h/s;
        Hit("railyard-back",75,MathF.Min(1278,visibleHeight-162),350,108,CloseRailyard);
        Hit("railyard-help",3020-47*2.4f,5*2.4f,26*2.4f,26*2.4f,
            ()=>SetSourceHelpMode78(!_sourceHelpOpen78));
        LayoutSourceHelp78(w,h);
        if(_railyardPreview is null)return;
        void LayoutFooter()
        {
            float platesY=RailyardFooterY98(1216,visibleHeight,59);
            float cameraY=RailyardFooterY98(1331,visibleHeight,49);
            // Share the short footer without covering the horn or light cells.
            bool shortFooter=(platesY+59)*s>RailyardVehicleCell87(0,w,h).Y;
            // Original37baa0 hides the Favorites child (visible+60=0) in Info.
            if(!_railyardInfo)
                Hit("railyard-favorites",shortFooter?520:2227,platesY,217,59,()=>{_railyardPreferences!.FavoritesOnly=!_railyardPreferences.FavoritesOnly;_railyardScroll=0;RefreshRailyardRows();SaveRailyardPreferences();});
            Hit("railyard-info",shortFooter?780:2500,platesY,217,59,SwitchRailyardInformation93);
            // Desktop click and held input share these original preview actions.
            Hit("railyard-rotate-left",1057,cameraY,144,49,()=>_railyardPreview.Motion.Press(RailyardCameraInput.RotateLeft));
            Hit("railyard-rotate-right",1229,cameraY,144,49,()=>_railyardPreview.Motion.Press(RailyardCameraInput.RotateRight));
            Hit("railyard-zoom-in",1401,cameraY,144,49,()=>_railyardPreview.Motion.Press(RailyardCameraInput.ZoomIn));
            Hit("railyard-zoom-out",1573,cameraY,144,49,()=>_railyardPreview.Motion.Press(RailyardCameraInput.ZoomOut));
        }
        LayoutRailyardVehicleControls78(w,h);
        // Original DLCollectInfo386cfc hides its own collapse child+cd0.
        if(!_railyardInfo)
        {
            // Expanded and folded bounds measured against the two mobile captures.
            float panelBottom=DesktopRailyardListBottom98(w,h);
            Hit("railyard-collapse",_railyardCollapsed?2930:257,
                panelBottom-(_railyardCollapsed?146:131),_railyardCollapsed?71:66,129,ToggleRailyardPanel93);
        }
        if(_railyardInfo&&!_railyardCollapsed)
        {
            Hit("railyard-info-up",618f/640*3020,128.48f/480*1440,14f/640*3020,48,()=>StepRailyardInfo98(-1));
            Hit("railyard-info-down",618f/640*3020,DesktopRailyardInfoBottom98(w,h)*1440-48,14f/640*3020,48,()=>StepRailyardInfo98(1));
        }
        if(_railyardCollapsed||_railyardInfo){LayoutFooter();return;}
        Hit("railyard-sort-name",1340,180,310,57,()=>SetRailyardSort(RailyardSort.Name));
        Hit("railyard-sort-favorite",1755,180,90,57,()=>SetRailyardSort(RailyardSort.Favorite));
        Hit("railyard-sort-origin",2150,180,135,57,()=>SetRailyardSort(RailyardSort.Origin));
        Hit("railyard-sort-company",2285,180,250,57,()=>SetRailyardSort(RailyardSort.Company));
        int visibleRows=DesktopRailyardVisibleRows98(w,h);
        _railyardScroll=Math.Clamp(_railyardScroll,0,Math.Max(0,_railyardRows.Count-visibleRows));
        for(int i=0;i<visibleRows&&i+_railyardScroll<_railyardRows.Count;i++)
        {
            int index=i+_railyardScroll;var entry=_railyardRows[index];
            Hit("railyard-row-"+i,328,RailyardRowY(i),2558,RailyardRowHeight,()=>SelectRailyard(entry));
            Hit("railyard-favorite-"+i,RailyardFavoriteColumn,RailyardRowY(i),.04f*3020,RailyardRowHeight,()=>ToggleRailyardFavorite(entry));
        }
        Hit("railyard-scroll-up",2886,237,66,66,()=>_railyardScroll=Math.Max(0,_railyardScroll-1));
        Hit("railyard-scroll-down",2886,DesktopRailyardListBottom98(w,h)-66,66,66,()=>_railyardScroll=Math.Min(Math.Max(0,_railyardRows.Count-RailyardVisibleRows),_railyardScroll+1));
        LayoutFooter();
    }
    private bool RailyardPlateActive98(UiControl control)
        =>UiHover(control)||control.Id=="railyard-favorites"&&_railyardPreferences!.FavoritesOnly;

    private void DrawRailyard(float w,float h)
    {
        if(MobileRailyardActive87){DrawMobileRailyard87(w,h);return;}
        if(_ui is null)return;float s=w/3020f,shift=RailyardPanelShift93(w);
        // Original lyrMenuBar::Paint3a0844 ->199458: atlas index2,
        // source0,32,128x43, rigid4px edges, native36px bar. The2.4
        // reference-viewport adapter maps those local pixels to3020x1440.
        NativeAuthoredMenuBar(w,2.4f*s);
        var menu=_shellControls.FirstOrDefault(c=>c.Id=="railyard-menu");
        bool menuActive=menu is not null&&(UiHover(menu)||UiDown(menu));
        NativeAuthoredMenuButton(2.4f*s,menuActive);
        DrawBrowserMenuLabel(w,menuActive,2.4f*s);
        if(menu is not null)RecordUiButtonPaint(menu,UiButtonFeedback(menu),"hud_elements.png");
        DrawSourceHelpRadio78(_shellControls.FirstOrDefault(c=>c.Id=="railyard-help"),w,h);
        // The help HTML body is distinct from MenuCollect's local title quad.
        // That quad's original parent clip/transform is not established; drawing
        // it over the full viewport darkens the reference's unshaded title area.
        if(_railyardInfo)
        {
            if(!_railyardCollapsed)
            {
                // The actual source packet has separate alpha1.2/.6 bands.
                // Its four equal-colour quads reduce to these two rectangles.
                float left=(RailyardInfoLeft+.15f)*w;
                _ui.Rect(left+shift,.23f*1440*s,w-left,.04f*1440*s,new(0,0,0,1.2f));
                _ui.Rect(left+shift,.27f*1440*s,w-left,MathF.Max(0,DesktopRailyardInfoBottom98(w,h)-.27f)*1440*s,new(0,0,0,.6f));
                // Original Info frames35/40 contain this caption in the
                // opaque header, independently of the selected description.
                // Actual3855c4 adds.014 to the header's.24 sourceY;
                // the captured TextStyle context translates to121.92/480.
                // Keep the centred16px glyph cell separate from body scrolling.
                float density=RailyardInfoTextDensity93*s;
                _ui.AndroidText((RailyardInfoLeft+.25f)*w+shift,(.24f+.014f)*1440*s-8*density,
                    "Information...",Vector4.One,density,RailyardInfoTextXScale93,1,RailyardInfoFontFlags);
            }
        }
        RailyardCppText93(.08f*3020*s,RailyardCppTitleY93(s),"RAILYARD",Vector4.One,.8f*1440/480*s,0x101u);
        if(_shellControls.FirstOrDefault(c=>c.Id=="railyard-back") is {} back)
        {
            DriverImage("railyard_ry_exit_off.png",back.X,back.Y,114*s,back.H);
            RailyardCppText93(206*s,back.Y+43*s,"Main Menu",Vector4.One,RailyardInfoTextDensity93*s,0x101u);
        }
        if(_railyardInfo&&!_railyardCollapsed&&_railyardPreview?.Selected is {} info)
        {
            //38297c wraps at1408 INTERNAL units using raw advance*3. Context
            // scale and640x480 projection are applied later by38270c.
            var lines=PrepareRailyardInfoLines98(info.Description,RailyardCppWrapDensity93);
            float maximum=Math.Max(0,lines.Count*RailyardInfoPitch-DesktopRailyardInfoScrollExtent98(w,h));
            _railyardInfoScroll=Math.Clamp(_railyardInfoScroll,0,(int)MathF.Ceiling(maximum/RailyardInfoPitch));
            float offset=Math.Min(maximum,_railyardInfoScroll*RailyardInfoPitch);
            float density=RailyardInfoTextDensity93*s;
            float xScale=RailyardInfoTextXScale93;
            float infoBottom=DesktopRailyardInfoBottom98(w,h);
            // Source383428 reserves .05 for scroll extent and .01 for clipping.
            float bodyHeight=MathF.Max(0,infoBottom-.01f-.24f-RailyardInfoHeader);
            _ui.BeginClip(RailyardInfoLeft*w+shift,(.24f+RailyardInfoHeader)*1440*s,
                (.96f-RailyardInfoLeft)*w,bodyHeight*1440*s);
            for(int i=0;i<lines.Count;i++)
            {
                float y=(.24f+RailyardInfoHeader+i*RailyardInfoPitch-offset+.02f)*1440*s;
                // The port's native glyph cell is16px high; TextStyle's
                // centred baseline is kept explicit pending a complete live
                // Railyard font-ready/projection join.
                _ui.AndroidText((RailyardInfoLeft+.25f)*w+shift,y-8*density,
                    lines[i].Replace("\r",""),Vector4.One,density,xScale,1,RailyardInfoFontFlags);
            }
            _ui.EndClip();
            float barX=618f/640*w+shift,barW=14f/640*w;
            _ui.Rect(barX,136.48f/480*1440*s,barW,MathF.Max(0,infoBottom*1440-24-136.48f/480*1440)*s,new(.2f,.2f,.2f,.65f));
            DriverImage("railyard_scroll_arrow.png",barX,128.48f/480*1440*s,barW,48*s);
            if(Art("railyard_scroll_arrow.png") is {} arrow)_ui.ImageRotated(arrow,barX,(infoBottom*1440-48)*s,barW,48*s,MathF.PI,Vector4.One);
            var thumb=RailyardThumbGeometry88(w,h);
            DriverImage("railyard_scroll_thumb.png",thumb.X,thumb.Y,thumb.W,thumb.H);
        }
        // This parent-owned helper is brought to front, never removed, when
        // the List/Info child is replaced. Its clock survives both modes.
        DrawRailyardHelp78(w,h);
        if(_railyardPreview is null){DrawSourceHelp78(w,h);return;}
        void Plate(string id,string label)
        {
            if(_shellControls.FirstOrDefault(c=>c.Id==id) is not {} c)return;
            DriverImage("railyard_ry_blank_off.png",c.X,c.Y,c.W,c.H);
            if(RailyardPlateActive98(c))_ui.Rect(c.X,c.Y,c.W,c.H,new(1,1,1,.13f));
            RailyardCppText93(c.X+c.W/2-RailyardCppTextWidth93(label,RailyardInfoTextDensity93*s)/2,
                c.Y+10*s,label,ShellInk,RailyardInfoTextDensity93*s);
        }
        void CameraButton(string id,string file,bool flip=false)
        {
            if(_shellControls.FirstOrDefault(c=>c.Id==id) is not {} c)return;
            string state=UiDown(c)?file.Replace("_off","_on"):file;
            if(Art(state) is {} art)
                // The complete 64x32 cell includes 5 clear rows above the hit.
                _ui.ImageRegion(art,c.X,c.Y-11.25f*s,c.W,72*s,flip?art.Width:0,0,flip?-art.Width:art.Width,art.Height,Vector4.One);
        }
        DrawRailyardVehicleControls78(w,h);
        if(!_railyardCollapsed&&!_railyardInfo)
        {
            // Original397f1c paints separate header/body quads at alpha.7/.5;
            // it does not stack a header shade over the body shade.
            _ui.Rect(260*s+shift,180*s,2692*s,57*s,new(0,0,0,.7f));
            float panelBottom=DesktopRailyardListBottom98(w,h);
            float panelBody=MathF.Max(0,panelBottom-237)*s;
            _ui.Rect(260*s+shift,237*s,2692*s,panelBody,new(0,0,0,.5f));
            void Text(float x,float y,string text,Vector4 colour)=>RailyardListText97(x*s+shift,(y+RailyardListDrop97)*s,text,colour,RailyardListDensity97*s); // build97: list font
            Vector4 headerInk=new(.9f,.9f,.9f,1);
            Text(1583,195,"Name",headerInk);Text(1771,195,"Fav",headerInk);Text(2155,195,"Origin",headerInk);Text(2285,195,"Company",headerInk);
            for(int i=0;i<DesktopRailyardVisibleRows98(w,h)&&i+_railyardScroll<_railyardRows.Count;i++)
            {
                var entry=_railyardRows[i+_railyardScroll];float y=RailyardRowY(i);
                // Native9d8 UID tint is set by pointer events391b40 and reset
                // after every Paint397f1c; it is not the retained selection.
                Vector4 rowInk=Vector4.One;
                if(entry==_railyardPreview.Selected)
                    // Original390190 interpolates red alpha0..1 continuously
                    // across one quad, rather than64constant-alpha strips.
                    _ui.RectGradientHorizontal(260*s+shift,y*s,2692*s,RailyardRowHeight*s,
                        new(1,0,0,0),new(1,0,0,1));
                float tw=RailyardListTextWidth97(entry.Name,RailyardListDensity97*s); // build97: list font
                _ui.BeginClip(328*s+shift,y*s,1328*s,RailyardRowHeight*s);
                RailyardListText97(((420f/640-.47f+.36f)*3020)*s-tw+shift,(y+12+RailyardListDrop97)*s,entry.Name,rowInk,RailyardListDensity97*s);
                _ui.EndClip();
                // Reuse the exact original side-view preview exported for each
                // traincar. Keep the full128x64 alpha cell and its2:1 aspect;
                // the vehicle occupies only a narrow band inside that cell.
                if(RailyardThumbnail(entry) is {} thumbnail)
                    DriverImage(thumbnail,1685*s+shift,(y+7)*s,72*s,36*s);
                // Actual cell3904f0 selects builtin6269/6260. Their native
                // uploads exactly equal Data.ja Surveyor/GUI/bookmark_but_*
                //16x16 artwork. Both sets use the orange down-state on hover.
                bool hover=_shellControls.Any(c=>(c.Id=="railyard-row-"+i||c.Id=="railyard-favorite-"+i)&&UiHover(c));
                string bookmark=hover?"down":_railyardPreferences!.Favorites.Contains(entry.Kuid)?"on":"off";
                DriverImage("railyard_bookmark_"+bookmark+".png",(RailyardFavoriteColumn+.008f*1440)*s+shift,(y+.008f*1440)*s,.024f*1440*s,.024f*1440*s);
                // Original database columns use two-character region keywords
                // and the lower-case company keyword (the complete authored
                // metadata is retained separately for Info and catalogue logic).
                // Actual3904f0 case3 ->390370 right-aligns at.73625W;
                // case4 begins at.75625W. Keep those anchors independent of
                // the unproved font bridge's advance/raster.
                string origin=entry.Origin=="USA"?"US":entry.Origin;
                RailyardListText97(.73625f*w-RailyardListTextWidth97(origin,RailyardListDensity97*s)+shift,(y+12+RailyardListDrop97)*s,origin,rowInk,RailyardListDensity97*s);
                Text(.75625f*3020,y+12,entry.Company.Split(' ',StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToLowerInvariant()??"",rowInk);
            }
            _ui.Rect(2886*s+shift,237*s,66*s,panelBody,new(.2f,.23f,.24f,.65f));
            DriverImage("railyard_scroll_arrow.png",2886*s+shift,237*s,66*s,66*s);
            if(Art("railyard_scroll_arrow.png") is {} arrow)_ui.ImageRotated(arrow,2886*s+shift,(panelBottom-66)*s,66*s,66*s,MathF.PI,Vector4.One);
            var thumb=RailyardThumbGeometry88(w,h);
            DriverImage("railyard_scroll_thumb.png",thumb.X,thumb.Y,thumb.W,thumb.H);
            if(_railyardRows.Count==0)RailyardCppText93(1350*s+shift,270*s,RailyardEmptyFavoritesLabel98,ShellInk,RailyardInfoTextDensity93*s);
        }
        if(_shellControls.FirstOrDefault(c=>c.Id=="railyard-collapse") is {} panelToggle&&Art("railyard_arrow_off.png") is {} collapse)
            _ui.ImageRegion(collapse,panelToggle.X,panelToggle.Y,panelToggle.W,panelToggle.H,_railyardCollapsed?0:collapse.Width,0,
                _railyardCollapsed?collapse.Width:-collapse.Width,collapse.Height,Vector4.One);
        Plate("railyard-favorites","Favorites");
        Plate("railyard-info",_railyardInfo?"List":"Info");
        // Original ctor37d07c and parent37c6f8 mirror only the right arrow.
        CameraButton("railyard-rotate-left","railyard_rotate_clockwise_off.png");
        CameraButton("railyard-rotate-right","railyard_rotate_clockwise_off.png",true);
        CameraButton("railyard-zoom-in","railyard_zoom_in_off.png");
        CameraButton("railyard-zoom-out","railyard_zoom_out_off.png");
        DrawSourceHelp78(w,h);
        DrawRailyardPreferenceStatus98(h,2.4f*s);
    }
    private static List<string> RailyardSourceInfoLines(string text,Func<char,float> advance)
    {
        var lines=new List<string>();
        // Native38297c limits its byte input to8000 and appends a final empty
        // TextLine. Current ASCII descriptions retain their exact CR/LF and
        // trailing spaces; unmeasured non-ASCII raster remains a separate gap.
        if(text.Length>8000)text=text[..8000];
        foreach(string paragraph in text.Split('\n'))
        {
            string line="";float span=0;
            for(int i=0;i<paragraph.Length;i++)
            {
                char c=paragraph[i];line+=c;span+=advance(c);
                if(c!=' ')continue;
                float next=0;
                for(int j=i+1;j<paragraph.Length&&paragraph[j]!=' ';j++)next+=advance(paragraph[j]);
                if(span+next>=1408){lines.Add(line);line="";span=0;}
            }
            lines.Add(line);
        }
        lines.Add("");
        return lines;
    }

    /// <summary>Physical game-area readback independent of OS window clamping.
    /// Production callbacks rasterize world and UI together at the retained
    /// startup preference, then the shared surface owner enlarges once here.</summary>
    private Vector2i? _shellReferenceSize;
    private void CaptureShellReferenceFrame(string path,int width,int height,Action world,Action ui)
    {
        if(_ui is null)throw new InvalidOperationException("UI is not loaded.");
        int previous=GL.GetInteger(GetPName.FramebufferBinding);
        int[] viewport=new int[4];GL.GetInteger(GetPName.Viewport,viewport);
        float scale=_ui.Scale;var previousSize=_shellReferenceSize;var previousPointer=_uiFixturePointer;
        var previousRaster=_ui.RasterSize;
        int framebuffer=GL.GenFramebuffer(),color=GL.GenRenderbuffer(),depth=GL.GenRenderbuffer();
        try
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,framebuffer);
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,color);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,RenderbufferStorage.Rgba8,width,height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,RenderbufferTarget.Renderbuffer,color);
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,depth);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,RenderbufferStorage.DepthComponent24,width,height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,FramebufferAttachment.DepthAttachment,RenderbufferTarget.Renderbuffer,depth);
            var status=GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
            if(status!=FramebufferErrorCode.FramebufferComplete)throw new InvalidOperationException("Reference framebuffer: "+status);
            _shellReferenceSize=new(width,height);_ui.Scale=1;
            LayoutShellControls();
            if(_uiFixturePointer.HasValue&&_uiPressedControl is {} pressed&&
               _shellControls.FirstOrDefault(c=>c.Id==pressed) is {} control)
                _uiFixturePointer=new(control.X+control.W/2,control.Y+control.H/2);
            BeginShellSurface(width,height,"reference",framebuffer);world();PresentWorldForUi97f2(); // build97-fix2: captures match the frame
            _ui.Scale=1;_ui.Begin(width,height);ui();_ui.End();
            var nativeSize=_sceneResolution.Size;
            bool enlarged=_sceneResolution.IsResampled;
            CompleteShellSurface();
            int[] actual=new int[4];GL.GetInteger(GetPName.Viewport,actual);
            RecordShellCheck("actual reference framebuffer "+Path.GetFileNameWithoutExtension(path),actual.SequenceEqual(new[]{0,0,width,height}),$"GLviewport={string.Join(',',actual)} logical={width}x{height}, physical={ClientSize}");
            byte[] pixels=new byte[width*height*3];GL.PixelStore(PixelStoreParameter.PackAlignment,1);
            GL.ReadPixels(0,0,width,height,PixelFormat.Rgb,PixelType.UnsignedByte,pixels);
            byte[] flipped=new byte[pixels.Length];
            for(int y=0;y<height;y++)System.Buffer.BlockCopy(pixels,(height-1-y)*width*3,flipped,y*width*3,width*3);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream=File.Create(path);new ImageWriter().WritePng(flipped,width,height,ColorComponents.RedGreenBlue,stream);
            Console.WriteLine($"reference-framebuffer: {path} ({width}x{height}) physical={ClientSize}");
            _shellCaptures.Add(new{capture=Path.GetFileNameWithoutExtension(path),path,state=_shellState.ToString(),frame=_shellFrame,
                width,height,viewport=actual,logicalWidth=width,logicalHeight=height,physicalWidth=ClientSize.X,physicalHeight=ClientSize.Y,
                productionDraw=true,resampled=enlarged,nativeWidth=nativeSize.X,nativeHeight=nativeSize.Y,
                startupNativeSetting=_surfaceRasterStartupSetting,rasterizationBeforeComposite=true,
                precision=_sceneResolution.Precision.ToString(),precisionRenderTarget=_sceneResolution.Active,
                compositor=enlarged?"GL_LINEAR/CLAMP_TO_EDGE":"identity",ownership=ShellOwnership()});
        }
        finally
        {
            _shellReferenceSize=previousSize;_uiFixturePointer=previousPointer;_ui.Scale=scale;_ui.RasterSize=previousRaster;LayoutShellControls();
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,previous);
            GL.Viewport(viewport[0],viewport[1],viewport[2],viewport[3]);
            GL.DeleteFramebuffer(framebuffer);GL.DeleteRenderbuffer(color);GL.DeleteRenderbuffer(depth);
        }
    }
}
