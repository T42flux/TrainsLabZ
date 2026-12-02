using System.Text.Json;
using System.Text;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

public sealed record NativeTrainVehicleEdit93(int Ordinal,string Name,byte Layer,NativeTrackCoordinate Coordinate,TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate Position,uint YawBits,bool Reversed)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? RunningNumber98 { get; init; }
}
public sealed record NativeTrainConstruction93(NativeEditorTrainKey93 Target,NativeEditorTrainKey93 Template,string TemplateSha256,NativeTrainVehicleEdit93[] Vehicles,bool Deleted=false,NativeTrainComposition93? Composition=null);
public sealed record NativeTrainAuthoringSave93(string Schema,string OriginalRouteSha256,string OriginalProfileSha256,string RouteSha256,string ProfileSha256,NativeTrainConstruction93[] Constructions,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    byte[]? LocalSessionTrainBank98=null);

/// <summary>Real native train editing over retained full source templates.
/// No Driver spawn request or runtime ID is involved. Native container IDs use
/// the existing WorldList allocator; history reserves every retained identity.
/// Whole-template edits preserve their undecoded per-consist trailer exactly.</summary>
public sealed class NativeTrainAuthoring93
{
    private readonly NativeTrainAuthoringBank93 route,profile;
    private readonly Dictionary<NativeEditorTrainKey93,(byte[] Record,NativeEditorTrain93 Description)> templates=new();
    private readonly SurveyorS1Ids ids=new();private readonly int thread=Environment.CurrentManagedThreadId;
    private readonly byte[] originalRoute,originalProfile;
    private readonly bool absentProfile98;
    private readonly bool localSessionTrains98;
    private readonly NativeTrainStockBroker93 stock=new();
    private readonly List<NativeTrainStockSource93> installedSources=new();
    public IReadOnlyList<NativeTrainStock93> NativeStock93 {get{Ready();return stock.Stock;}}
    internal NativeTrainStock93[] InstalledPaletteFrames98() { Ready(); return stock.PaletteFrames98().ToArray(); }
    public void AdmitInstalledStock93(IEnumerable<NativeTrainStockSource93> sources)
    {
        Ready();foreach(var source in sources)
        {var copy=source with{NativeBytes=(byte[])source.NativeBytes.Clone()};stock.Admit(copy,true);installedSources.Add(copy);AdmitDonorManager97f1(copy);}
    }
    // build97-fix1: a route with no original trains (the blank New Route) borrows the TrainControls manager record of a
    // train in the installed session that supplies the stock. Keys sit above the WorldList allocation range.
    private readonly Dictionary<string,NativeEditorTrainKey93> donorManagers97f1=new(StringComparer.Ordinal);
    private static bool Donor97f1(NativeEditorTrainKey93 key)=>key.Id>=2000000u;
    private void AdmitDonorManager97f1(NativeTrainStockSource93 source)
    {
        string hash=NativeTrainAuthoringBank93.Hash(source.NativeBytes);if(donorManagers97f1.ContainsKey(hash))return;
        var bank=new NativeTrainAuthoringBank93(source.NativeBytes,source.Session);
        foreach(var train in bank.Read())
        {
            byte[] record=bank.Record(train.Key.Id);
            uint selected = NativeTrainAuthoringBank93.U(record,record.Length-4);
            bool originalFresh = source.FreshPlacement98 && source.LocalSelection98 is { } member &&
                train.Key.Id == member.Train && train.Vehicles.Count == 1 && train.Vehicles[0].Resource == member.Resource && selected == 0;
            if(train.Vehicles.Count==0||train.Sha256==Backend20.SurveyorTrainLayers20.RetainedVehicle13Sha98||
                NativeTrainAuthoringBank93.U(record,24)!=9||(selected!=uint.MaxValue&&!originalFresh))continue;
            var key=new NativeEditorTrainKey93(train.Key.Session,2000000u+(Convert.ToUInt32(hash[..5],16)<<1)+(train.Key.Session?1u:0u));
            if(templates.ContainsKey(key))return;
            templates.Add(key,(record,train with{Key=key}));donorManagers97f1[hash]=key;return; // build97-fix10: own key
        }
    }
    private readonly List<State> history=new();private int cursor;private Dictionary<NativeEditorTrainKey93,NativeTrainConstruction93> edits=new();
    private sealed record State(byte[] Route,byte[] Profile,Dictionary<NativeEditorTrainKey93,NativeTrainConstruction93> Edits);
    public sealed class Checkpoint93
    {
        private readonly NativeTrainAuthoring93 owner;
        private readonly State current;
        private readonly State[] journal;
        private readonly int position;
        private Checkpoint93(NativeTrainAuthoring93 owner)
        {this.owner=owner;current=owner.CaptureState();journal=owner.history.ToArray();position=owner.cursor;}
        internal void Restore(NativeTrainAuthoring93 actual)
        {if(!ReferenceEquals(owner,actual))throw new InvalidOperationException("Foreign native train checkpoint.");actual.Restore(current);actual.history.Clear();actual.history.AddRange(journal);actual.cursor=position;actual.Revision++;actual.Reserve();}
        internal static Checkpoint93 Capture(NativeTrainAuthoring93 owner)=>new(owner);
    }
    public Checkpoint93 CaptureCheckpoint93(){Ready();return Checkpoint93.Capture(this);}
    public void RestoreCheckpoint93(Checkpoint93 checkpoint){Ready();checkpoint.Restore(this);}
    public long Revision {get;private set;}
    public bool CanUndo=>cursor>0;public bool CanRedo=>cursor<history.Count-1;
    public int HistoryPosition93 {get{Ready();return cursor;}}
    public void RestoreHistoryPosition93(int position)
    {Ready();if(position<0||position>=history.Count)throw new InvalidOperationException("Native train history position is not owned by this retained journal.");Restore(history[position]);cursor=position;Revision++;Reserve();}
    public NativeTrainAuthoring93(byte[] routeTrc,byte[] profileDat) : this(routeTrc, profileDat, false) { }
    internal NativeTrainAuthoring93(byte[] routeTrc,byte[] profileDat,bool absentProfile98,bool localSessionTrains98=false)
    {
        if (localSessionTrains98 && (!absentProfile98 || profileDat.Length != 0))
            throw new InvalidDataException("Local TrainControls start from an empty bank on a map-only source.");
        originalRoute=(byte[])routeTrc.Clone();originalProfile=(byte[])profileDat.Clone();route=new(routeTrc,false);
        this.localSessionTrains98 = localSessionTrains98;
        this.absentProfile98 = absentProfile98 && !localSessionTrains98;
        profile=new(profileDat,true,this.absentProfile98,localSessionTrains98);
        stock.Admit(new("route/mapfile.trc",false,originalRoute),true);
        if (!absentProfile98) stock.Admit(new("session/profile.dat",true,originalProfile),true);
        foreach(var bank in new[]{route,profile})foreach(var train in bank.Read())
        {if(templates.ContainsKey(train.Key))throw new InvalidDataException("Duplicate native train template key.");templates.Add(train.Key,(bank.Record(train.Key.Id),train));ids.Restore(train.Key.Id);}
        history.Add(CaptureState());
    }
    private void Ready(){if(Environment.CurrentManagedThreadId!=thread)throw new InvalidOperationException("Native train authoring source thread required.");}
    private NativeTrainAuthoringBank93 Bank(bool session)=>session?profile:route;
    public IReadOnlyList<NativeEditorTrain93> Trains {get{Ready();return route.Read().Concat(profile.Read()).ToArray();}}
    public IReadOnlyList<NativeEditorTrain93> Templates
    {
        get
        {
            Ready();
            return templates.Values.Select(value => value.Description)
                .Where(train => train.Vehicles.Count > 0 &&
                    train.Sha256 != Backend20.SurveyorTrainLayers20.RetainedVehicle13Sha98).ToArray();
        }
    }
    public byte[] RouteBytes(){Ready();return route.Capture();}public byte[] ProfileBytes(){Ready();return profile.Capture();}
    private State CaptureState()=>new(route.Capture(),profile.Capture(),new(edits));
    private void Restore(State s){route.Restore(s.Route);profile.Restore(s.Profile);edits=new(s.Edits);}
    private void Change(Action action)
    {
        Ready();var before=CaptureState();try{action();OrderTransferredBanks98();if(cursor+1<history.Count)history.RemoveRange(cursor+1,history.Count-cursor-1);history.Add(CaptureState());cursor++;Revision++;Reserve();}catch{Restore(before);throw;}
    }
    private void Reserve()
    {
        var reserved=new HashSet<uint>();foreach(var state in history)foreach(var key in state.Edits.Keys)reserved.Add(key.Id);ids.Reserve(reserved);
    }
    public void Undo(){Ready();if(!CanUndo)return;Restore(history[--cursor]);Revision++;Reserve();}
    public void Redo(){Ready();if(!CanRedo)return;Restore(history[++cursor]);Revision++;Reserve();}
    public NativeEditorTrainKey93 Add(NativeEditorTrainKey93 actualTemplate,bool session,byte layer,IReadOnlyList<NativeTrainVehicleEdit93> placements)
    {
        Ready();if(session?layer<128||layer>=192:layer>=64)throw new ArgumentException("Actual train layer belongs to the other native bank.");
        if(!templates.TryGetValue(actualTemplate,out var template))throw new KeyNotFoundException("Original framed native train template is not admitted.");
        uint id=ids.Allocate(layer);var key=new NativeEditorTrainKey93(session,id);
        try{Change(()=>{var recipe=new NativeTrainConstruction93(key,actualTemplate,template.Description.Sha256,placements.ToArray());ApplyRecipe(recipe);edits[key]=recipe;});return key;}
        catch{ids.Remove(id);throw;}
    }
    public void Edit(NativeEditorTrainKey93 key,IReadOnlyList<NativeTrainVehicleEdit93> placements)
    {
        Ready();var existing=Trains.Single(t=>t.Key==key);var source=edits.TryGetValue(key,out var prior)?prior.Template:key;
        if(!templates.TryGetValue(source,out var template))throw new InvalidDataException("Edited train lost its native source template.");
        var edited = placements.Select(edit => edit.RunningNumber98 is not null || (uint)edit.Ordinal >= (uint)existing.Vehicles.Count
            ? edit : edit with { RunningNumber98 = existing.Vehicles[edit.Ordinal].RunningNumber98 }).ToArray();
        Change(()=>{var recipe=new NativeTrainConstruction93(key,source,template.Description.Sha256,edited,Composition:prior?.Composition);ApplyRecipe(recipe);edits[key]=recipe;});
    }
    public NativeEditorTrainKey93 AddStock93(NativeTrainStockKey93 member,bool session,byte layer,IReadOnlyList<NativeTrainVehicleEdit93> placements)
    {
        return AddInstalledConsist98(new[] { member }, session, layer, placements);
    }
    internal NativeEditorTrainKey93 AddInstalledConsist98(NativeTrainStockKey93[] members, bool session, byte layer,
        IReadOnlyList<NativeTrainVehicleEdit93> placements)
    {
        Ready();if(session?layer<128||layer>=192:layer>=64)throw new ArgumentException("Native stock destination belongs to another layer bank.");
        if (members.Length == 0 || members.Length != placements.Count)
            throw new InvalidDataException("A native consist requires a placement for every admitted member frame.");
        foreach (var member in members) _ = stock.Require(member);
        var manager=templates.FirstOrDefault(t=>!Donor97f1(t.Key)&&t.Value.Description.Vehicles.Count>0&&
            NativeTrainAuthoringBank93.U(t.Value.Record,24)==9&&NativeTrainAuthoringBank93.U(t.Value.Record,t.Value.Record.Length-4)==uint.MaxValue);
        string donorHash = members[0].SourceSha256 == NativeTrainStockBroker93.LegacyStockSha98
            ? NativeTrainStockBroker93.OriginalDonorSha98 : members[0].SourceSha256;
        if(manager.Value.Description is null&&donorManagers97f1.TryGetValue(donorHash,out var donor97f1))manager=new(donor97f1,templates[donor97f1]);
        if(manager.Value.Description is null)throw new InvalidOperationException("Native stock construction requires a retained original TrainControls manager template.");
        uint id=ids.Allocate(layer);var key=new NativeEditorTrainKey93(session,id);
        try{Change(()=>{var recipe=new NativeTrainConstruction93(key,manager.Key,manager.Value.Description.Sha256,placements.ToArray(),Composition:new((NativeTrainStockKey93[])members.Clone(),uint.MaxValue));ApplyRecipe(recipe);edits[key]=recipe;});return key;}
        catch{ids.Remove(id);throw;}
    }
    public NativeTrainStockKey93[] StockMembers93(NativeEditorTrainKey93 key)
    {
        Ready();
        if (!Trains.Any(train => train.Key == key))
            throw new InvalidOperationException("The existing train is no longer present.");
        return (NativeTrainStockKey93[])MemberFrames98(key).Clone();
    }
    public bool CanComposeStock93(NativeEditorTrainKey93 key)
    {
        Ready();
        return Trains.Any(t => t.Key == key) && DescribeMemberFrames98(key).All(stock.HasFrame98);
    }
    public void ComposeStock93(NativeEditorTrainKey93 key,IReadOnlyList<NativeTrainStockKey93> members,IReadOnlyList<NativeTrainVehicleEdit93> placements,int removedOrdinal=-1,int insertedOrdinal98=-1)
    {
        Ready();var current=Trains.Single(t=>t.Key==key);var oldMembers=StockMembers93(key);var prior=edits.GetValueOrDefault(key);var origin=prior?.Template??key;
        uint selected=prior?.Composition?.SelectedOrdinal??NativeTrainAuthoringBank93.U(Bank(key.Session).Record(key.Id),Bank(key.Session).Record(key.Id).Length-4);
        if(removedOrdinal>=0&&selected!=uint.MaxValue){if(selected==(uint)removedOrdinal)selected=uint.MaxValue;else if(selected>(uint)removedOrdinal)selected--;}
        if (insertedOrdinal98 >= 0 && selected != uint.MaxValue && selected >= insertedOrdinal98) selected++;
        if(members.Count==0)throw new InvalidOperationException("Delete the owning train to remove its final car.");
        Change(()=>{var recipe=new NativeTrainConstruction93(key,origin,templates[origin].Description.Sha256,placements.ToArray(),Composition:new(members.ToArray(),selected));ApplyRecipe(recipe);edits[key]=recipe;});
    }
    internal NativeEditorVehicle93 StockVehicle98(NativeTrainStockKey93 key) => stock.Require(key).Stock.Vehicle;

    private NativeTrainStockKey93[] MemberFrames98(NativeEditorTrainKey93 train)
    {
        var members = DescribeMemberFrames98(train);
        if (!members.All(stock.HasFrame98))
            throw new InvalidOperationException("This consist's individual vehicle state is unavailable for membership edits.");
        return members;
    }

    private NativeTrainStockKey93[] DescribeMemberFrames98(NativeEditorTrainKey93 train)
    {
        var prior = edits.GetValueOrDefault(train);
        if (prior?.Composition is { } composition) return composition.Members;
        var template = prior?.Template ?? train;
        var source = templates[template].Description;
        string hash = NativeTrainAuthoringBank93.Hash(template.Session ? originalProfile : originalRoute);
        return source.Vehicles.Select(v => new NativeTrainStockKey93(hash, template.Session, template.Id, v.Ordinal)).ToArray();
    }

    private void ApplyMemberRemoval98(NativeEditorTrainKey93 train, int ordinal, NativeTrainStockKey93[] members,
        IReadOnlyList<NativeTrainVehicleEdit93> remaining)
    {
        var prior = edits.GetValueOrDefault(train);
        var template = prior?.Template ?? train;
        var record = Bank(train.Session).Record(train.Id);
        uint selected = NativeTrainAuthoringBank93.U(record, record.Length - 4);
        if (selected == (uint)ordinal) selected = uint.MaxValue;
        else if (selected != uint.MaxValue && selected > (uint)ordinal) selected--;
        var composition = new NativeTrainComposition93(members.Where((_, index) => index != ordinal).ToArray(), selected);
        var recipe = new NativeTrainConstruction93(train, template, templates[template].Description.Sha256,
            remaining.ToArray(), Composition: composition);
        ApplyRecipe(recipe);
        edits[train] = recipe;
    }

    public void RemoveMember98(NativeEditorTrainKey93 train, int ordinal, IReadOnlyList<NativeTrainVehicleEdit93> remaining)
    {
        var members = MemberFrames98(train);
        Change(() => ApplyMemberRemoval98(train, ordinal, members, remaining));
    }

    public NativeEditorTrainKey93 MoveMember98(NativeEditorTrainKey93 train, int ordinal,
        IReadOnlyList<NativeTrainVehicleEdit93> remaining, IReadOnlyList<NativeTrainVehicleEdit93> moved)
    {
        var members = MemberFrames98(train);
        var template = edits.GetValueOrDefault(train)?.Template ?? train;
        uint id = ids.Allocate(moved[0].Layer);
        var target = new NativeEditorTrainKey93(train.Session, id);
        try
        {
            Change(() =>
            {
                ApplyMemberRemoval98(train, ordinal, members, remaining);
                var recipe = new NativeTrainConstruction93(target, template, templates[template].Description.Sha256,
                    moved.ToArray(), Composition: new NativeTrainComposition93(new[] { members[ordinal] }, uint.MaxValue));
                ApplyRecipe(recipe);
                edits[target] = recipe;
            });
            return target;
        }
        catch
        {
            ids.Remove(id);
            throw;
        }
    }

    public void Delete(NativeEditorTrainKey93 key)
    {
        Ready();
        _ = Trains.Single(t => t.Key == key);
        Change(() => DeleteRecord98(key));
    }

    private void DeleteRecord98(NativeEditorTrainKey93 key)
    {
        var template = edits.GetValueOrDefault(key)?.Template ?? key;
        Bank(key.Session).Put(key.Id, null);
        edits[key] = new(key, template, templates[template].Description.Sha256, [], true);
    }

    private uint SelectedMember98(NativeEditorTrainKey93 key)
    {
        var record = Bank(key.Session).Record(key.Id);
        return NativeTrainAuthoringBank93.U(record, record.Length - 4);
    }

    private void WriteStockComposition98(NativeEditorTrainKey93 key, NativeEditorTrainKey93 template,
        NativeTrainStockKey93[] members, NativeTrainVehicleEdit93[] poses, uint selected)
    {
        var recipe = new NativeTrainConstruction93(key, template, templates[template].Description.Sha256,
            poses, Composition: new(members, selected));
        ApplyRecipe(recipe);
        edits[key] = recipe;
    }

    internal void ReverseHeading98(NativeEditorTrainKey93 train, NativeTrainVehicleEdit93[] poses)
    {
        if (poses.Length == 1)
        {
            Edit(train, poses);
            return;
        }
        var members = StockMembers93(train);
        Array.Reverse(members);
        var template = edits.GetValueOrDefault(train)?.Template ?? train;
        uint selected = SelectedMember98(train);
        if (selected < (uint)members.Length) selected = (uint)members.Length - 1 - selected;
        Change(() => WriteStockComposition98(train, template, members, poses, selected));
    }

    internal NativeEditorTrainKey93 SplitStock98(NativeEditorTrainKey93 source, int split,
        NativeTrainVehicleEdit93[] poses)
    {
        var members = MemberFrames98(source);
        if (split <= 0 || split >= members.Length) throw new ArgumentOutOfRangeException(nameof(split));
        var template = edits.GetValueOrDefault(source)?.Template ?? source;
        uint selected = SelectedMember98(source);
        var detached = new NativeEditorTrainKey93(source.Session, ids.Allocate(poses[split].Layer));
        try
        {
            Change(() =>
            {
                WriteStockComposition98(source, template, members[..split], poses[..split],
                    selected < (uint)split ? selected : uint.MaxValue);
                WriteStockComposition98(detached, template, members[split..], poses[split..]
                    .Select((pose, i) => pose with { Ordinal = i }).ToArray(),
                    selected != uint.MaxValue && selected >= (uint)split ? selected - (uint)split : uint.MaxValue);
            });
            return detached;
        }
        catch
        {
            ids.Remove(detached.Id);
            throw;
        }
    }

    internal void JoinMovedStock98(NativeEditorTrainKey93 source, int ordinal, bool consist,
        NativeTrainVehicleEdit93[] retained, NativeEditorTrainKey93 target, bool head, bool reverse,
        NativeTrainVehicleEdit93[] joined)
    {
        var sourceMembers = MemberFrames98(source);
        var targetMembers = MemberFrames98(target);
        var moving = consist ? sourceMembers : new[] { sourceMembers[ordinal] };
        uint selected = SelectedMember98(target);
        uint sourceSelected = SelectedMember98(source);
        uint movedSelected = consist ? sourceSelected : sourceSelected == (uint)ordinal ? 0u : uint.MaxValue;
        if (reverse)
        {
            Array.Reverse(moving);
            if (movedSelected != uint.MaxValue) movedSelected = (uint)moving.Length - 1u - movedSelected;
        }
        var targetTemplate = edits.GetValueOrDefault(target)?.Template ?? target;
        if (selected != uint.MaxValue && head) selected += (uint)moving.Length;
        else if (selected == uint.MaxValue && movedSelected != uint.MaxValue)
            selected = movedSelected + (head ? 0u : (uint)targetMembers.Length);
        var members = (head ? moving.Concat(targetMembers) : targetMembers.Concat(moving)).ToArray();
        Change(() =>
        {
            if (retained.Length == 0) DeleteRecord98(source);
            else ApplyMemberRemoval98(source, ordinal, sourceMembers, retained);
            WriteStockComposition98(target, targetTemplate, members, joined, selected);
        });
    }
    private void ApplyRecipe(NativeTrainConstruction93 recipe, bool transferring = false)
    {
        if(!templates.TryGetValue(recipe.Template,out var template)||recipe.TemplateSha256!=template.Description.Sha256)throw new InvalidDataException("Native authoring receipt names a foreign/unpinned source template.");
        if(templates.ContainsKey(recipe.Target)&&recipe.Target!=recipe.Template)throw new InvalidDataException("A surviving original train cannot be silently replaced by another template.");
        if (recipe.Target.Id >= 1000000 ||
            (OtherOriginalBank98(recipe.Target) && !transferring && !edits.ContainsKey(recipe.Target)))
            throw new InvalidDataException("Native train identity violates its allocation or transfer authority.");
        if(recipe.Deleted){if(Bank(recipe.Target.Session).Read().Any(t=>t.Key.Id==recipe.Target.Id))Bank(recipe.Target.Session).Put(recipe.Target.Id,null);return;}
        if(recipe.Vehicles.Any(v=>recipe.Target.Session?v.Layer<128||v.Layer>=192:v.Layer>=64))throw new InvalidDataException("Native member layer belongs to the other train container bank.");
        var description=template.Description;byte[] bytes=(byte[])template.Record.Clone();
        if(recipe.Composition is{} composition)
        {
            bytes=stock.Compose(bytes,description,composition);NativeTrainAuthoringBank93.W(bytes,0,recipe.Target.Id);Bank(recipe.Target.Session).Put(recipe.Target.Id,bytes);description=Bank(recipe.Target.Session).Read().Single(t=>t.Key==recipe.Target);
        }
        if(recipe.Vehicles.Length!=description.Vehicles.Count||recipe.Vehicles.Length==0)throw new InvalidDataException("Native recipe must retain every admitted member's complete body and second-pass state.");
        NativeTrainAuthoringBank93.W(bytes,0,recipe.Target.Id);
        // Work backward so preceding source frame/name offsets remain exact.
        foreach(var edit in recipe.Vehicles.OrderByDescending(v=>v.Ordinal))
        {
            if(edit.Ordinal<0||edit.Ordinal>=description.Vehicles.Count)throw new InvalidDataException("Foreign native vehicle ordinal.");
            var v=description.Vehicles[edit.Ordinal];Validate(edit);int actor=v.ActorOffset,q=v.CoordinateOffset;
            WritePosition(bytes,actor+1,edit.Position);NativeTrainAuthoringBank93.W(bytes,actor+17,edit.YawBits);bytes[actor+29]=edit.Layer;
            NativeTrainAuthoringBank93.W(bytes,q+4,checked((uint)edit.Coordinate.Edge));NativeTrainAuthoringBank93.W(bytes,q+8,BitConverter.SingleToUInt32Bits(edit.Coordinate.Distance));NativeTrainAuthoringBank93.W(bytes,q+12,edit.Coordinate.Flipped?1u:0u);bytes[v.PrefixOffset+8]=edit.Reversed?(byte)1:(byte)0;
            if (recipe.Composition is { } current && PreparedElectricNativeStock98.IsSource(
                    stock.Require(current.Members[edit.Ordinal]).Stock.InstalledMember))
                PreparedElectricNativeStock98.WritePlacementPose(bytes, v, edit);
            if (edit.RunningNumber98 is { } number) bytes = NativeTrainAuthoringBank93.SetRunningNumber98(bytes, v, number);
            bytes=NativeTrainAuthoringBank93.Rename(bytes,v,edit.Name);
        }
        if(recipe.Vehicles.Select(v=>v.Ordinal).Distinct().Count()!=recipe.Vehicles.Length)throw new InvalidDataException("Duplicated native vehicle ordinal in authoring receipt.");
        var head=recipe.Vehicles.Single(v=>v.Ordinal==0).Coordinate;NativeTrainAuthoringBank93.W(bytes,36,(uint)head.Edge);NativeTrainAuthoringBank93.W(bytes,40,BitConverter.SingleToUInt32Bits(head.Distance));NativeTrainAuthoringBank93.W(bytes,44,head.Flipped?1u:0u);Bank(recipe.Target.Session).Put(recipe.Target.Id,bytes);
    }
    private static void Validate(NativeTrainVehicleEdit93 v)
    {
        var p=v.Position;if(v.Coordinate.Edge<0||!float.IsFinite(v.Coordinate.Distance)||v.Coordinate.Distance<0||!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)||p.X<0||p.X>=720||p.Y<0||p.Y>=720||!float.IsFinite(BitConverter.UInt32BitsToSingle(v.YawBits))||v.Layer is >=64 and <128 or >=192)throw new InvalidDataException("Native train edit has invalid source coordinate/pose/layer fields.");
    }
    private static void WritePosition(byte[] b,int at,TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate p)
    {System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(at,2),p.SectorX);System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(b.AsSpan(at+2,2),p.SectorY);NativeTrainAuthoringBank93.W(b,at+4,p.XBits);NativeTrainAuthoringBank93.W(b,at+8,p.YBits);NativeTrainAuthoringBank93.W(b,at+12,p.ZBits);}
    private bool OtherOriginalBank98(NativeEditorTrainKey93 key)
    {
        if (templates.ContainsKey(key)) return false;
        return templates.ContainsKey(key with { Session = !key.Session }) ||
            ((key.Id & 1) != 0) != key.Session;
    }

    internal bool RemapLayers98(IReadOnlyList<ushort> transfer, IReadOnlyList<ushort> compact,
        IReadOnlySet<uint> movedTrackHandles, byte destination)
    {
        var changed = new List<(NativeEditorTrain93 Train, byte[] Layers)>();
        foreach (var train in Trains)
        {
            // Vehicle::SetLayer propagates to the complete TrainControls owner.
            bool transferConsist = train.Vehicles.Any(vehicle =>
                transfer[vehicle.Layer] != vehicle.Layer ||
                (vehicle.Layer < destination && movedTrackHandles.Contains((uint)vehicle.Coordinate.Edge)));
            byte[] layers = train.Vehicles.Select(vehicle =>
                checked((byte)compact[transferConsist ? destination : vehicle.Layer])).ToArray();
            if (train.Vehicles.Where((vehicle, index) => layers[index] != vehicle.Layer).Any())
                changed.Add((train, layers));
        }
        if (changed.Count == 0) return false;

        Change(() =>
        {
            foreach (var (train, layers) in changed)
            {
                var source = train.Key;
                var target = source with { Session = layers[0] >= 128 };
                if (layers.Any(layer => (layer >= 128) != target.Session))
                    throw new InvalidDataException("Native consist would span two serialized train banks.");
                var prior = edits.GetValueOrDefault(source);
                var origin = prior?.Template ?? source;
                byte[] record = Bank(source.Session).Record(source.Id);
                var poses = train.Vehicles.Select((vehicle, index) =>
                {
                    int p = vehicle.ActorOffset + 1;
                    record[p + 28] = layers[index];
                    return new NativeTrainVehicleEdit93(vehicle.Ordinal, vehicle.Name, layers[index], vehicle.Coordinate,
                        TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate.Read(record, p),
                        NativeTrainAuthoringBank93.U(record, p + 16), vehicle.Reversed) { RunningNumber98 = vehicle.RunningNumber98 };
                }).ToArray();
                if (source != target)
                {
                    if (Bank(target.Session).Read().Any(row => row.Key == target))
                        throw new InvalidDataException("Native train transfer collides in the destination bank.");
                    Bank(source.Session).Put(source.Id, null);
                    edits.Remove(source);
                    if (templates.ContainsKey(source))
                        edits[source] = new(source, origin, templates[origin].Description.Sha256, [], true);
                }
                Bank(target.Session).Put(target.Id, record);
                edits[target] = new(target, origin, templates[origin].Description.Sha256, poses,
                    Composition: prior?.Composition);
            }
        });
        return true;
    }

    private void OrderTransferredBanks98()
    {
        if (!edits.Keys.Any(OtherOriginalBank98)) return;
        route.SortNativeIds98();
        profile.SortNativeIds98();
    }

    public NativeTrainAuthoringSave93 CaptureAuthority()
    {
        Ready();
        string schema = edits.Keys.Any(OtherOriginalBank98) ? "native-editor-train-authority/3" :
            edits.Values.Any(recipe => recipe.Composition is not null) ? "native-editor-train-authority/2" :
            "native-editor-train-authority/1";
        byte[] profileBytes = profile.Capture();
        return new(schema, NativeTrainAuthoringBank93.Hash(originalRoute), NativeTrainAuthoringBank93.Hash(originalProfile),
            NativeTrainAuthoringBank93.Hash(route.Capture()), NativeTrainAuthoringBank93.Hash(profileBytes),
            edits.Values.OrderBy(recipe => recipe.Target.Session).ThenBy(recipe => recipe.Target.Id).ToArray(),
            localSessionTrains98 && profileBytes.Length != 0 ? profileBytes : null);
    }
    public void ValidateCurrent(byte[] actualRoute,byte[] actualProfile)
    {
        Ready();
        var proof = new NativeTrainAuthoring93(originalRoute, originalProfile, absentProfile98 || localSessionTrains98, localSessionTrains98);
        proof.AdmitInstalledStock93(installedSources);
        proof.Reopen(CaptureAuthority(), actualRoute, actualProfile);
    }
    public void AdoptLayerOnly93(byte[] actualRoute,byte[] actualProfile)
    {
        Ready();byte[] beforeRoute=route.Capture(),beforeProfile=profile.Capture();
        new TrainzLab.Engine.Surveyor.Backend20.SurveyorTrainLayers20(beforeRoute).ValidateSave(beforeRoute,actualRoute);
        new TrainzLab.Engine.Surveyor.Backend20.SurveyorProfileTrains20(beforeProfile, absentProfile98, localSessionTrains98).ValidateSave(beforeProfile,actualProfile);
        if(beforeRoute.AsSpan().SequenceEqual(actualRoute)&&beforeProfile.AsSpan().SequenceEqual(actualProfile))return;
        Change(()=>
        {
            route.Restore(actualRoute);profile.Restore(actualProfile);
            foreach(var bank in new[]{route,profile})foreach(var train in bank.Read())
            {
                if(train.Vehicles.Count==0)continue;
                byte[] raw=bank.Record(train.Key.Id);var prior=edits.GetValueOrDefault(train.Key);var origin=prior?.Template??train.Key;var changes=new List<NativeTrainVehicleEdit93>();
                foreach(var v in train.Vehicles)
                {
                    int p=v.ActorOffset+1;var position=new TrainzLab.Engine.Surveyor.Native.SurveyorNativeCoordinate(System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(p,2)),System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(p+2,2)),NativeTrainAuthoringBank93.U(raw,p+4),NativeTrainAuthoringBank93.U(raw,p+8),NativeTrainAuthoringBank93.U(raw,p+12));changes.Add(new(v.Ordinal,v.Name,v.Layer,v.Coordinate,position,NativeTrainAuthoringBank93.U(raw,v.ActorOffset+17),v.Reversed));
                }
                edits[train.Key]=new(train.Key,origin,templates[origin].Description.Sha256,changes.ToArray(),Composition:prior?.Composition);
            }
        });
    }
    public void Reopen(NativeTrainAuthoringSave93 authority,byte[] actualRoute,byte[] actualProfile)
    {
        if(authority.Schema=="native-editor-train-authority/1"&&authority.Constructions.Any(c=>c.Composition is not null))throw new InvalidDataException("Per-car construction requires its version2 native receipt.");
        Ready();
        bool relocated = authority.Schema == "native-editor-train-authority/3";
        if (history.Count != 1 || cursor != 0 ||
            (!relocated && authority.Schema is not ("native-editor-train-authority/1" or "native-editor-train-authority/2")) ||
            authority.OriginalRouteSha256 != NativeTrainAuthoringBank93.Hash(originalRoute) ||
            authority.OriginalProfileSha256 != NativeTrainAuthoringBank93.Hash(originalProfile))
            throw new InvalidDataException("Native train authority does not belong to this pristine original source.");
        var constructions = authority.Constructions.ToDictionary(recipe => recipe.Target);
        if (localSessionTrains98)
        {
            if (!actualRoute.AsSpan().SequenceEqual(originalRoute) || constructions.Keys.Any(key => !key.Session) ||
                !actualProfile.AsSpan().SequenceEqual(authority.LocalSessionTrainBank98 ?? []))
                throw new InvalidDataException("Local TrainControls must retain the original route and own only the saved session bank.");
        }
        else if (authority.LocalSessionTrainBank98 is not null)
            throw new InvalidDataException("A local TrainControls bank belongs to a player-created Classic session.");
        if (absentProfile98 && (actualProfile.Length != 0 || constructions.Keys.Any(key => key.Session)))
            throw new InvalidDataException("The route train receipt cannot own a session on a map-only save.");
        if (constructions.Values.Where(recipe => !recipe.Deleted).GroupBy(recipe => recipe.Target.Id).Any(group => group.Count() != 1))
            throw new InvalidDataException("Native train transfer leaves duplicate live owners.");
        foreach (var key in constructions.Keys.Where(OtherOriginalBank98))
        {
            var original = key with { Session = !key.Session };
            if (!relocated || (templates.ContainsKey(original) &&
                (!constructions.TryGetValue(original, out var retired) || !retired.Deleted)))
                throw new InvalidDataException("Native train transfer lacks its original owner retirement.");
        }
        var allocated = Trains.Select(train => train.Key.Id).ToHashSet();
        Change(() =>
        {
            var ordered = relocated ? authority.Constructions.OrderByDescending(recipe => recipe.Deleted) :
                (IEnumerable<NativeTrainConstruction93>)authority.Constructions;
            foreach (var recipe in ordered)
            {
                ApplyRecipe(recipe, relocated);
                edits.Add(recipe.Target, recipe);
            }
            OrderTransferredBanks98();
            if (!route.Capture().AsSpan().SequenceEqual(actualRoute) || !profile.Capture().AsSpan().SequenceEqual(actualProfile) ||
                authority.RouteSha256 != NativeTrainAuthoringBank93.Hash(actualRoute) ||
                authority.ProfileSha256 != NativeTrainAuthoringBank93.Hash(actualProfile))
                throw new InvalidDataException("Saved native train bytes are not the exact replay of their typed construction/history authority.");
            foreach (var recipe in authority.Constructions)
                if (allocated.Add(recipe.Target.Id)) ids.Restore(recipe.Target.Id);
        });
    }
}
