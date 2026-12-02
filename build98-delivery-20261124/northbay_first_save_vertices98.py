"""Write and verify exact modern Northbay session point banks without rewriting DAT4."""

add("NorthbayFirstSaveVertices98.cs")

edit("NorthbayFirstSaveState98.cs", '''    internal IReadOnlyDictionary<uint, NorthbayFirstSavePoint98> Points { get; }''', '''    internal IReadOnlyDictionary<uint, NorthbayFirstSavePoint98> Points { get; }
    internal NorthbayFirstSaveVertices98 Vertices { get; }''')
edit("NorthbayFirstSaveState98.cs", '''        NorthbayFirstSaveLibrary98[] libraries, NorthbayFirstSaveCommand98[] commands, NorthbayFirstSaveSetup98 setup)''', '''        NorthbayFirstSaveLibrary98[] libraries, NorthbayFirstSaveCommand98[] commands, NorthbayFirstSaveSetup98 setup,
        NorthbayFirstSaveVertices98 vertices)''')
edit("NorthbayFirstSaveState98.cs", '''        Setup = setup;''', '''        Setup = setup;
        Vertices = vertices;''')
edit("NorthbayFirstSaveState98.cs", '''        return new(actors, points, rules, libraries, commands, setup);''', '''        var vertices = NorthbayFirstSaveVertices98.Read(profile, source.GetProperty("vertexState"), points);
        return new(actors, points, rules, libraries, commands, setup, vertices);''')

edit("NorthbayFirstSaveEditor98.cs", '''            string ledgerPath = Path.Combine(map, Ledger);
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(map, "native-source", "route", "mapfile.obs"),
                8 * 1024 * 1024, OriginalObs);
            var raw = PartitionedNativeProfileImports98.OpenInstalled(stateRoot, NorthbayFirstSaveState98.CaptureSha,
                NorthbayFirstSaveState98.Route, NorthbayFirstSaveState98.Identity);
            var source = NorthbayFirstSaveState98.Read(raw,
                PreparedLocalVehicleStore98.Read(ledgerPath, 1024 * 1024, NorthbayFirstSaveState98.StateSha));''', '''            string ledgerPath = Path.Combine(map, Ledger);
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(map, "native-source", "route", "mapfile.obs"),
                8 * 1024 * 1024, OriginalObs);
            var source = ReadSource(stateRoot, ledgerPath);''')
edit("NorthbayFirstSaveEditor98.cs", '''        internal static string RuleTitle(string kuid)''', '''        internal static NorthbayFirstSaveState98 ReadSource(string stateRoot, string ledgerPath)
        {
            var raw = PartitionedNativeProfileImports98.OpenInstalled(stateRoot, NorthbayFirstSaveState98.CaptureSha,
                NorthbayFirstSaveState98.Route, NorthbayFirstSaveState98.Identity);
            return NorthbayFirstSaveState98.Read(raw,
                PreparedLocalVehicleStore98.Read(ledgerPath, 1024 * 1024, NorthbayFirstSaveState98.StateSha));
        }

        internal static string RuleTitle(string kuid)''')
edit("NorthbayFirstSaveEditor98.cs", '''            if (!Matches(saved) || saved.RuleGraph is not null || saved.TrainAuthoring93 is not null ||
                saved.ProfileJunctions98 is { Length: > 0 })''', '''            if (!Matches(saved) || saved.RuleGraph is not null || saved.TrainAuthoring93 is not null)''')
edit("NorthbayFirstSaveEditor98.cs", '''            SurveyorAuthoring93.ValidateSourceRules(saved, original);''', '''            source.Vertices.Validate(saved.ProfileJunctions98 ?? []);
            SurveyorAuthoring93.ValidateSourceRules(saved, original);''')

edit("SurveyorProfileJunctions98.cs", '''            if (_actualScene18.Assets.NorthbayFirstSave98 is not null) return false;''', '''            if (_actualScene18.Assets.NorthbayFirstSave98 is { } firstSave)
                return !key.Session && !AllowsRouteEditing && AllowsSessionEditing &&
                    firstSave.Points.ContainsKey(key.Id) && _route.HasDirectStockJunctionIdentity98(key.Id);''')
edit("SurveyorProfileJunctions98.cs", '''            if (next==current) return false;
            Authoring93.SetProfileJunction98''', '''            if (next==current) return false;
            if (_actualScene18.Assets.NorthbayFirstSave98 is { } firstSave && next != original)
                firstSave.Vertices.Validate([new(key.Id, knot, next)]);
            Authoring93.SetProfileJunction98''')
edit("SurveyorProfileJunctions98.cs", '''            => NativeProfileJunctions98.RequireAndStrip(_originalTrainProfile93,profile,_openedProfileJunctions98);

        private byte[] WriteProfileJunctions98(byte[] profile)
            => NativeProfileJunctions98.Apply(profile,Authoring93.ProfileJunctions98);''', '''            => _actualScene18.Assets.NorthbayFirstSave98 is not null ? profile :
                NativeProfileJunctions98.RequireAndStrip(_originalTrainProfile93,profile,_openedProfileJunctions98);

        private byte[] WriteProfileJunctions98(byte[] profile)
            => NorthbayFirstSaveEditor98.ExactDat(profile) ? profile :
                NativeProfileJunctions98.Apply(profile,Authoring93.ProfileJunctions98);''')

edit("SurveyorSaveSession.cs", '''bool OptionalNewBookmark98=false''', '''bool OptionalEmpty98=false''')
edit("SurveyorSaveSession.cs", '''revision,encode,OptionalNewBookmark98:true)))''', '''revision,encode,OptionalEmpty98:true)))''')
edit("SurveyorSaveSession.cs", '''        if(p.OptionalNewBookmark98 && bytes.Length==0)return null;''', '''        if(p.OptionalEmpty98 && bytes.Length==0)return null;''')
edit("SurveyorSaveSession.cs", '''    private static SurveyorSaveFileEdit? Capture(Participant p)''', '''    internal void RegisterNorthbayVertex98(string file, byte[]? original, Func<long> revision, Func<byte[]> encode)
    {
        Owner();
        if (_baseline.RouteId.ToString() != NorthbayFirstSaveState98.Route ||
            _baseline.SessionId.ToString() != NorthbayFirstSaveState98.Identity || !NorthbayFirstSaveVertices98.IsMember(file))
            throw new InvalidDataException("Northbay VTX2 save participant has a different native source.");
        const string owner = NorthbayFirstSaveVertices98.Owner;
        if (original is not null)
            RegisterExact22(file, owner, original, revision, encode);
        else if (!_participants.TryAdd(file, new(file, owner, SurveyorSaveBytes.Hash(Array.Empty<byte>()),
            revision, encode, OptionalEmpty98: true)))
            throw new InvalidOperationException("Northbay VTX2 save participant is already installed.");
    }

    private static SurveyorSaveFileEdit? Capture(Participant p)''')

edit("SurveyorEditorSession.cs", '''            if (actualScene.Assets.NorthbayFirstSave98 is { } firstSave)
            {
                var originalObs''', '''            if (actualScene.Assets.NorthbayFirstSave98 is { } firstSave)
            {
                firstSave.Vertices.RequireReadback(incoming22, _openedProfileJunctions98);
                var originalObs''')
edit("SurveyorEditorSession.cs", '''            else if(_canCreateBookmarkBank98)
                _save.RegisterNewBookmark98(()=>_bookmarkRevision98,BookmarkFileBytes98);
            _save.RegisterCurrentNativeTrainOwners93''', '''            else if(_canCreateBookmarkBank98)
                _save.RegisterNewBookmark98(()=>_bookmarkRevision98,BookmarkFileBytes98);
            if (actualScene.Assets.NorthbayFirstSave98 is { } vertexSource)
                foreach (string file in vertexSource.Vertices.Files)
                {
                    incoming22.TryGetValue(file, out var original);
                    _save.RegisterNorthbayVertex98(file, original, () => Authoring93.Revision,
                        () => vertexSource.Vertices.Encode(file, Authoring93.ProfileJunctions98, original is not null));
                }
            _save.RegisterCurrentNativeTrainOwners93''')
edit("SurveyorEditorSession.cs", '''        if (!_baseline.RouteOnly98) files["session/profile.dat"]=WriteProfileJunctions98(_profileTrains20.Encode());
        return files;''', '''        if (!_baseline.RouteOnly98) files["session/profile.dat"]=WriteProfileJunctions98(_profileTrains20.Encode());
        if (_actualScene18.Assets.NorthbayFirstSave98 is { } northbay)
            foreach (string file in northbay.Vertices.Files)
            {
                byte[] data = northbay.Vertices.Encode(file, Authoring93.ProfileJunctions98, files.ContainsKey(file));
                if (data.Length != 0) files[file] = data;
            }
        return files;''')
edit("SurveyorEditorSession.cs", '''        // No unowned file can disappear/change while preparing a scenery save.''', '''        if (_actualScene18.Assets.NorthbayFirstSave98 is not null)
            foreach (var pair in current.Where(pair => NorthbayFirstSaveVertices98.IsMember(pair.Key)))
            {
                const string owner = NorthbayFirstSaveVertices98.Owner;
                baseline.TryGetValue(pair.Key, out var originalVertex);
                string before = SurveyorSaveBytes.Hash(originalVertex ?? Array.Empty<byte>());
                string after = SurveyorSaveBytes.Hash(pair.Value);
                contributions.Add(new(pair.Key, owner, before, Authoring93.Revision, pair.Value));
                if (before != after) changes.Add(new(pair.Key, owner, before, after, true));
            }
        // No unowned file can disappear/change while preparing a scenery save.''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs", '''            if (sessionScope == false || !NorthbayFirstSaveEditor98.Matches(authoring93) ||
                authoring93!.TrainAuthoring93 is not null || authoring93.ProfileJunctions98 is { Length: > 0 })''', '''            if (sessionScope == false || !NorthbayFirstSaveEditor98.Matches(authoring93) ||
                authoring93!.TrainAuthoring93 is not null)''')
edit("TrainzLabWindow.SurveyorSavedContext22.cs", '''                throw new InvalidDataException("The original Northbay first save belongs to its exact session editor.");
        }
        var profilePoints98=authoring93?.ProfileJunctions98;''', '''                throw new InvalidDataException("The original Northbay first save belongs to its exact session editor.");
            var northbay = NorthbayFirstSaveEditor98.ReadSource(UserSessionSourceCoordinator93.StateRoot(_options.StateDir),
                Path.Combine(original.SceneAssetsRoot, "maps", session.RouteId, NorthbayFirstSaveEditor98.Ledger));
            northbay.Vertices.RequireReadback(files, authoring93!.ProfileJunctions98);
        }
        else if (files.Keys.Any(NorthbayFirstSaveVertices98.IsMember))
            throw new InvalidDataException("Northbay VTX2 banks belong to its exact original first-save editor.");
        var profilePoints98=authoring93?.ProfileJunctions98;''')
edit("TrainzLabWindow.SurveyorSavedContext22.cs", '''            sourceTrains.ValidateSave(sourceProfile,NativeProfileJunctions98.RequireAndStrip(sourceProfile,desiredProfile,profilePoints98));''', '''            sourceTrains.ValidateSave(sourceProfile, northbayFirstSave98 ? desiredProfile :
                NativeProfileJunctions98.RequireAndStrip(sourceProfile,desiredProfile,profilePoints98));''')
