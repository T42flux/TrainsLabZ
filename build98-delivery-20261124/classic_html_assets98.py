"""Admit local Classic HTML assets and mount them in the session resource readers."""

add("ClassicHtmlAssets98.cs")

edit("ClassicSourceConsists98.cs", r'''        @"^kuid(2?)[ ]+([-_]?[0-9]+)[ ]+([0-9]+)(?:[ ]+([0-9]+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);''',
     r'''        @"^kuid(2?)[ ]+([-_]?[0-9]+)[ ]+([0-9]+)(?:[ ]+([0-9]+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex LooseFolderIdentity = new(
        @"^kuid(2)?[ ]+([-_]?[0-9]+)[ ]+([0-9]+)(?(1)[ ]+([0-9]+))(?:[ ]+.+)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);''')
edit("ClassicSourceConsists98.cs", '''        if (parts.Length > 1 && IsKuidLeaf(parts[^2]))
            RequireIdentity(FolderIdentity.Match(parts[^2]), key);
        if (parts.Length > 2 && IsBucket(parts[^3]) &&''',
     '''        bool bucket = parts.Length > 2 && IsBucket(parts[^3]);
        if (parts.Length > 1 && IsKuidLeaf(parts[^2]))
            RequireIdentity((bucket ? FolderIdentity : LooseFolderIdentity).Match(parts[^2]), key);
        if (bucket &&''')
edit("ClassicSourceConsists98.cs", '''        var match = FolderIdentity.Match(leaf);''',
     '''        var match = (folder.Contains('/') ? FolderIdentity : LooseFolderIdentity).Match(leaf);''')

edit("ClassicSourceImports98.cs", '''                RawVehicle.IsKind(kind) ? kind :''', '''                kind == ClassicSourceGroundTextures98.HtmlAsset.Kind || RawVehicle.IsKind(kind) ? kind :''')
edit("ClassicSourceImports98.cs", '''            "groundtexture" => ClassicSourceGroundTextures98.ValidateOwnerMetadata(configName, config, expected),''',
     '''            "groundtexture" => ClassicSourceGroundTextures98.ValidateOwnerMetadata(configName, config, expected),
            ClassicSourceGroundTextures98.HtmlAsset.Kind => ClassicSourceGroundTextures98.HtmlAsset.ReadOwner(configName, config, expected).Key,''')
edit("ClassicSourceImports98.cs", '''            "groundtexture" => ClassicSourceGroundTextures98.ConvertOwner(files, key, downloadStationId, cancellation),''',
     '''            "groundtexture" => ClassicSourceGroundTextures98.ConvertOwner(files, key, downloadStationId, cancellation),
            ClassicSourceGroundTextures98.HtmlAsset.Kind => ClassicSourceGroundTextures98.HtmlAsset.Prepare(files, key, downloadStationId, cancellation),''')

edit("ClassicSourceGroundTextureInput98.cs", '''                if (tag is "}" or "{" || cursor == tokens.Count || tokens[cursor].Value == "}")
                    throw new InvalidDataException("Unbalanced or incomplete Classic config field: " + tag);
                string name = Unquote(tag).ToLowerInvariant();''',
     '''                if (tag is "}" or "{") throw new InvalidDataException("Unbalanced Classic config field: " + tag);
                string name = Unquote(tag).ToLowerInvariant();
                if (depth == 0 && name is ("author" or "contact-email" or "contact-website" or "description" or "license" or "organisation"))
                {
                    var field = tokens[cursor - 1];
                    bool missing = cursor == tokens.Count || tokens[cursor].Value == "}" ||
                        text.AsSpan(field.Index + field.Length, tokens[cursor].Index - field.Index - field.Length).IndexOfAny('\\r', '\\n') >= 0 &&
                        Regex.IsMatch(tokens[cursor].Value, @"^[a-zA-Z][a-zA-Z0-9_-]*$", RegexOptions.CultureInvariant);
                    if (missing)
                    {
                        if (!result.TryAdd(name, "")) throw new InvalidDataException("Repeated Classic config field: " + name);
                        continue;
                    }
                }
                if (cursor == tokens.Count || tokens[cursor].Value == "}")
                    throw new InvalidDataException("Incomplete Classic config field: " + tag);''')

edit("LocalKuidPackages98.cs", '''                var payload = Path.Combine(converted, "asset.json");''',
     '''                if (row.Kind == ClassicSourceGroundTextures98.HtmlAsset.Kind)
                {
                    _ = ClassicSourceGroundTextures98.HtmlAsset.ReadInstalled(PortablePath98(scratch, row.Original),
                        converted, row.Key, row.IndexRow["name"]!.GetValue<string>(), row.Dependencies.Select(key => key.ToString()));
                    continue;
                }
                var payload = Path.Combine(converted, "asset.json");''')
edit("LocalKuidPackages98.cs", '''                kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "traincar" or "consist" or "stockdonor") ||''',
     '''                kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "traincar" or "consist" or "stockdonor" or
                    ClassicSourceGroundTextures98.HtmlAsset.Kind) ||''')
edit("LocalKuidPackages98.cs", '''                !consist && asset.Kind != "groundtexture" && !exactNames.Contains(asset.Converted + "/meshes.bin") ||''',
     '''                !consist && asset.Kind is not ("groundtexture" or ClassicSourceGroundTextures98.HtmlAsset.Kind) &&
                    !exactNames.Contains(asset.Converted + "/meshes.bin") ||''')
edit("LocalKuidAddons98.cs", '''                    if (kind == "traincar") continue;''',
     '''                    if (kind is "traincar" or ClassicSourceGroundTextures98.HtmlAsset.Kind) continue;''')
edit("ImportedContentInventory98.cs", '''                if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "consist")) return;''',
     '''                if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "consist" or
                    ClassicSourceGroundTextures98.HtmlAsset.Kind)) return;''')
edit("ImportedContentInventory98.cs", '''                using var asset = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), 4 * 1024 * 1024));''',
     '''                if (kind == ClassicSourceGroundTextures98.HtmlAsset.Kind)
                {
                    var html = ClassicSourceGroundTextures98.HtmlAsset.ReadInstalled(original, converted, key,
                        Text(entry, "name"), refs.Keys.Select(reference => reference.ToString()));
                    items.Add(key, new(key, html.Source.Name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        Thumbnail(original, null, html.Source.Thumbnails), null, refs) { InstalledUtc = File.GetCreationTimeUtc(converted) });
                    return;
                }
                using var asset = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), 4 * 1024 * 1024));''')

edit("TrainzLabWindow.SurveyorSetHtmlPages98.cs", '''        return catalog.RootElement.EnumerateArray().Select(asset => new SurveyorHtmlAsset98(''',
     '''        var installed = TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ReadCatalogue(_options.StateDir);
        var stock = catalog.RootElement.EnumerateArray().Select(asset => new SurveyorHtmlAsset98(''')
edit("TrainzLabWindow.SurveyorSetHtmlPages98.cs", '''            asset.TryGetProperty("orderedPages", out var pages) ? pages.EnumerateArray().Select(item => item.GetString()!).ToArray() : [])).ToArray();''',
     '''            asset.TryGetProperty("orderedPages", out var pages) ? pages.EnumerateArray().Select(item => item.GetString()!).ToArray() : [])).ToArray();
        var local = installed.Values.OrderBy(row => row.Source.Key.User).ThenBy(row => row.Source.Key.Content)
            .ThenBy(row => row.Source.Key.Version).Select(row => new SurveyorHtmlAsset98(row.Source.Name,
                new JsonObject { ["kuid"] = row.Identity, ["version"] = (int)row.Source.Key.Version }, row.OrderedPages()));
        return stock.Concat(local)
            .DistinctBy(row => (row.Identity["kuid"]!.GetValue<string>(), row.Identity["version"]!.GetValue<int>())).ToArray();''')

edit("TrainzLabWindow.cs", '''        _gslHost.NativeWorldService=ApplyNativeWorldService;''',
     '''        _gslHost.ClassicHtmlStateDirectory98 = _options.StateDir;
        _gslHost.NativeWorldService=ApplyNativeWorldService;''')
edit("TrainzLabWindow.LegacyDetachedLoad86.cs", '''            host.NativeWorldService=ApplyNativeWorldService;''',
     '''            host.ClassicHtmlStateDirectory98 = _options.StateDir;
            host.NativeWorldService=ApplyNativeWorldService;''')
edit("GslHost.DirectSessionBrowser83.cs", '''    private const string GeneralSessionHtmlAsset98="447264:1200";''',
     '''    private const string GeneralSessionHtmlAsset98="447264:1200";
    internal string? ClassicHtmlStateDirectory98 { get; set; }
    private IReadOnlyDictionary<TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid,
        TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.Installed>? directClassicHtmlAssets98;

    private TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.Installed? FindDirectClassicHtml98(string asset)
    {
        if (asset is "447264:100100" || directBrowserExtraAssets83.ContainsKey(asset)) return null;
        directClassicHtmlAssets98 ??= TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ReadCatalogue(ClassicHtmlStateDirectory98);
        return TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.Select(directClassicHtmlAssets98.Values, asset);
    }

    private string DirectBrowserHtmlAsset98(JsonElement value, string key, string fallback="")
    {
        if (DirectBrowserFind83(value, key) is not { } field) return fallback;
        string identity = CompiledSessionProperties83.Scalar(field);
        return identity is "447264:100100" || directBrowserExtraAssets83.ContainsKey(identity) ? identity :
            TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.RuleIdentity(field, identity);
    }

    private Dictionary<string,string> DirectBrowserImagesForPage98(string asset, string file) =>
        FindDirectClassicHtml98(asset) is { } local ? local.Images(file) :
        directBrowserAssetImages83.GetValueOrDefault(asset,directBrowserImages83);''')
edit("GslHost.DirectSessionBrowser83.cs", '''        if(asset=="447264:100100"&&directBrowserStrings83.TryGetValue(key,out var text))return text;''',
     '''        if(asset=="447264:100100"&&directBrowserStrings83.TryGetValue(key,out var text))return text;
        if(FindDirectClassicHtml98(asset) is { } local && local.Source.Strings.TryGetValue(key, out var localText)) return localText;''')
edit("GslHost.DirectSessionBrowser83.cs", '''        else if(directBrowserExtraAssets83.TryGetValue(asset,out var row))
        {
            if(row.GetProperty("config").TryGetProperty("string-table",out var strings)&&strings.TryGetProperty(key,out var value))''',
     '''        else if(FindDirectClassicHtml98(asset) is { } local) local.Source.Strings.TryGetValue(key,out translated);
        else if(directBrowserExtraAssets83.TryGetValue(asset,out var row))
        {
            if(row.GetProperty("config").TryGetProperty("string-table",out var strings)&&strings.TryGetProperty(key,out var value))''')
edit("GslHost.DirectSessionBrowser83.cs", '''        if(Path.GetFileName(file)!=file||source is null)''',
     '''        if(FindDirectClassicHtml98(asset) is { } local)
            source = local.Page(file);
        else if(Path.GetFileName(file)!=file)
            source = null;
        if(source is null)''')
edit("GslHost.DirectSessionBrowser83.cs", '''asset,file,html,directBrowserAssetImages83.GetValueOrDefault(asset,directBrowserImages83),owner)});''',
     '''asset,file,html,DirectBrowserImagesForPage98(asset,file),owner)});''')
edit("GslHost.DirectSessionBrowser83.cs", '''        ChangeDirectBrowser83(id,v=>v with{Asset=asset,Images=directBrowserAssetImages83.GetValueOrDefault(asset,directBrowserImages83),''',
     '''        ChangeDirectBrowser83(id,v=>v with{Asset=asset,Images=DirectBrowserImagesForPage98(asset,file),''')
edit("GslHost.DirectSessionBrowser83.cs", '''ordered.Select(x=>DirectBrowserText83(x.Value,"htmlpagelistitem.htmlasset","447264:100100"))''',
     '''ordered.Select(x=>DirectBrowserHtmlAsset98(x.Value,"htmlpagelistitem.htmlasset","447264:100100"))''')
edit("GslHost.DirectSessionBrowser83.cs", '''        string asset=DirectBrowserText83(item,"htmlmessageassetitem.htmlasset",DirectBrowserText83(item,"htmlpagelistitem.htmlasset","447264:100100"));''',
     '''        string asset=DirectBrowserHtmlAsset98(item,"htmlmessageassetitem.htmlasset",DirectBrowserHtmlAsset98(item,"htmlpagelistitem.htmlasset","447264:100100"));''')
edit("GslHost.DirectSessionBrowser83.cs", '''        string asset=DirectBrowserText83(item,"htmlpagelistitem.htmlasset"),token=DirectBrowserText83(item,"htmlpagelistitem.pagename");''',
     '''        string asset=DirectBrowserHtmlAsset98(item,"htmlpagelistitem.htmlasset"),token=DirectBrowserText83(item,"htmlpagelistitem.pagename");''')
edit("GslHost.DirectSessionBrowser83.cs", '''                asset=CompiledSessionProperties83.Text(p,"html-page-asset");page=CompiledSessionProperties83.Text(p,"html-page-name","index")+".html";''',
     '''                asset=DirectBrowserHtmlAsset98(p,"html-page-asset");page=CompiledSessionProperties83.Text(p,"html-page-name","index")+".html";''')
edit("GslHost.DirectSessionBrowser83.cs", '''                string textAsset=CompiledSessionProperties83.Text(p,"html-text-asset");''',
     '''                string textAsset=DirectBrowserHtmlAsset98(p,"html-text-asset");''')
edit("GslHost.DirectTimedBrowser83.cs", '''        string asset=CompiledSessionProperties83.Text(p,"html-kuid");''',
     '''        string asset=DirectBrowserHtmlAsset98(p,"html-kuid");''')
edit("LegacyHtmlRule98.cs", '''        string source = LegacyHtmlRule98.AssetKey(request.Properties,video);
        if (source.Length == 0 || !LegacyHtmlRule98.Sources.Any(asset => asset.Key == source))''',
     '''        string source = DirectBrowserHtmlAsset98(request.Properties, video ? LegacyHtmlRule98.VideoHtmlAsset : LegacyHtmlRule98.HtmlAsset);
        if (source.Length == 0 || !LegacyHtmlRule98.Sources.Any(asset => asset.Key == source) && FindDirectClassicHtml98(source) is null)''')
edit("LegacyHtmlRule98.cs", '''    private static void ValidateLegacyHtmlView98(SourceSessionBrowser83 view, string? checkpoint)''',
     '''    private void ValidateLegacyHtmlView98(SourceSessionBrowser83 view, string? checkpoint)''')
edit("LegacyHtmlRule98.cs", '''            !LegacyHtmlRule98.Sources.Any(asset => asset.Key == view.Asset) ||''',
     '''            !LegacyHtmlRule98.Sources.Any(asset => asset.Key == view.Asset) && FindDirectClassicHtml98(view.Asset) is null ||''')
edit("LegacyHtmlRule98.cs", '''        int selected = Array.FindIndex(LegacyHtmlRule98.Sources, item => item.Key == LegacyHtmlRule98.AssetKey(rule.Instance,video));''',
     '''        var sources = ReadSurveyorRuleHtmlAssets98();
        int selected = Array.FindIndex(sources, item => JsonNode.DeepEquals(item.Identity, original[assetField]));''')
edit("LegacyHtmlRule98.cs", '''                var asset = LegacyHtmlRule98.Sources[selected];
                var values = (JsonObject)original.DeepClone();
                values[assetField] = DriverCommandRules98.WriteKuid(asset.Key, asset.Version);''',
     '''                var values = (JsonObject)original.DeepClone();
                values[assetField] = sources[selected].Identity.DeepClone();''')
edit("LegacyHtmlRule98.cs", '''            string asset = selected >= 0 ? LegacyHtmlRule98.Sources[selected].Name : "click to select";
            page.Commands["asset"] = () =>
                choose("HTML asset", LegacyHtmlRule98.Sources.Select(row => row.Name).ToArray(),''',
     '''            string asset = selected >= 0 ? sources[selected].Name : "click to select";
            page.Commands["asset"] = () =>
                choose("HTML asset", sources.Select(row => row.Name).ToArray(),''')
edit("SurveyorLegacyHtml98.cs", '''            if (asset.AsObject().Count != 2 ||
                !LegacyHtmlRule98.Sources.Any(row => row.Key == asset["kuid"]!.GetValue<string>() &&
                    row.Version == asset["version"]!.GetValue<int>()) ||
                after[pageField] is null)''',
     '''            ValidateOptionalHtmlAsset98(before, after, assetField);
            if (after[pageField] is null)''')
edit("TrainzLabWindow.SessionBrowser83.cs", '''                            string path=SessionHtmlImageCatalog89.InstalledPath(Path.Combine(_options.AssetsDir,"local"),page.Images,key);''',
     '''                            string path=file.StartsWith(TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ImagePrefix,StringComparison.Ordinal)
                                ? TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ImagePath(_options.StateDir, file)
                                : SessionHtmlImageCatalog89.InstalledPath(Path.Combine(_options.AssetsDir,"local"),page.Images,key);''')

edit("PlayWaveRule98.cs", '''        var wave = PlayWaveRule98.Resolve(properties, _playWaveAssets98.Value);''',
     '''        string identity = CompiledSessionProperties83.Text(properties, PlayWaveRule98.Asset);
        var selectedProperty = CompiledSessionProperties83.Find(properties, PlayWaveRule98.Asset);
        string selected = selectedProperty is { } field
            ? TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.RuleIdentity(field, identity) : identity;
        var wave = PlayWaveRule98.Resolve(properties, _playWaveAssets98.Value);
        if (!_playWaveAssets98.Value.TryGetProperty(identity, out _))
        {
            var installed = TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ReadCatalogue(_options.StateDir);
            var local = TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.Select(installed.Values, selected);
            if (local is not null)
            {
                string name = PlayWaveRule98.WaveName(CompiledSessionProperties83.Text(properties, PlayWaveRule98.Wave));
                string? file = local.Find(name + ".wav", TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.IsWave) ??
                    local.Find(name, TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.IsWave);
                if (file is not null && _worldRawSounds is { } localSound)
                    localSound.PlayClassicHtml98(local, file);
                return new(true, WaitSeconds: CompiledSessionProperties83.Flag(properties, PlayWaveRule98.Sleep, true) ? 0 : 2);
            }
        }''')
edit("WorldRawSoundSystem.cs", '''    internal void IncludeGarrattCab98(GarrattCabNamedSound98 sound)''',
     '''    internal void PlayClassicHtml98(ClassicSourceGroundTextures98.HtmlAsset.Installed asset, string file)
    {
        string identity = asset.Source.Key.ToString();
        string name = Filename(file);
        if (!_samples.ContainsKey((identity, name)))
        {
            byte[] bytes = asset.Read(file, ClassicSourceImports98.MaximumMemberBytes);
            string sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
            _samples.Add((identity, name), new("world-raw:" + identity + ":" + name, name, sha256, sha256, bytes, ClassicHtml: true));
        }
        Play(new(identity, name, 0x447a0000, 0x3f800000, 0x447a0000, null, null, 0));
    }

    internal void IncludeGarrattCab98(GarrattCabNamedSound98 sound)''')
edit("WorldRawSoundSystem.cs", '''        byte[]? Prepared=null,string? RequiredAttachment=null);''',
     '''        byte[]? Prepared=null,string? RequiredAttachment=null,bool ClassicHtml=false);''')
edit("WorldRawSoundSystem.cs", '''            ? _audio.RegisterPreparedWorldSample98(sample.Id,bytes,sample.PlaybackSha256)''',
     '''            ? _audio.RegisterPreparedWorldSample98(sample.Id,bytes,sample.PlaybackSha256,sample.ClassicHtml)''')
edit("GarrattCabNamedSound98.cs", '''    internal bool RegisterPreparedWorldSample98(string id, byte[] bytes, string sha)''',
     '''    internal bool RegisterPreparedWorldSample98(string id, byte[] bytes, string sha, bool classicHtml = false)''')
edit("GarrattCabNamedSound98.cs", '''        if (PreparedLocalVehicleStore98.Hash(bytes) != sha || !IsPreparedWorldPcm98(bytes) || _files.ContainsKey(id))''',
     '''        bool validPcm = classicHtml ? DecodeWav(bytes) is not null : IsPreparedWorldPcm98(bytes);
        if (PreparedLocalVehicleStore98.Hash(bytes) != sha || !validPcm || _files.ContainsKey(id))''')
