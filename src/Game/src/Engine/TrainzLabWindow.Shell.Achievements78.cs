using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildSourceAchievementAward78Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)=>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> test)=>Step("assert "+name,()=>RecordShellCheck(name,test(),null));
        void Wait(){int frame=0;Step("wait source award paint",()=>frame=_shellFrame,()=>_shellFrame-frame>=2);}
        void Click(string id){Step("ordinary award pointer "+id,()=>ShellSyntheticClick(id));Wait();}
        string state=_options.StateDir??throw new InvalidOperationException("The completed-profile award scenario requires its isolated StateDir.");
        string store=Path.Combine(state,"ui","447264-1000","local-soup78.json"),before="";
        Step("admit explicit completed-profile UI fixture",()=>
        {
            if(File.Exists(store))throw new InvalidDataException("The award fixture preserves existing profiles; use a fresh isolated StateDir.");
            Directory.CreateDirectory(Path.GetDirectoryName(store)!);
            // Actual installed first DCC record/condition, represented as an
            // already completed local profile. No grant or statistics API runs.
            File.WriteAllText(store,JsonSerializer.Serialize(new{schema="achievements-local-soup78/1",kuid="447264:1000",
                values=new Dictionary<string,Dictionary<string,int>>{{"progress-<kuid:447264:100008>-drive-10-hours-dcc",new(){{"<kuid:-16:10240>-driving-experience-dcc",1},{"master",1}}}}}));
            before=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(store)));
            ResetSourceAchievements78();_browserSaved=_browserPopup=_browserExtraContent78=_shellSettingsOpen=false;
            SetShellState(ShellStateKind.MainMenu,"source-achievements-award78");
        });Wait();Click("browser-menu");Click("main-achievements");
        Step("activate genuine completed-profile showgrant link",()=>
        {
            LayoutShellControls();var link=_shellControls.First(c=>c.Id.StartsWith("achievements78-link-rightpane-",StringComparison.Ordinal)&&c.Text.StartsWith("live://showgrant/",StringComparison.Ordinal));
            ShellSyntheticClick(link.Id);
        });Wait();
        Check("actual compiled showgrant opens independent source award",()=>_achievements78 is{MainVisible:true,Award:{CloseEnabled:false}}&&_achievements78.Award.Rect.SequenceEqual(new[]{409,83,849,523}));
        Check("award uses original operating image and exact97 source glyphs",()=>_achievements78!.Award!.Images.ContainsKey("operating.tga")&&_achievementsAwardPaint78.Sum(p=>p.Text.Length)==97&&_shellControls.Any(c=>c.Id=="achievements78-award-ok")&&_shellControls.All(c=>c.Id!="achievements78-award-close"));
        Step("capture actual completed-profile award",()=>
        {
            File.WriteAllText(Path.Combine(state,"source-achievements78-award.json"),JsonSerializer.Serialize(new{page=_achievements78,density=AchievementsDensity78,
                paint=_achievementsAwardPaint78.Select(r=>new{r.X,r.Y,r.W,r.H,r.Text,r.Image,r.Flags,r.Rectangle,ink=new{r.Ink.X,r.Ink.Y,r.Ink.Z,r.Ink.W}}),
                qualification="Explicit existing-completed-profile fixture; unchanged compiled showgrant/DisplayAchievementGranted; no production profile, grant or statistics change."},new JsonSerializerOptions{WriteIndented=true}));
            CaptureUiReference74("achievements78-award");
        });
        Click("achievements78-award-ok");
        Check("award OK retires only original award reference",()=>_achievements78 is{MainVisible:true,Award:null}&&_achievementsHost78 is not null);
        Check("award read preserves exact existing completed-profile bytes",()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(store)))==before);
        Click("achievements78-close");
        Check("main close disposes completed-profile UI process",()=>_achievements78 is null&&_achievementsHost78 is null);
    }
    private void BuildSourceAchievements78Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> test)=>Step("assert "+name,()=>RecordShellCheck(name,test(),null));
        void Wait(){int frame=0;Step("wait Achievements actual paint",()=>frame=_shellFrame,()=>_shellFrame-frame>=2);}
        void Click(string id){Step("ordinary Achievements pointer "+id,()=>ShellSyntheticClick(id));Wait();}
        void Link(string url)
        {
            Step("ordinary source Achievements link "+url,()=>
            {
                LayoutShellControls();var control=_shellControls.First(c=>c.Id.StartsWith("achievements78-link-",StringComparison.Ordinal)&&c.Text==url);
                ShellSyntheticClick(control.Id);
            });Wait();
        }
        string state=_options.StateDir??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TrainzLab");
        string store=Path.Combine(state,"ui","447264-1000","local-soup78.json");
        string? StoreHash()=>File.Exists(store)?Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(store))):null;
        string? beforeStore=null,firstPage=null,unexpanded=null;float beforeScroll=0;
        void Capture(string name)=>Step("capture original-script Achievements "+name,()=>
        {
            RebuildSourceAchievements78();Directory.CreateDirectory(state);
            File.WriteAllText(Path.Combine(state,"source-achievements78-"+name+".json"),JsonSerializer.Serialize(new
            {
                page=_achievements78,driverDensity=AchievementsDensity78,referenceDensity=2.4f,
                panes=_achievementsPanes78.Select(p=>new{p.Id,p.X,p.Y,p.W,p.H,p.ContentH,p.Scroll,
                    paint=p.Paint.Select(r=>new{r.X,r.Y,r.W,r.H,r.Text,r.Link,r.Image,r.Flags,r.Rectangle,
                        ink=new{r.Ink.X,r.Ink.Y,r.Ink.Z,r.Ink.W}})}),
                qualification="Actual normal UI process executing installed compiled Achievements bodies. Fresh desktop local Soup profile; no World award statistics or phone raster parity claim."
            },new JsonSerializerOptions{WriteIndented=true}));
            CaptureUiReference74("achievements78-"+name);
        });
        Step("start source Achievements main menu",()=>
        {
            ResetSourceAchievements78();_browserSaved=_browserPopup=_browserExtraContent78=_shellSettingsOpen=false;
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_uiPressedControl=null;
            SetShellState(ShellStateKind.MainMenu,"source-achievements78");beforeStore=StoreHash();
        });Wait();Click("browser-menu");Click("main-achievements");
        Check("original enabled menu opens populated local Library without a World",()=>_achievements78 is not null&&_achievementsHost78 is not null&&_shellState==ShellStateKind.MainMenu&&!_browserPopup);
        Check("all three original installed categories retain source order",()=>_achievementsPanes78.Count==2&&_achievements78!.Elements["leftpane"]["html"].IndexOf("Driving Experience",StringComparison.Ordinal)<_achievements78.Elements["leftpane"]["html"].IndexOf("Sessions",StringComparison.Ordinal)&&_achievements78.Elements["leftpane"]["html"].IndexOf("Sessions",StringComparison.Ordinal)<_achievements78.Elements["leftpane"]["html"].IndexOf("Switching Experience",StringComparison.Ordinal));
        Check("source frame and authored two panes use native bounds",()=>_achievements78!.Rect.SequenceEqual(new[]{245,83,1013,513})&&_achievementsPanes78[0].X==8&&_achievementsPanes78[0].Y==56&&_achievementsPanes78[0].W==240&&_achievementsPanes78[0].H==328&&_achievementsPanes78[1].X==265&&MathF.Abs(_achievementsPanes78[1].W-501.9795f)<.001f);
        Step("remember default source page",()=>firstPage=_achievements78!.Elements["rightpane"]["html"]);
        Check("Driving page starts with original Trainee DCC Driver",()=>firstPage!.IndexOf("Trainee DCC Driver",StringComparison.Ordinal)<firstPage.IndexOf("Trainee Driver",StringComparison.Ordinal));
        Capture("driving");Link("live://category/1");
        Check("Sessions category has all four genuine source rows",()=>new[]{"Complete City and Country USA session Local Freight","Complete British Midlands session Local Passenger","Complete Outback Australia session Shunt the Yard","Complete all Trainz Sessions"}.All(name=>_achievements78!.Elements["rightpane"]["html"].Contains(name,StringComparison.Ordinal)));
        Capture("sessions");Link("live://category/2");
        Check("Switching category contains four source Hostler rows",()=>new[]{"Trainee Hostler","Qualified Hostler","Experienced Hostler","Senior Hostler"}.All(name=>_achievements78!.Elements["rightpane"]["html"].Contains(name,StringComparison.Ordinal)));
        Capture("switching");Link("live://category/0");
        Step("open original first award detail link",()=>
        {
            unexpanded=_achievements78!.Elements["rightpane"]["html"];
            string url=Regex.Match(unexpanded,"href='(live://achievement/[^']+)'" ).Groups[1].Value;
            LayoutShellControls();var link=_shellControls.First(c=>c.Id.StartsWith("achievements78-link-rightpane-",StringComparison.Ordinal)&&c.Text==url);
            ShellSyntheticClick(link.Id);
        });Wait();
        Check("original award callback expands real description and condition",()=>_achievements78!.Elements["rightpane"]["html"]!=unexpanded&&_achievements78.Elements["rightpane"]["html"].Contains("colspan='2'",StringComparison.Ordinal));
        Capture("expanded");Link("live://category/0");
        Step("wheel actual overflowing source pane",()=>
        {
            var pane=_achievementsPanes78.Single(p=>p.Id=="rightpane");beforeScroll=pane.Scroll;
            UpdateSourceAchievementsWheel78(new((_achievements78!.Rect[0]+pane.X+pane.W/2)*AchievementsDensity78,(_achievements78.Rect[1]+pane.Y+pane.H/2)*AchievementsDensity78),-1);
        });Wait();
        Check("real wheel consumer advances overflowing pane",()=>_achievementsPanes78.Single(p=>p.Id=="rightpane").Scroll>beforeScroll);
        Step("actual source scrollbar pointer drag",()=>
        {
            LayoutShellControls();var track=_shellControls.Single(c=>c.Id=="achievements78-track-rightpane");
            Vector2 from=new(track.X+track.W/2,track.Y+track.H*.35f),to=new(from.X,track.Y+track.H*.75f);
            HandleUiPointer(from,true,true);HandleUiPointer(to,false,true);HandleUiPointer(to,false,false);
        });Wait();
        Check("scrollbar drag cancels link activation and keeps source page",()=>_achievements78!.Elements["rightpane"]["html"]==firstPage&&_achievementsPanes78.Single(p=>p.Id=="rightpane").Scroll>40&&_achievementsDragPane78 is null);
        Capture("scrolled");Click("achievements78-ok");
        Check("source OK closes page and disposes its UI process",()=>_achievements78 is null&&_achievementsHost78 is null);
        Check("read-only source UI preserves existing local Soup bytes",()=>StoreHash()==beforeStore);
        Click("browser-menu");Click("main-achievements");
        Check("fresh UI process reopens the same local source page",()=>_achievements78?.Elements["rightpane"]["html"]==firstPage&&StoreHash()==beforeStore);
        Click("achievements78-close");
        Check("source close retires the reopened UI process",()=>_achievements78 is null&&_achievementsHost78 is null);
    }
}
