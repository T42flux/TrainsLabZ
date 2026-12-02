namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

/// <summary>Typed replacement for ONLY the train portion of the earlier finite
/// hydration law. Canonical receipt replay must reproduce every native byte;
/// the existing normal vehicle factory receives actual current framed inputs.</summary>
public sealed class NativeEditorTrainHydration93
{
    private readonly byte[] route,profile;
    private readonly bool routeOnly98;
    private readonly bool localSessionTrains98;
    public NativeTrainAuthoringSave93 Authority {get;}
    public NativeEditorTrainHydration93(byte[] originalRoute,byte[] originalProfile,NativeTrainAuthoringSave93 authority,byte[] actualRoute,byte[] actualProfile,IReadOnlyList<NativeTrainStockSource93>? installedStock=null)
        : this(originalRoute,originalProfile,authority,actualRoute,actualProfile,installedStock,null) { }

    internal NativeEditorTrainHydration93(byte[] originalRoute,byte[] originalProfile,NativeTrainAuthoringSave93 authority,
        byte[] actualRoute,byte[] actualProfile,IReadOnlyList<NativeTrainStockSource93>? installedStock,
        IReadOnlyList<EditorIntegration.SurveyorProfileJunctionEdit98>? profilePoints98,bool routeOnly98=false,
        bool localSessionTrains98=false)
    {
        this.routeOnly98=routeOnly98;
        this.localSessionTrains98=localSessionTrains98;
        if (routeOnly98 && (originalProfile.Length != 0 || (!localSessionTrains98 && actualProfile.Length != 0) ||
                            profilePoints98 is { Count: > 0 }))
            throw new InvalidDataException("Map-only train hydration cannot supply an original session state.");
        var replay=new NativeTrainAuthoring93(originalRoute,originalProfile,routeOnly98,localSessionTrains98);if(installedStock is not null)replay.AdmitInstalledStock93(installedStock);
        var trainProfile=NativeProfileJunctions98.RequireAndStrip(originalProfile,actualProfile,profilePoints98);
        replay.Reopen(authority,actualRoute,trainProfile);
        route=replay.RouteBytes();profile=ReferenceEquals(trainProfile,actualProfile)?replay.ProfileBytes():(byte[])actualProfile.Clone();
        Authority=replay.CaptureAuthority();
    }
    internal bool MatchesNative98(byte[] actualRoute,byte[] actualProfile)
        => route.AsSpan().SequenceEqual(actualRoute) && profile.AsSpan().SequenceEqual(actualProfile);

    public void RequireNative(byte[] actualRoute,byte[] actualProfile)
    {if(!MatchesNative98(actualRoute,actualProfile))throw new InvalidDataException("Native train hydration source differs from its exact replayed construction authority.");}
    public void RequireNormalFactory93(NativeVehicleSceneProjection93 actual)
    {
        string profileMember = localSessionTrains98 ? NativeVehiclePopulation93.LocalSessionMember98 : "session/profile.dat";
        var inputs = new Dictionary<(string,uint,int),NativeEditorVehicle93>();
        var session = new NativeTrainAuthoringBank93(profile,true,routeOnly98 && !localSessionTrains98,localSessionTrains98);
        foreach (var bank in new[] { new NativeTrainAuthoringBank93(route,false), session })
            foreach (var train in bank.Read())
                foreach (var vehicle in train.Vehicles)
                    inputs.Add((train.Key.Session ? profileMember : "route/mapfile.trc",train.Key.Id,vehicle.Ordinal),vehicle);
        if (!routeOnly98 && actual.UnavailableOriginalConsists98.Count != 0)
            throw new InvalidDataException("Authored sessions require the complete installed native fleet.");
        var consumed=new HashSet<(string,uint,int)>();
        NativeEditorVehicle93 RequireSource(NativeVehicleSource93 source)
        {
            var key=(source.Member,source.TrainId,source.Ordinal);
            if(!consumed.Add(key)||!inputs.TryGetValue(key,out var v)||v.Resource!=source.Resource||v.Layer!=source.Layer||v.Reversed!=source.Reversed||v.Name!=source.Name||v.Coordinate!=source.Coordinate)throw new InvalidDataException("Normal vehicle factory lost or duplicated an authored field or actual source identity.");
            return v;
        }
        foreach (var inactive in actual.UnavailableOriginalConsists98)
            foreach (var car in inactive.Source.Vehicles) _=RequireSource(car);
        foreach(var member in actual.Members)
        {
            var v=RequireSource(member.Source);
            if(member.Consist<0||member.Consist>=actual.Consists.Count||member.Vehicle<0||member.Vehicle>=actual.Consists[member.Consist].Vehicles.Count)throw new InvalidDataException("Normal vehicle factory member does not own its actual roster slot.");
            var vehicle=actual.Consists[member.Consist].Vehicles[member.Vehicle];
            if(vehicle.Name!=v.Name||vehicle.TraincarKuid!=member.Model.Kuid||!Equals(vehicle.AuthoredSeed,member.Seed)||member.Model.Spec.Source=="fallback")throw new InvalidDataException("Normal model factory published a different vehicle/name/seed than its verified native member.");
            member.Seed.Validate();
        }
        if(consumed.Count!=inputs.Count||actual.Consists.Sum(c=>c.Vehicles.Count)!=actual.Members.Count)throw new InvalidDataException("The active and retained native vehicle cohorts do not cover the complete source fleet.");
    }
}
