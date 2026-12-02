namespace TrainzLab.Engine;

internal sealed record DirectIndustryNavigation83(string RouteKey,uint IndustryIdentity,string TrackName,uint LineIdentity,uint[] Handles);

public sealed partial class GslHost
{
    private Dictionary<uint,string> directLastVisitedIndustries83=[];
    private IReadOnlyDictionary<int,uint>? directIndustryActors83;
    private TrainSim? directIndustryWorld83;
    private TrainSim? directIndustryRestoredWorld83;
    private NativeIndustryTriggers83? directIndustryTriggers83;
    private IReadOnlyDictionary<int,uint> EnsureDirectIndustryActors83()
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Industry has no current native world.");
        if(!ReferenceEquals(world,directIndustryWorld83))
        {
            var actors=world.AdmitIndustryMapActors83();
            bool adopting=ReferenceEquals(world,directIndustryRestoredWorld83);
            if(adopting)
            {
                if(directIndustryActors83 is null||actors.Count!=directIndustryActors83.Count||
                    actors.Any(row=>!directIndustryActors83.TryGetValue(row.Key,out uint prior)||prior!=row.Value)||
                    directIndustryTriggers83 is null||directIndustryLoading83 is null)
                    throw new InvalidDataException("Adopted industry world differs from the prepared native actor continuation.");
            }
            else
            {
                directIndustryTriggers83=new(world.IndustrySource83!,actors,
                    ()=>(NativeServiceWorld??throw new InvalidOperationException("Original industry has no adopted world.")).IndustryVehicleObservations83(),
                    (source,destination,major,minor)=>PostDirectIndustry83(source,destination,major,minor));
                directIndustryLoading83=null;directIndustryCommands83=new(StringComparer.Ordinal);
                directLastVisitedIndustries83=[];directIndustryPostedObserved83=0;
            }
            directIndustryActors83=actors;directIndustryWorld83=world;directIndustryRestoredWorld83=null;
            foreach(var industry in world.IndustrySource83!.Industries)
            {
                int offset=industry.RecordOffset;uint actor=directIndustryActors83[offset];
                world.BindIndustryEventPublisher83(actor,dt=>
                {
                    if(!ReferenceEquals(NativeServiceWorld,world))return;
                    int frame=unchecked((int)(world.FrameCountOwner??throw new InvalidOperationException("No native frame clock.")).Value);
                    float clock=(float)world.FrameTime.Seconds;
                    directIndustryLoading83?.TickIndustry922(offset,clock,frame);
                    (directIndustryTriggers83??throw new InvalidOperationException("Original industry trigger owner was retired.")).Tick(offset,dt,frame,clock);
                    directIndustryLoading83?.Tick(clock,frame);
                });
            }
        }
        return directIndustryActors83!;
    }
    public void InitializeInProcessIndustries83()
    {
        if(!IsInProcess83)throw new InvalidOperationException("Direct industry lifecycle requires the in-process gameplay host.");
        EnsureDirectIndustryActors83();
        EnsureDirectPortalActors83();
        if (NativeServiceWorld?.IndustrySource83?.Industries.Any(owner => owner.NorthbayWaterProcess98 || owner.NorthbayLogDeck98) == true)
            EnsureDirectIndustryLoading83();
    }
    internal void ReplayDirectIndustryTriggerEvents83(uint manager,string routeKey)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Industry replay has no current physical world.");
        var source=IndustryNavigationSources99(world).SingleOrDefault(i=>routeKey=="route:"+i.RecordOffset)
            ??throw new InvalidDataException("Industry replay has no exact original parent actor.");
        var current=world.NativeWorld!.Managers.SingleOrDefault(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==manager)
            ??throw new InvalidDataException("Industry replay has no actual current train manager.");
        if(source.ClassName=="PortalTunnel")
        {EnsureDirectPortalActors83();directPortalTriggers83!.Replay(source.RecordOffset,current.Members.Select(c=>c.NativeIdentity),true);}
        else
        {EnsureDirectIndustryActors83();directIndustryTriggers83!.Replay(source.RecordOffset,current.Members.Select(c=>c.NativeIdentity),true);}
    }
    internal DirectIndustryNavigation83 ResolveDirectIndustryNavigation83(string industryName,string trackName)
        => FindDirectIndustryNavigation98(industryName,trackName)
            ??throw new InvalidDataException("No unique original industry named "+industryName);

    private DirectIndustryNavigation83? FindDirectIndustryNavigation98(string industryName,string trackName)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Industry navigation has no current world.");
        var owner=IndustryNavigationSources99(world).SingleOrDefault(i=>i.Name==industryName);
        if(owner is null)return null;
        if(trackName.Length!=0&&!owner.HasTrack(trackName))throw new InvalidDataException("Industry has no original attached track named "+trackName);
        var track=owner.Track(trackName);
        uint identity=(owner.ClassName=="PortalTunnel"?EnsureDirectPortalActors83():EnsureDirectIndustryActors83())[owner.RecordOffset];
        var graph=world.SourceTrackGraph??throw new InvalidOperationException("Industry navigation requires its original track graph.");
        var line=graph.Factory(track.Handles[0]);
        if(!line.Definition.Items.Select(i=>i.Source.Handle).Order().SequenceEqual(track.Handles.Order()))
            throw new InvalidDataException("Industry track line has foreign authored members; fixed ownership was not bound before composition.");
        return new("route:"+owner.RecordOffset,identity,track.Name,line.Identity,(uint[])track.Handles.Clone());
    }
    internal void RecordDirectIndustryVisit83(uint manager,string routeKey)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Industry visit has no actual native world.");
        if(world.NativeWorld is not{}native||!native.Managers.Any(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==manager))
            throw new InvalidDataException("Industry visit has no live original train manager.");
        if(!IndustryNavigationSources99(world).Any(i=>routeKey=="route:"+i.RecordOffset))throw new InvalidDataException("Visited industry is not an original placed source actor.");
        directLastVisitedIndustries83[manager]=routeKey;
    }
}
