using OpenTK.Mathematics;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildRailyard74Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)=>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> pass,Func<string>? detail=null)=>Step("assert "+name,()=>RecordShellCheck(name,pass(),detail?.Invoke()));
        void Click(string id)=>Step("pointer tap "+id,()=>
        {
            var control=_shellControls.FirstOrDefault(c=>c.Id==id)??throw new InvalidOperationException("Missing Railyard control: "+id);
            var point=new Vector2(control.X+control.W/2,control.Y+control.H/2);
            _uiFixturePointer=point;_uiFixtureDown=true;HandleUiPointer(point,true,true);
        });
        void Release(string id)=>Step("release "+id,()=>
        {
            var c=_shellControls.FirstOrDefault(c=>c.Id==id)??throw new InvalidOperationException("Missing Railyard release: "+id);
            var point=new Vector2(c.X+c.W/2,c.Y+c.H/2);
            _uiFixtureDown=false;HandleUiPointer(point,false,false);_uiFixtureDown=null;_uiFixturePointer=null;
        });
        void Tap(string id){Click(id);Release(id);}
        void Capture(string name)=>Step("capture original viewport "+name,()=>
        {
            string dir=_options.ShellCaptureDir??throw new InvalidOperationException("Railyard reference capture directory required.");
            CaptureShellReferenceFrame(Path.Combine(dir,name+".png"),3020,1440,
                ()=>_railyardRenderer!.DrawRailyard(_railyardPreview!,3020f/1440),
                ()=>DrawRailyard(3020,1440));
        });
        Check("Railyard tile enabled",()=>BrowserMenuTileEnabled(3)&&_shellControls.Any(c=>c.Id=="main-railyard"&&c.Enabled));
        Tap("main-railyard");
        Step("wait original Railyard models",null,()=>_railyardPreview is not null,4800);
        Check("Railyard owns no route simulation or VM",()=>_shellState==ShellStateKind.Railyard&&_scene is null&&_sim is null&&_gslHost is null&&RailyardOwnsPreview);
        Check("all102 original vehicle identities and45 shed parts",()=>_railyardCatalog!.Entries.Count==102&&_railyardPreview!.Shed.Count==45);
        Check("all original Railyard rows have their source side-view image",()=>_railyardCatalog!.Entries.All(e=>
            RailyardThumbnail(e) is {} file&&Art(file) is not null));
        Check("original Railyard control artwork is loaded",()=>new[]{"railyard_rotate_clockwise_off.png","railyard_zoom_in_off.png","railyard_zoom_out_off.png","railyard_arrow_off.png","railyard_bookmark_on.png","railyard_bookmark_off.png","railyard_bookmark_down.png","railyard_scroll_arrow.png","railyard_scroll_thumb.png","railyard_ry_exit_off.png","railyard_ry_blank_off.png"}.All(f=>Art(f) is not null));
        Check("actual selected model GPU draws",()=>_railyardRenderer!.RailyardShedDrawCalls==45&&_railyardRenderer.RailyardVehicleDrawCalls==_railyardPreview!.SourceInstanceCount,
            ()=>$"shed={_railyardRenderer!.RailyardShedDrawCalls},vehicle={_railyardRenderer.RailyardVehicleDrawCalls}");
        Step("frame original ATSF Baggage Car",()=>
        {
            _railyardPreferences!.FavoritesOnly=false;_railyardPreferences.Sort=RailyardSort.Name;_railyardPreferences.Descending=false;
            RefreshRailyardRows();SelectRailyard(_railyardCatalog!.Entries.Single(e=>e.Kuid=="-1:100159"));
        });
        Capture("railyard-expanded");
        Step("declare reference Favorites list state",()=>
        {
            _railyardPreferences!.FavoritesOnly=true;RefreshRailyardRows();
        });
        Check("source Favorites query has all63 authored identities",()=>_railyardRows.Count==63&&
            _railyardRows.Select(r=>r.Kuid).ToHashSet(StringComparer.Ordinal).SetEquals(_railyardCatalog!.SourceFavorites));
        Capture("railyard-expanded-favorites");
        Step("restore ordinary list after matching-state capture",()=>
        {
            _railyardPreferences!.FavoritesOnly=false;RefreshRailyardRows();
        });
        Tap("railyard-collapse");
        Check("list collapse preserves actual model",()=>_railyardCollapsed&&_railyardPreview!.Selected!.Kuid=="-1:100159"&&!_shellControls.Any(c=>c.Id.StartsWith("railyard-row-")));
        Capture("railyard-collapsed");
        Step("capture raw showroom without UI for material diagnostics",()=>
        {
            string dir=_options.ShellCaptureDir??throw new InvalidOperationException("Railyard reference capture directory required.");
            CaptureShellReferenceFrame(Path.Combine(dir,"railyard-world-only.png"),3020,1440,
                ()=>_railyardRenderer!.DrawRailyard(_railyardPreview!,3020f/1440),()=>{});
        });
        float yaw=0,distance=0;Vector3 eye=default;
        Step("record preview camera",()=>{yaw=_railyardPreview!.Orbit;distance=_railyardPreview.Distance;eye=_railyardPreview.Camera.Position;});
        Tap("railyard-rotate-right");Tap("railyard-zoom-in");
        Check("rotate and zoom change real view camera",()=>_railyardPreview!.Orbit!=yaw&&_railyardPreview.Distance<distance&&_railyardPreview.Camera.Position!=eye);
        float heldVelocity=0;int heldFrames=0;
        Click("railyard-rotate-right");
        Step("hold actual showroom rotate control",done:()=>++heldFrames>=5);
        Check("held showroom rotate feeds original momentum",()=>_railyardPreview!.Motion.Held==RailyardCameraInput.RotateRight&&_railyardPreview.Motion.YawVelocity>0);
        Step("move held pointer outside showroom rotate control",()=>{heldVelocity=_railyardPreview!.Motion.YawVelocity;_uiFixturePointer=new(-10,-10);});
        Check("pointer outside stops showroom held callbacks while source inertia decays",()=>_railyardPreview!.Motion.Held==RailyardCameraInput.None&&_railyardPreview.Motion.YawVelocity<heldVelocity);
        Step("release showroom pointer outside",()=>{_uiFixtureDown=false;HandleUiPointer(new(-10,-10),false,false);_uiFixtureDown=null;_uiFixturePointer=null;});
        Tap("railyard-collapse");
        Tap("railyard-info");
        Check("Info displays description alone using the original 29-line wrap",()=>_railyardInfo&&
            _railyardInfoText==_railyardPreview!.Selected!.Description&&_railyardInfoLines is{Count:29} lines&&
            lines[0]=="\r"&&lines[1]=="SUPER CHIEF\r"&&
            lines[3]=="The Atchison Topeka & Santa Fe railroad launched the first streamlined "&&
            lines[4]=="Super Chief in 1937 with lightweight, fluted stainless-steel cars built by "&&
            lines[6]=="train made the journey between Chicago's Dearborn Station and Union "&&
            lines[27]=="Bogie Wheelbase: 2.590m"&&lines[28]=="",
            ()=>$"description={_railyardInfoText==_railyardPreview!.Selected!.Description}; lines={_railyardInfoLines?.Count}");
        Check("original Info owner hides Favorites and collapse and removes list selection",()=>
            !_shellControls.Any(c=>c.Id is "railyard-favorites" or "railyard-collapse")&&
            !_shellControls.Any(c=>c.Id.StartsWith("railyard-row-",StringComparison.Ordinal))&&
            _shellControls.Any(c=>c.Id=="railyard-info-up")&&_shellControls.Any(c=>c.Id=="railyard-info-down"));
        Capture("railyard-info");
        Tap("railyard-help");
        Check("Railyard source Help radio opens search without changing the Info owner",()=>
            _sourceHelpOpen78&&SourceHelpOwnsInput78&&_railyardInfo&&
            _shellControls.Any(c=>c.Id=="source-help-edit78"));
        Capture("railyard-info-help-search");
        Tap("railyard-help");
        Check("Railyard Help toggles off while its actual Info selection remains",()=>
            !_sourceHelpOpen78&&_railyardInfo&&_railyardPreview!.Selected!.Kuid=="-1:100159");
        Tap("railyard-info");
        int previousScroll=0;
        Step("record list scroll",()=>previousScroll=_railyardScroll);
        Tap("railyard-scroll-down");
        Check("real list scroll exposes next installed vehicle",()=>_railyardScroll==previousScroll+1&&_railyardRows.Count==102);
        Tap("railyard-sort-origin");
        Check("origin sort uses source metadata",()=>_railyardPreferences!.Sort==RailyardSort.Origin&&_railyardRows.Select(r=>r.Origin).SequenceEqual(_railyardRows.Select(r=>r.Origin).OrderBy(r=>r,StringComparer.OrdinalIgnoreCase)));
        Tap("railyard-sort-company");
        Check("company sort uses source metadata",()=>_railyardPreferences!.Sort==RailyardSort.Company);
        Tap("railyard-sort-favorite");
        Check("favorite sort uses actual preference",()=>_railyardPreferences!.Sort==RailyardSort.Favorite);
        Tap("railyard-sort-name");
        string favoriteKey="";bool favoriteBefore=false;
        Step("record source first favorite",()=>{favoriteKey=_railyardRows[0].Kuid;favoriteBefore=_railyardPreferences!.Favorites.Contains(favoriteKey);});
        Tap("railyard-favorite-0");
        Check("favorite toggle persists to freshly decoded file",()=>RailyardPreferences.Load(_options.StateDir,_railyardCatalog!).Favorites.Contains(favoriteKey)!=favoriteBefore);
        Tap("railyard-favorites");
        Check("Favorites filters by persisted KUID",()=>_railyardPreferences!.FavoritesOnly&&_railyardRows.All(e=>_railyardPreferences.Favorites.Contains(e.Kuid)));
        Tap("railyard-favorites");
        string selectedKey="";
        Tap("railyard-row-1");
        Step("record chosen vehicle",()=>selectedKey=_railyardPreview!.Selected!.Kuid);
        Check("row selection switches actual original mesh instances",()=>_railyardPreview!.Selected!.Kuid==_railyardRows[1].Kuid&&_railyardPreview.Vehicle.Count==_railyardPreview.SourceInstanceCount);
        Step("exercise all installed model uploads",()=>
        {
            foreach(var entry in _railyardCatalog!.Entries)
            {
                _railyardPreview!.Select(entry);
                RecordShellCheck("Railyard original model "+entry.Kuid,_railyardPreview.Vehicle.Count==_railyardPreview.SourceInstanceCount&&_railyardPreview.Vehicle.All(p=>p.Mesh.IndexCount>0&&p.Material.Id>=0&&p.Mesh.IsGpuResident),entry.Name);
            }
            SelectRailyard(_railyardCatalog.Entries.Single(e=>e.Kuid==selectedKey));
        },max:2400);
        Step("exercise original showroom body animation on real GPU parts",()=>
        {
            var preview=_railyardPreview!;
            var retired=preview.Animation;
            preview.Select(_railyardCatalog!.Entries.Single(e=>e.Kuid=="-1:100051"));
            var model=preview.Animation??throw new InvalidOperationException("Original DD40 showroom animation is absent.");
            RecordShellCheck("selecting another showroom vehicle retires its previous animation resources",retired is null||!retired.Ready,null);
            RecordShellCheck("showroom DD40 owns eight original fan slots after actual GPU admission",model.Ready&&Enumerable.Range(0,8).All(i=>model.MeshSlots.ContainsKey("fan-"+i)),null);
            var fan=model.MeshSlots["fan-0"];int ordinal=fan.Definition.Parts[0];
            RecordShellCheck("showroom retains eight distinct original fan attachment frames",model.PartInstancePoses(ordinal) is {Count:8} poses&&poses.Distinct().Count()==8,null);
            RecordShellCheck("showroom publishes every source mesh instance",preview.Vehicle.Count==preview.SourceInstanceCount&&preview.Vehicle.Count>preview.Selected!.Template.Parts.Count&&preview.Vehicle.GroupBy(p=>p.Mesh).Any(g=>g.Count()==8),null);
            string before=JsonSerializer.Serialize(model.Capture());
            for(int i=0;i<16;i++)_railyardRenderer!.DrawRailyard(preview,3020f/1440);
            RecordShellCheck("showroom rendering never advances animation clocks",before==JsonSerializer.Serialize(model.Capture()),null);
            RecordShellCheck("actual showroom renderer draws all expanded original instances",_railyardRenderer!.RailyardVehicleDrawCalls==preview.SourceInstanceCount,null);
            var initial=preview.Vehicle.Select(p=>p.Model).ToArray();float phase=fan.Holder.Animation!.Phase;
            var bogies=model.Bogies.Values.Select(b=>b.Animation?.Phase).ToArray();long updates=model.Updates;
            for(int i=0;i<17;i++)preview.Advance(1d/60);
            RecordShellCheck("configured showroom loops advance actual fan matrices",phase!=fan.Holder.Animation.Phase&&!initial.SequenceEqual(preview.Vehicle.Select(p=>p.Model)),null);
            RecordShellCheck("showroom animation advances exactly once per committed 60Hz phase",model.Updates==updates+17,null);
            RecordShellCheck("showroom bogies receive no invented driving motion",bogies.SequenceEqual(model.Bogies.Values.Select(b=>b.Animation?.Phase)),null);
        });
        Capture("railyard-dd40-body-animation");
        Step("restore actual selected showroom vehicle after animation proof",()=>SelectRailyard(_railyardCatalog!.Entries.Single(e=>e.Kuid==selectedKey)));
        Tap("railyard-back");
        Check("back disposes showroom and returns to main menu",()=>_shellState==ShellStateKind.MainMenu&&!RailyardOwnsPreview&&_railyardRenderer is null&&_scene is null&&_sim is null);
        Tap("main-railyard");
        Step("wait fresh Railyard owner",null,()=>_railyardPreview is not null,4800);
        Check("fresh preview restores favorite and selection",()=>_railyardPreview!.Selected!.Kuid==selectedKey&&_railyardPreferences!.Favorites.Contains(favoriteKey)!=favoriteBefore);
        Tap("railyard-menu");
        Check("main menu header exits Railyard",()=>_shellState==ShellStateKind.MainMenu&&!RailyardOwnsPreview);
    }
}
