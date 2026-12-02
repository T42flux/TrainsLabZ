"""Retain incomplete original map consists during local editing and playtest."""

edit("NativeDomainBundle93.cs", "    public NativeVehiclePopulation93 Vehicles {get;}",
    """    public NativeVehiclePopulation93 Vehicles {get;}
    internal NativeVehiclePopulation93? OriginalMapVehicles98 {get;}""")
edit("NativeDomainBundle93.cs", "        Obs=new(original,files);Vehicles=new(files,routeOnly98);",
    """        Obs=new(original,files);Vehicles=new(files,routeOnly98);
        if (routeOnly98)
            OriginalMapVehicles98 = OriginalHashes["route/mapfile.trc"] == Hashes["route/mapfile.trc"]
                ? Vehicles : new NativeVehiclePopulation93(original, routeOnly98: true);""")

edit("NativeVehicleSceneProjection93.cs", "using TrainzLab.Assets;",
    "using TrainzLab.Assets;\nusing TrainzLab.Engine.Surveyor.Native;")
edit("NativeVehicleSceneProjection93.cs", "    public string SourceSha256 {get;}",
    """    internal sealed record UnavailableConsist98(NativeTrainSource93 Source, IReadOnlyList<SurveyorNativeKuid> Missing);
    internal IReadOnlyList<UnavailableConsist98> UnavailableOriginalConsists98 { get; } = [];
    internal IEnumerable<NativeVehicleSource93> SourceVehicles98 => Members.Select(member => member.Source)
        .Concat(UnavailableOriginalConsists98.SelectMany(consist => consist.Source.Vehicles));
    internal void ReportUnavailableOriginalConsists98(string area)
    {
        foreach (var consist in UnavailableOriginalConsists98)
            DebugLog.Add(DebugSeverity.Warning, area, $"Original consist {consist.Source.Key.Id} retained with " +
                $"all {consist.Source.Vehicles.Count} cars. Unavailable traincars: {string.Join(", ", consist.Missing)}.");
    }
    public string SourceSha256 {get;}""")
edit("NativeVehicleSceneProjection93.cs", '''        foreach(var train in source.Vehicles.Trains.Where(t=>t.Vehicles.Count>0))
        {
            var cars''', '''        var retained = new Dictionary<NativeDomainKey93, UnavailableConsist98>();
        if (source.OriginalMapVehicles98 is { } original)
        {
            var current = source.Vehicles.Trains.ToDictionary(train => train.Key);
            foreach (var train in original.Trains)
            {
                var missing = train.Vehicles.Select(car => car.Resource).Distinct()
                    .Where(resource => !TryModel(resource, out _)).ToArray();
                if (missing.Length == 0) continue;
                if (!current.TryGetValue(train.Key, out var unchanged) || unchanged.RecordSha256 != train.RecordSha256)
                    throw new InvalidDataException("The complete original record of an unavailable consist must be retained: " + train.Key);
                retained.Add(train.Key, new(unchanged, missing));
            }
        }
        UnavailableOriginalConsists98 = retained.Values.ToArray();
        foreach(var train in source.Vehicles.Trains.Where(t=>t.Vehicles.Count>0))
        {
            if (retained.ContainsKey(train.Key)) continue;
            var cars''')
edit("NativeVehicleSceneProjection93.cs", '''                if(!models.TryGetValue(key,out var model)||model.Kuid!=key||model.Spec.Source=="fallback"||model.Spec.Traincar!=key||model.Spec.Engine is null)throw new InvalidDataException("Current native vehicle has no actual installed model/physics broker: "+car.Resource);
                if (model.PreparedResource98 is { } prepared && prepared != car.Resource)
                    throw new InvalidDataException("Current native vehicle requires its exact prepared model revision: " + car.Resource);''',
    '''                if (!TryModel(car.Resource, out var model))
                {
                    if (models.TryGetValue(key, out var candidate) && candidate.PreparedResource98 is { } prepared && prepared != car.Resource)
                        throw new InvalidDataException("Current native vehicle requires its exact prepared model revision: " + car.Resource);
                    throw new InvalidDataException("Current native vehicle has no actual installed model/physics broker: " + car.Resource);
                }''')
edit("NativeVehicleSceneProjection93.cs", '''        Consists=consists.AsReadOnly();Members=members.AsReadOnly();
    }''',
    '''        Consists=consists.AsReadOnly();Members=members.AsReadOnly();

        bool TryModel(SurveyorNativeKuid resource,
            [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out QuickDriveVehicleTemplate? model)
        {
            string key = NativeDomainBytes93.Kuid(resource);
            return models.TryGetValue(key, out model) && model.Kuid == key && model.Spec.Source != "fallback" &&
                model.Spec.Traincar == key && model.Spec.Engine is not null &&
                (model.PreparedResource98 is not { } prepared || prepared == resource);
        }
    }''')

edit("NativeEditorTrainHydration93.cs", '''        if(actual.Members.Count!=inputs.Count)throw new InvalidDataException("Normal factory did not consume the actual authored native fleet.");
        var consumed=new HashSet<(string,uint,int)>();
        foreach(var member in actual.Members)
        {
            var source=member.Source;var key=(source.Member,source.TrainId,source.Ordinal);if(!consumed.Add(key)||!inputs.TryGetValue(key,out var v)||v.Resource!=source.Resource||v.Layer!=source.Layer||v.Reversed!=source.Reversed||v.Name!=source.Name||v.Coordinate!=source.Coordinate)throw new InvalidDataException("Normal vehicle factory lost or duplicated an authored field or actual source identity.");''',
    '''        if (!routeOnly98 && actual.UnavailableOriginalConsists98.Count != 0)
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
            var v=RequireSource(member.Source);''')
edit("NativeEditorTrainHydration93.cs", '''        if(consumed.Count!=inputs.Count||actual.Consists.Sum(c=>c.Vehicles.Count)!=inputs.Count)throw new InvalidDataException("Normal vehicle roster is not the complete one-to-one authored native fleet.");''',
    '''        if(consumed.Count!=inputs.Count||actual.Consists.Sum(c=>c.Vehicles.Count)!=actual.Members.Count)throw new InvalidDataException("The active and retained native vehicle cohorts do not cover the complete source fleet.");''')

edit("NativeEditorHydrationContract93.cs", '''        if(trainConstruction is not null)
        {
            if(actual.SourceSha256!=constructedSourceHash)''',
    '''        if (!routeOnly98 && actual.UnavailableOriginalConsists98.Count != 0)
            throw new InvalidDataException("Authored sessions require the complete installed native fleet.");
        var sourceVehicles = actual.SourceVehicles98.ToDictionary(v => (v.Member, v.TrainId, v.Ordinal));
        if(trainConstruction is not null)
        {
            if(actual.SourceSha256!=constructedSourceHash)''')
edit("NativeEditorHydrationContract93.cs", '''            if(actual.Members.Count!=expectedCurrent.Count)throw new InvalidDataException("Constructed native fleet differs from its proven current population.");
            foreach(var member in actual.Members)
            {
                var v=member.Source;''',
    '''            if(sourceVehicles.Count!=expectedCurrent.Count)throw new InvalidDataException("Constructed native fleet differs from its proven current population.");
            foreach(var v in sourceVehicles.Values)
            {''')
edit("NativeEditorHydrationContract93.cs", '''        if(actual.Members.Count!=expected.Count)throw new InvalidDataException("Current model-backed scene omitted authorable native vehicle layers.");
        foreach(var member in actual.Members)
        {
            var v=member.Source;''',
    '''        if(sourceVehicles.Count!=expected.Count)throw new InvalidDataException("Current model-backed scene omitted authorable native vehicle layers.");
        foreach(var v in sourceVehicles.Values)
        {''')

edit("SurveyorEditorSession.NativeTrainUi93.cs", '''            PublishNativeTrainUi93(_nativeTrains93!.CaptureAuthority(),_trainLayers19.Encode(),_profileTrains20.Encode());''',
    '''            PublishNativeTrainUi93(_nativeTrains93!.CaptureAuthority(),_trainLayers19.Encode(),_profileTrains20.Encode());
            _trainVehiclesUi93?.ReportUnavailableOriginalConsists98("surveyor-train-catalogue");''')
edit("SurveyorEditorSession.NativeTrainUi93.cs", '''        var original=_baseline.EncodeFiles();var current=CurrentFiles();current["route/mapfile.trc"]=route;''',
    '''        var original=_baseline.EncodeFiles();
        if (_baseline.RouteOnly98)
            original = new Dictionary<string, byte[]>(original, StringComparer.Ordinal) { ["route/mapfile.trc"] = _originalTrainRoute93 };
        var current=CurrentFiles();current["route/mapfile.trc"]=route;''')
edit("SurveyorEditorSession.NativeTrainUi93.cs", '''    private void NativeTrainEditableUi93(NativeEditorTrainKey93 key)
    {Bank(key.Session);foreach(var car in NativeTrains93.Single(t=>t.Key==key).Vehicles)if((_layers.EffectiveFlags(car.Layer)&6)!=0)throw new InvalidOperationException("The selected native train is on a hidden or locked layer.");}''',
    '''    private bool IsRetainedOriginalConsist98(NativeEditorTrainKey93 key) => !key.Session &&
        _trainVehiclesUi93?.UnavailableOriginalConsists98.Any(row => row.Source.Key.Id == key.Id) == true;

    private void NativeTrainEditableUi93(NativeEditorTrainKey93 key)
    {
        Bank(key.Session);
        if (IsRetainedOriginalConsist98(key))
            throw new InvalidOperationException("Install the original traincars before editing this consist.");
        foreach(var car in NativeTrains93.Single(t=>t.Key==key).Vehicles)
            if((_layers.EffectiveFlags(car.Layer)&6)!=0)throw new InvalidOperationException("The selected native train is on a hidden or locked layer.");
    }''')
edit("SurveyorEditorSession.Trains93.cs", '''            if (train.Key.Session != (layer >= 128) || train.Vehicles.Count == 0 ||''',
    '''            if (train.Key.Session != (layer >= 128) || train.Vehicles.Count == 0 || IsRetainedOriginalConsist98(train.Key) ||''')
edit("SurveyorTrainTools98.cs", '''        var selected = NativeTrains93.Single(t => t.Key == train);
        if ((uint)ordinal >= selected.Vehicles.Count)''',
    '''        if (IsRetainedOriginalConsist98(train))
            throw new InvalidOperationException("Install the original traincars before editing this consist.");
        var selected = NativeTrains93.Single(t => t.Key == train);
        if ((uint)ordinal >= selected.Vehicles.Count)''')

edit("NativeRemainingSourceInput93.cs", '''        Hydration93.RequireNormalFactory93(vehicles);
        var plan=new NativeRemainingScenePlan93''',
    '''        Hydration93.RequireNormalFactory93(vehicles);
        vehicles.ReportUnavailableOriginalConsists98("local-playtest-train-catalogue");
        var plan=new NativeRemainingScenePlan93''')
edit("NativeEditedDomainCheckpoint93.cs", '''    public static NativeEditedDomainCheckpoint93 Capture(NativeRemainingScenePlan93 actual)''',
    '''    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string[]? RetainedOriginalConsists98 { get; init; }

    private static string[] RetainedConsists(NativeRemainingScenePlan93 actual) => actual.Vehicles.UnavailableOriginalConsists98
        .Select(consist => consist.Source.Key + ":" + consist.Source.RecordSha256).Order(StringComparer.Ordinal).ToArray();

    public static NativeEditedDomainCheckpoint93 Capture(NativeRemainingScenePlan93 actual)''')
edit("NativeEditedDomainCheckpoint93.cs", '''        {
#if TRAINZLAB_SURVEYOR_90S1
            FreshDwarfSignals98''',
    '''        {
            RetainedOriginalConsists98 = actual.Vehicles.UnavailableOriginalConsists98.Count == 0 ? null : RetainedConsists(actual),
#if TRAINZLAB_SURVEYOR_90S1
            FreshDwarfSignals98''')
edit("NativeEditedDomainCheckpoint93.cs", '''    public void RequireReconstructed(NativeRemainingScenePlan93 actual)
    {
        if(Schema''',
    '''    public void RequireReconstructed(NativeRemainingScenePlan93 actual)
    {
        if (!(RetainedOriginalConsists98 ?? []).SequenceEqual(RetainedConsists(actual)))
            throw new InvalidDataException("The saved Driver world's admitted and unavailable original consists differ from the current installation.");
        if(Schema''')

edit("TrainzLabWindow.SurveyorEditor90.cs", '''            _shellMessage=intake.UnsupportedResources.Count==0?"":intake.UnsupportedResources.Count+" advanced scenery resources remain read-only; existing placements are retained.";''',
    '''            _shellMessage=editor.SurveyorTrainProjection98?.UnavailableOriginalConsists98.Count > 0
                ? "Original consists with unavailable traincars are retained. See the Debug Log for exact KUIDs."
                : intake.UnsupportedResources.Count==0?"":intake.UnsupportedResources.Count+" advanced scenery resources remain read-only; existing placements are retained.";''')
