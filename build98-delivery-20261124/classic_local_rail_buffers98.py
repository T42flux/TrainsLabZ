"""Admit no-lamp authored MOSignal buffers through the shared native movement owner."""

edit("ClassicSourceTrackside98.cs", '''        internal sealed record Owner(float Offset, float? Speed, Signal? Signal);''', '''        internal sealed record Owner(float Offset, float? Speed, float? BufferSpeed, Signal? Signal);''')

edit("ClassicSourceTrackside98.cs", '''            bool hasSpeed = isSpeedboard || kind == "scenery" && config.ContainsKey("speedlimit");''', '''            bool hasSpeed = isSpeedboard || kind == "scenery" && config.ContainsKey("speedlimit");
            bool buffer = isSignal && config.ContainsKey("buffer-speed");''')

edit("ClassicSourceTrackside98.cs", '''                    hasSpeed && field == "speedlimit" ||''', '''                    hasSpeed && field == "speedlimit" || buffer && field == "buffer-speed" ||''')

edit("ClassicSourceTrackside98.cs", '''            return new(offset, speed, isSignal ? ReadSignal(config, binary) : null);''', '''            float? bufferSpeed = null;
            if (buffer)
            {
                bufferSpeed = Number(config["buffer-speed"], "buffer-speed");
                if (bufferSpeed <= 0)
                    throw new InvalidDataException("A Classic rail buffer needs a positive authored buffer-speed in metres per second.");
                if (config.ContainsKey("lights") || config.ContainsKey("signals"))
                    throw new InvalidDataException("A Classic buffer with authored signal lamps needs its own combined runtime support.");
            }
            return new(offset, speed, bufferSpeed, isSignal ? ReadSignal(config, binary, buffer) : null);''')

edit("ClassicSourceTrackside98.cs", '''            if (owner.Speed is { } speed) result.Add("speedMps", speed);''', '''            if (owner.Speed is { } speed) result.Add("speedMps", speed);
            if (owner.BufferSpeed is { } buffer) result.Add("bufferSpeedMps", buffer);''')

edit("ClassicSourceTrackside98.cs", '''            foreach (var point in attachments ?? throw new InvalidDataException("A Classic signal needs authored lamp attachments."))''', '''            foreach (var point in attachments ?? [])''')

edit("ClassicSourceTrackside98.cs", '''        private static Signal ReadSignal(Dictionary<string, object> config, byte[]? binary)
        {
            if (config.GetValueOrDefault("lights")''', '''        private static Signal ReadSignal(Dictionary<string, object> config, byte[]? binary, bool buffer)
        {
            var options = ReadSignalOptions(config);
            if (buffer) return new([], new(StringComparer.Ordinal), options);
            if (config.GetValueOrDefault("lights")''')

edit("ClassicSourceTrackside98.cs", '''            var options = new Dictionary<string, float>(StringComparer.Ordinal);''', '''            return new(declarations, aspects, options);
        }

        private static Dictionary<string, float> ReadSignalOptions(Dictionary<string, object> config)
        {
            var options = new Dictionary<string, float>(StringComparer.Ordinal);''')

edit("ClassicSourceTrackside98.cs", '''            return new(declarations, aspects, options);
        }

        private static Dictionary<string, int[]> BinaryMasks''', '''            return options;
        }

        private static Dictionary<string, int[]> BinaryMasks''')

edit("ClassicStaticScenery98.cs", '''            List<ClassicStaticIm98.Attachment>? lamps = owner.Trackside?.Signal is null ? null : [];''', '''            List<ClassicStaticIm98.Attachment>? lamps = owner.Trackside?.Signal is { Lamps.Length: > 0 } ? [] : null;''')

edit("LocalKuidAddons98.cs", '''        if (kind == "trackside" && row.GetProperty("trackside").TryGetProperty("signal", out var definition))
        {
            localSignal = ReadLocalTrackSignal98(definition, root);''', '''        if (kind == "trackside" && row.GetProperty("trackside") is var trackside &&
            trackside.TryGetProperty("signal", out var definition))
        {
            localSignal = ReadLocalTrackSignal98(definition, root, trackside.TryGetProperty("bufferSpeedMps", out _));''')

edit("LocalTrackSignal98.cs", '''    private static LocalTrackSignal98 ReadLocalTrackSignal98(JsonElement row, string root)''', '''    private static LocalTrackSignal98 ReadLocalTrackSignal98(JsonElement row, string root, bool buffer)''')

edit("LocalTrackSignal98.cs", '''        if (points.GetArrayLength() is < 1 or > 64)
            throw new InvalidDataException("A local signal needs 1–64 authored lights.");''', '''        if (buffer)
        {
            if (points.GetArrayLength() != 0 || states.EnumerateObject().Any())
                throw new InvalidDataException("A local rail buffer has its original default unlit Signal.");
        }
        else if (points.GetArrayLength() is < 1 or > 64)
            throw new InvalidDataException("A local signal needs 1–64 authored lights.");''')

edit("LocalTrackSignal98.cs", '''        if (aspects.Count == 0)
            throw new InvalidDataException("A local signal needs an authored aspect.");

        var config = new JsonObject { ["signals"] = signals };''', '''        if (!buffer && aspects.Count == 0)
            throw new InvalidDataException("A local signal needs an authored aspect.");

        var config = new JsonObject();
        if (!buffer) config.Add("signals", signals);''')

edit("LocalTrackside98.cs", '''        var declaredFiles = row.GetProperty("meshFiles");''', '''        float? bufferSpeed = null;
        if (row.TryGetProperty("bufferSpeedMps", out var authoredBuffer))
        {
            float threshold = authoredBuffer.GetSingle();
            if (!float.IsFinite(threshold) || threshold <= 0 || signal is null || row.TryGetProperty("speedMps", out _))
                throw new InvalidDataException("A local rail buffer needs its own positive authored threshold and default Signal.");
            bufferSpeed = threshold;
        }
        var declaredFiles = row.GetProperty("meshFiles");''')

edit("LocalTrackside98.cs", '''            if (signal is not null && Path.GetFileName(file).StartsWith("rail_end", StringComparison.OrdinalIgnoreCase))''', '''            if (signal is not null && bufferSpeed is null && Path.GetFileName(file).StartsWith("rail_end", StringComparison.OrdinalIgnoreCase))''')

edit("LocalTrackside98.cs", '''            MeshFiles98 = files, Speedboard98 = speedboard, LocalSignal98 = signal''', '''            MeshFiles98 = files, Speedboard98 = speedboard, LocalSignal98 = signal, BufferSpeed98 = bufferSpeed''')

edit("InstalledSignals98.cs", '''        internal JsonObject? Speedboard98 { get; init; }''', '''        internal JsonObject? Speedboard98 { get; init; }
        internal float? BufferSpeed98 { get; init; }''')

edit("NativeObsSceneProjection93.cs", '''    internal IReadOnlyDictionary<string, IReadOnlyList<string>> InstalledTrackObjectMeshes98 { get; }''', '''    internal IReadOnlyDictionary<string, IReadOnlyList<string>> InstalledTrackObjectMeshes98 { get; }
    internal IReadOnlyDictionary<string, float> InstalledTrackObjectBufferSpeeds98 { get; }''')

edit("NativeObsSceneProjection93.cs", '''        InstalledTrackObjectMeshes98 = trackObjectMeshes98;''', '''        InstalledTrackObjectMeshes98 = trackObjectMeshes98;
        var trackObjectBufferSpeeds98 = new Dictionary<string, float>(StringComparer.Ordinal);
        InstalledTrackObjectBufferSpeeds98 = trackObjectBufferSpeeds98;''')

edit("NativeObsSceneProjection93.cs", '''                            if (installed.MeshFiles98 is { } files)
                                trackObjectMeshes98.TryAdd(LocalTrackSignal98.ScriptKuid(assets, actor.Resource), files);''', '''                            if (installed.MeshFiles98 is { } files)
                            {
                                string effectiveKey = LocalTrackSignal98.ScriptKuid(assets, actor.Resource);
                                trackObjectMeshes98.TryAdd(effectiveKey, files);
                                if (installed.BufferSpeed98 is { } buffer)
                                    trackObjectBufferSpeeds98.TryAdd(effectiveKey, buffer);
                            }''')

edit("NativeAuthoredClassification.cs", '''    internal NativeAuthoredClassification WithInstalledMeshes98(IReadOnlyDictionary<string, IReadOnlyList<string>>? installed)
        => installed is { Count: > 0 }
            ? new(kuid => installed.TryGetValue(kuid, out var files) ? files : assetMeshes(kuid), bufferSpeeds, northbayJunctions)
            : this;''', '''    internal NativeAuthoredClassification WithInstalledMeshes98(
        IReadOnlyDictionary<string, IReadOnlyList<string>>? installed, IReadOnlyDictionary<string, float>? installedBuffers)
    {
        if (installed is not { Count: > 0 }) return this;
        var speeds = bufferSpeeds;
        if (installedBuffers is { Count: > 0 })
        {
            var merged = bufferSpeeds is null
                ? new Dictionary<string, float>(StringComparer.Ordinal)
                : new Dictionary<string, float>(bufferSpeeds, StringComparer.Ordinal);
            foreach (var (key, speed) in installedBuffers)
                if (!merged.TryAdd(key, speed) && BitConverter.SingleToUInt32Bits(merged[key]) != BitConverter.SingleToUInt32Bits(speed))
                    throw new InvalidDataException("A placed Classic rail buffer conflicts with the route threshold for " + key);
            speeds = merged;
        }
        return new(kuid => installed.TryGetValue(kuid, out var files) ? files : assetMeshes(kuid), speeds, northbayJunctions);
    }''')

edit("NativeAuthoredClassification.cs", '''    internal float? BufferSpeed98(string assetKuid)''', '''    internal bool HasBufferSpeeds98 => bufferSpeeds is { Count: > 0 };

    internal float? BufferSpeed98(string assetKuid)''')

edit("NativeNormalSession.cs", '''        if (assets.MapId is NorthbayFreeDrive98.MapId or HighlandCompoundDriver98.Map)
            assembled.Services.BufferSpeed98 = id =>''', '''        if (classification.HasBufferSpeeds98)
            assembled.Services.BufferSpeed98 = id =>''')

edit("NativeNormalSession.cs", '''        classification = classification.WithInstalledMeshes98(assets.NativeRemainingPlan93?.Scenery.InstalledTrackObjectMeshes98);''', '''        var scenery = assets.NativeRemainingPlan93?.Scenery;
        classification = classification.WithInstalledMeshes98(scenery?.InstalledTrackObjectMeshes98,
            scenery?.InstalledTrackObjectBufferSpeeds98);''')
