"""Use the current route and Surveyor regressions with a Build 98 candidate.

regression98.py PREFIX STAGE --only sv96 ts-outback-australia runs fresh checks
for those two groups and prints the unique targeted receipt path.
regression98.py PREFIX STAGE [GROUP[:rN] ...] completes the full 15-group gate.
"""
from pathlib import Path

from trackside_fixture_view98 import compose as trackside_fixture
from regression_window_layout98 import nonactivating_stock_window

recipe = Path(__file__).absolute().parent.parent / "fix11-delivery-20261123/regression_fix13.py"
source = recipe.read_text(encoding="utf-8-sig")

def focused_touch(source):
    anchor = '   Check("Surveyor opened",State()=="Surveyor",routeId);'
    assert source.count(anchor) == 1
    source = source.replace(anchor, anchor + '''
   window.Focus();
   Until(()=>window.IsFocused,180);
   if(!window.IsFocused)throw new InvalidOperationException("The test window did not obtain input focus.");
''')
    # This is a two-tap plain-rail check. The old fixed pixels can now
    # select the stock rail through the occupied station or snap to its ends.
    old_placement = '''   var trackPalette=((IEnumerable)Get(editor,"TrackPalette18")!).Cast<object>().ToList();if(trackPalette.Count>0)Set(desk,"_trackAsset18",trackPalette[0]);
   int t0=History();Tap(new Vector2(vp.X*.30f,vp.Y*.66f),touchMode);Relayout();'''
    assert source.count(old_placement) == 1
    source = source.replace(old_placement, '''
   var trackPalette=((IEnumerable)Get(editor,"TrackPalette18")!).Cast<object>();
   var rail=trackPalette.First(key=>Call(editor,"SplineAssetIsTrack98",key) is true);
   Call(desk,"SelectTrackAsset18",rail);
   var trackCamera=Get(window,"_camera")!;
   var rayFactory=asm.GetTypes().Single(t=>t.Name=="SurveyorWorldRay").GetMethod("FromCamera",F)!;
   var points=new List<(Vector2 Pixel,Vector3 Ground)>();
   for(int row=0;row<6&&points.Count<2;row++)
   for(int column=0;column<8&&points.Count<2;column++)
   {
    var pixel=new Vector2(vp.X*(.22f+.045f*column),vp.Y*(.70f-.047f*row));
    var ray=rayFactory.Invoke(null,new object[]{trackCamera,pixel,Vector2.Zero,vp})!;
    if(Call(desk,"PickGround97f10",ray) is not Vector3 position||
       Call(desk,"PickSplineAddKnot98",trackCamera,pixel,vp,rail) is not null||
       Call(editor,"FindPlainRailAddHost98",position,trackCamera,vp,rail,null,null) is not
           System.Runtime.CompilerServices.ITuple host||host[0] is not null||host[1] is not null||
       points.Any(point=>(point.Ground-position).Length<8f))continue;
    points.Add((pixel,position));
   }
   if(points.Count!=2)throw new InvalidOperationException("Could not sample two clear terrain points for the touch track check.");
   var firstTrackTap=points[0].Pixel;
   var secondTrackTap=points[1].Pixel;
   samples.Add(new{firstTrackTap=firstTrackTap.ToString(),secondTrackTap=secondTrackTap.ToString()});
   int t0=History();Tap(firstTrackTap,touchMode);Relayout();''')
    for pixel, variable in [('new Vector2(vp.X*.30f,vp.Y*.66f)', 'firstTrackTap'),
                            ('new Vector2(vp.X*.45f,vp.Y*.60f)', 'secondTrackTap')]:
        assert source.count(pixel) == 1
        source = source.replace(pixel, variable)
    return source


selection = "        code = bind_probe_paths(original, canonical_assets)"
assert source.count(selection) == 1
source = source.replace(selection, '''        if name == 'svfix4':
            original = focused_touch(original)
            source = source.with_name('Build98FocusedTouchProbe.cs')
            generated = True
        if name == 'ts-black-forest':
            original = trackside_fixture(original)
            source = source.with_name('Build98BlackForestTracksideProbe.cs')
            generated = True
        if os.environ.get('B98_FUNCTIONAL_WINDOW_SLOT') in ('left', 'right'):
            original = nonactivating_stock_window(name, original)
            generated = True
''' + selection)
paint_anchor = "    if build98:\n        stale_preview = "
assert source.count(paint_anchor) == 1
focus_changes = """    if build98:
        former_paint_encoding = ' ==(5<<4|3)'
        assert focus_check.count(former_paint_encoding) == 1
        focus_check = focus_check.replace(former_paint_encoding, ' ==((3<<4)|((5+4)&15))')
        camera_rows = 'var cams=(System.Collections.IList)Get(extras,"Cameras")!;'
        assert focus_check.count(camera_rows) == 1
        focus_check = focus_check.replace(camera_rows, '''
    int CameraCount()=>((System.Collections.IEnumerable)(Get(desk,"CameraPoints98")??Get(Get(desk,"Extras96")!,"Cameras"))!).Cast<object>().Count();
    int camerasBefore=CameraCount();
    int rulersBefore=rulers.Count;''')
        stale_ruler = 'Up();Check("Add ruler",rulers.Count==1,'
        assert focus_check.count(stale_ruler) == 1
        focus_check = focus_check.replace(stale_ruler, '''Up();
    rulers=(System.Collections.IList)Get(Get(desk,"Extras96")!,"Rulers")!;
    Check("Add ruler",rulers.Count==rulersBefore+1,''')
        stale_camera = 'Check("Place camera",cams.Count==1,Status());'
        assert focus_check.count(stale_camera) == 1
        focus_check = focus_check.replace(stale_camera, 'Check("Place camera",CameraCount()==camerasBefore+1,Status());')
        stale_ruler_delete = 'Check("Delete ruler",rulers.Count==0);'
        assert focus_check.count(stale_ruler_delete) == 1
        focus_check = focus_check.replace(stale_ruler_delete,
            'Check("Delete ruler",((System.Collections.IList)Get(Get(desk,"Extras96")!,"Rulers")!).Count==rulersBefore);')
        track_advanced = 'Act("sv93-tab:M_TK");Set(desk,"_advanced93",true);Relayout();'
        assert focus_check.count(track_advanced) == 1
        focus_check = focus_check.replace(track_advanced, '''Act("sv93-tab:M_TK");Set(desk,"_advanced93",true);
   Until(()=>{Relayout();return Get(desk,"DrawerSettled98") is not false&&Cmd("TSPI") is not null;},150);
   Relayout();''')
        insert_spline = 'Act(Cmd("TSPI")!);Relayout();Down(target.Value);Up();Pump(3);'
        assert focus_check.count(insert_spline) == 1
        focus_check = focus_check.replace(insert_spline, '''
    if(Cmd("TSPI") is not { } insert||!Act(insert)||!Equals(Get(desk,"Tool96"),"TSPI"))
        throw new InvalidOperationException("The visible Advanced Insert tool did not acquire selection.");
    Relayout();Down(target.Value);Up();Pump(3);''')
        revision = re.fullmatch(r'stage-r98-([0-9]+)(?:t[0-9]+)?', stage_name)
        if revision is not None and int(revision[1]) >= 304:
            # r304 adopted the user's decision to retire the Topology Advanced drawer.
            first = focus_check.index('   // ---- 4. Displacement')
            last = focus_check.index('   // ---- 5. Tracks:', first)
            focus_check = focus_check[:first] + '''   // ---- 4. Topology strip
   Act("sv93-tab:M_TP");Pump(8);Relayout();
   Check("Topology remains available without an Advanced drawer",
       Get(desk,"ActiveGroup93") is { } active&&Equals(Get(active,"Com"),"M_TP")&&
       !Ids().Contains("sv93-advanced")&&Cmd("DSBX") is null);
''' + focus_check[last:]
        stale_preview = """
source = source.replace(paint_anchor, focus_changes)
return_anchor = "    return code\n"
assert source.count(return_anchor) == 1
source = source.replace(return_anchor, '''    if build98:
        code = code.replace('Call(editor,"FlipTrackside97",a0)',
            'Call(editor,editor.GetType().GetMethod("RotateTrackside98",F) is not null?"RotateTrackside98":"FlipTrackside97",a0)')
        revision = re.fullmatch(r'stage-r98-([0-9]+)(?:t[0-9]+)?', stage_name)
        if revision is not None and int(revision[1]) >= 375 and '"TracksidePositions97")' in code:
            # Call uses the declared parameter count. C# fills this optional
            # flag at ordinary call sites, but this reflection fixture must.
            assert code.count('"TracksidePositions97")') == 4
            code = code.replace('"TracksidePositions97")', '"TracksidePositions97",false)')
    return code
''')
exec(compile(source, str(recipe), "exec"), {"__file__": str(recipe), "focused_touch": focused_touch,
                                          "trackside_fixture": trackside_fixture,
                                          "nonactivating_stock_window": nonactivating_stock_window})
