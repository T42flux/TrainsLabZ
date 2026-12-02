"""Read and operate the original one-notch three-part horn family."""

add("AudioEngine.ClassicThreePartHorn98.cs")

edit("ClassicVehicleAudioBanks98.cs", '''internal static class ClassicVehicleAudioBanks98''', '''internal enum ClassicHornMode98 { OneShot, TwoPart, ThreePart }

internal static class ClassicVehicleAudioBanks98''')

edit("ClassicVehicleAudioBanks98.cs", '''    internal static bool IsRole(string kind)''', '''    private static readonly Dictionary<string, string> ThreePartHornMembers = new(StringComparer.Ordinal)
    {
        ["start"] = "horn/start.wav", ["loop"] = "horn/idle 1.wav", ["end"] = "horn/stop.wav",
        ["bell"] = "idle 1.wav",
    };

    internal static bool IsRole(string kind)''')

edit("ClassicVehicleAudioBanks98.cs", '''    internal static bool ReadHornPolicy(SurveyorNativeConfig config)''',
     '''    internal static ClassicHornMode98 ReadHornPolicy(SurveyorNativeConfig config)''')

edit("ClassicVehicleAudioBanks98.cs", '''        if (build <= 0 || build > 3.8f || twoPart is not (0 or 1) || threePart != 0)
            throw new InvalidDataException("Supported HornSoundSpec families are one-shot and authored two-part horns.");
        if (HasExternalSound(config))
            throw new InvalidDataException("HornSoundSpec declares additional scripted or KUID-owned sound data.");
        return twoPart == 1;''', '''        if (build <= 0 || build > 3.8f)
            throw new InvalidDataException("HornSoundSpec exceeds the supported build through Trainz 12.");
        if (twoPart is not (0 or 1) || threePart is not (0 or 1) || twoPart == 1 && threePart == 1)
            throw new InvalidDataException("Supported HornSoundSpec families are one-shot and authored two-part horns or separately authored three-part horns.");
        if (HasExternalSound(config))
            throw new InvalidDataException("HornSoundSpec declares additional scripted or KUID-owned sound data.");
        return threePart == 1 ? ClassicHornMode98.ThreePart : twoPart == 1 ? ClassicHornMode98.TwoPart : ClassicHornMode98.OneShot;''')

edit("ClassicVehicleAudioBanks98.cs", '''    internal static Dictionary<string, string> ReadHornMembers(IEnumerable<string> names, bool twoPart)
    {
        var authored = names.Where(IsAudioMember).ToHashSet(StringComparer.Ordinal);
        var expected = HornMembers.Where(member => authored.Contains(member.Value))
            .ToDictionary(member => member.Key, member => member.Value, StringComparer.Ordinal);
        string[] required = twoPart ? ["start", "loop"] : ["main"];
        RequireExactMembers(authored, expected.Values.Concat(required.Select(role => HornMembers[role])), "HornSoundSpec");''',
     '''    internal static Dictionary<string, string> ReadHornMembers(IEnumerable<string> names, ClassicHornMode98 mode)
    {
        var authored = names.Where(IsAudioMember).ToHashSet(StringComparer.Ordinal);
        var supported = mode == ClassicHornMode98.ThreePart ? ThreePartHornMembers : HornMembers;
        if (mode == ClassicHornMode98.ThreePart)
            authored.RemoveWhere(name => name.StartsWith("sound/", StringComparison.Ordinal));
        var expected = supported.Where(member => authored.Contains(member.Value))
            .ToDictionary(member => member.Key, member => member.Value, StringComparer.Ordinal);
        string[] required = mode switch
        {
            ClassicHornMode98.ThreePart => ["start", "loop", "end"],
            ClassicHornMode98.TwoPart => ["start", "loop"],
            _ => ["main"],
        };
        RequireExactMembers(authored, expected.Values.Concat(required.Select(role => supported[role])), "HornSoundSpec");''')

edit("ClassicSourcePassiveVehicles98.cs", '''                    !Metadata.Contains(field) && !fields.Contains(field))''',
     '''                    !Metadata.Contains(field) && !fields.Contains(field) &&
                    !(kind == ClassicVehicleAudioBanks98.Horn && field == "extensions" && IsHornSoundLengthMetadata(value)))''')

edit("ClassicSourcePassiveVehicles98.cs", '''        internal static bool IsConfigOnlyKind(string kind) => kind is "engine" or "product" or "product-category";''',
     '''        internal static bool IsConfigOnlyKind(string kind) => kind is "engine" or "product" or "product-category";

        private static bool IsHornSoundLengthMetadata(object value) =>
            value is Dictionary<string, object> { Count: 1 } extensions &&
            extensions.GetValueOrDefault("sound-length-base") is Dictionary<string, object> lengths &&
            lengths.Count > 0 && lengths.All(entry => entry.Key.StartsWith("sound/", StringComparison.Ordinal) &&
                entry.Key.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) && entry.Value is string seconds &&
                double.TryParse(seconds, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double duration) &&
                duration >= 0 && double.IsFinite(duration));''')

edit("ClassicSourcePassiveVehicles98.cs", '''                bool twoPart = !engineBank && ClassicVehicleAudioBanks98.ReadHornPolicy(config);
                var members = engineBank ? ClassicVehicleAudioBanks98.ReadEngineMembers(sound.Members.Keys)
                    : ClassicVehicleAudioBanks98.ReadHornMembers(sound.Members.Keys, twoPart);''',
     '''                var hornMode = engineBank ? ClassicHornMode98.OneShot : ClassicVehicleAudioBanks98.ReadHornPolicy(config);
                var members = engineBank ? ClassicVehicleAudioBanks98.ReadEngineMembers(sound.Members.Keys)
                    : ClassicVehicleAudioBanks98.ReadHornMembers(sound.Members.Keys, hornMode);''')
edit("ClassicSourcePassiveVehicles98.cs", '''                if (twoPart && !AudioEngine.MatchesPreparedHornQueue98(sound.Members[members["start"]], sound.Members[members["loop"]]))''',
     '''                if (hornMode == ClassicHornMode98.TwoPart &&
                    !AudioEngine.MatchesPreparedHornQueue98(sound.Members[members["start"]], sound.Members[members["loop"]]))''')

edit("PreparedHornAudio98.cs", '''    bool TwoPart, IReadOnlyDictionary<string, byte[]> Samples)''',
     '''    ClassicHornMode98 Mode, IReadOnlyDictionary<string, byte[]> Samples)''')
edit("PreparedHornAudio98.cs", '''    internal string HornId =>''', '''    internal bool TwoPart => Mode == ClassicHornMode98.TwoPart;
    internal string HornId =>''')
edit("PreparedHornAudio98.cs", '''        bool twoPart = ClassicVehicleAudioBanks98.ReadHornPolicy(config);''',
     '''        var mode = ClassicVehicleAudioBanks98.ReadHornPolicy(config);''')
edit("PreparedHornAudio98.cs", '''            .Select(item => item.Name), twoPart);''',
     '''            .Select(item => item.Name), mode);''')
edit("PreparedHornAudio98.cs", '''        if (twoPart && !AudioEngine.MatchesPreparedHornQueue98(samples["start"], samples["loop"]))''',
     '''        if (mode == ClassicHornMode98.TwoPart && !AudioEngine.MatchesPreparedHornQueue98(samples["start"], samples["loop"]))''')
edit("PreparedHornAudio98.cs", '''PreparedLocalVehicleStore98.Text(configPin, "sha256"), twoPart, samples);''',
     '''PreparedLocalVehicleStore98.Text(configPin, "sha256"), mode, samples);''')
edit("PreparedHornAudio98.cs", '''ConfigSha256 == other.ConfigSha256 && TwoPart == other.TwoPart''',
     '''ConfigSha256 == other.ConfigSha256 && Mode == other.Mode''')
edit("PreparedHornAudio98.cs", '''            string[] hornRoles = audio.TwoPart ? ["start", "loop"] : ["main"];''',
     '''            bool threePart = audio.Mode == ClassicHornMode98.ThreePart;
            string[] hornRoles = threePart ? ["start", "loop", "end"] : audio.TwoPart ? ["start", "loop"] : ["main"];''')
edit("PreparedHornAudio98.cs", '''            string? start = audio.TwoPart ? audio.Voice("start") : null;
            string? loop = audio.TwoPart ? audio.Voice("loop") : null;
            _horns.Add(id, new(id, start, loop, null, 1, audio.TwoPart ? "start-loop" : "one-shot", false, null,
                audio.SourceKey, audio.TwoPart ? "horn_start.wav" : "horn.wav",
                audio.TwoPart ? NativeHornReleaseSeconds : 0, audio.TwoPart ? "two-part" : "one-shot"));''',
     '''            string? start = audio.Mode != ClassicHornMode98.OneShot ? audio.Voice("start") : null;
            string? loop = audio.Mode != ClassicHornMode98.OneShot ? audio.Voice("loop") : null;
            string? end = threePart ? audio.Voice("end") : null;
            _horns.Add(id, new(id, start, loop, end, 1, threePart ? "start-loop-stop" : audio.TwoPart ? "start-loop" : "one-shot",
                false, null, audio.SourceKey, threePart ? "horn/start.wav" : audio.TwoPart ? "horn_start.wav" : "horn.wav",
                audio.TwoPart ? NativeHornReleaseSeconds : 0, threePart ? "three-part" : audio.TwoPart ? "two-part" : "one-shot"));''')

edit("AudioEngine.cs", '''            if(existing.Phase is "release" or "end")''', '''            if (existing.ClassicHorn is { } ramp && existing.Spec == spec)
            {
                ramp.Held = true;
                existing.Position = position;
                existing.Gain = spec.Gain * Math.Max(0f, gainScale);
                UpdateClassicHorn98(instanceKey, existing, ramp);
                return Enabled;
            }
            if(existing.ClassicHorn is not null || existing.Phase is "release" or "end")''')

edit("AudioEngine.cs", '''        if(spec.NativeQueued)
        {
            PlayNativeHornQueue(spec,position,act.Gain,instanceKey+":loop");''', '''        if (spec.NativeThreePart)
        {
            act.ClassicHorn = new();
            UpdateClassicHorn98(instanceKey, act, act.ClassicHorn);
        }
        else if(spec.NativeQueued)
        {
            PlayNativeHornQueue(spec,position,act.Gain,instanceKey+":loop");''')

edit("AudioEngine.cs", '''        if(!immediate && act.Phase is "release" or "end")return instanceKey;''',
     '''        if (!immediate && act.ClassicHorn is { } ramp)
        {
            ramp.Held = false;
            UpdateClassicHorn98(instanceKey, act, ramp);
            LogHorn("release", act.HornId, act.Spec, act.Gain, instanceKey);
            return _activeHorns.ContainsKey(instanceKey) ? instanceKey : null;
        }
        if(!immediate && act.Phase is "release" or "end")return instanceKey;''')

edit("AudioEngine.cs", '''        if(spec.NativeQueued)
        {
            PlayNativeHornQueue(spec,position,act.Gain,key+":loop");''', '''        if (spec.NativeThreePart)
        {
            act.ClassicHorn = new();
            UpdateClassicHorn98(key, act, act.ClassicHorn);
        }
        else if(spec.NativeQueued)
        {
            PlayNativeHornQueue(spec,position,act.Gain,key+":loop");''')

edit("AudioEngine.cs", '''        if (horn is not null) horn.Position = position;''', '''        if (horn is not null) horn.Position = position;
        if (horn?.ClassicHorn is not null)
            UpdateReleasedEnginePositions98(instanceKey + ":loop", instanceKey + ":start", position, instanceKey + ":end");''')

edit("AudioEngine.cs", '''        foreach ((string key, ActiveHorn act) in _activeHorns.ToArray())
        {
            if(act.Phase is "release" or "end")''', '''        foreach ((string key, ActiveHorn act) in _activeHorns.ToArray())
        {
            if (act.ClassicHorn is { } ramp)
            {
                UpdateClassicHorn98(key, act, ramp);
                continue;
            }
            if(act.Phase is "release" or "end")''')

edit("AudioEngine.cs", '''        // Decoded horn release (0x5297e8): every hornsound that has a loop is released with''',
     '''        if (act.ClassicHorn is not null)
        {
            StopVoiceFamily(key + ":");
            _activeHorns.Remove(key);
            LogHorn(action, act.HornId, act.Spec, act.Gain, key);
            return;
        }
        // Decoded two-part horn release (0x5297e8): the queued voice is released with''')

edit("AudioEngine.cs", '''    internal void UpdateReleasedEnginePositions98(string steadyTag,string transitionTag,Vector3 position)''',
     '''    internal void UpdateReleasedEnginePositions98(string steadyTag,string transitionTag,Vector3 position,string? tailTag=null)''')
edit("AudioEngine.cs", '''                !IsReleaseOf(release.Tag,steadyTag) && !IsReleaseOf(release.Tag,transitionTag))''',
     '''                !IsReleaseOf(release.Tag,steadyTag) && !IsReleaseOf(release.Tag,transitionTag) &&
                (tailTag is null || !IsReleaseOf(release.Tag,tailTag)))''')

edit("AudioEngine.cs", '''        public bool NativeQueued => NativePlayback=="two-part";''',
     '''        public bool NativeQueued => NativePlayback=="two-part";
        internal bool NativeThreePart => NativePlayback=="three-part";''')
edit("AudioEngine.cs", '''        public readonly List<(int Channel,float Gain)> FadingSources = new();''',
     '''        public readonly List<(int Channel,float Gain)> FadingSources = new();
        public ClassicHornRamp98? ClassicHorn;''')

edit("NativeProductionAudio.cs", '''        string key=_hornCars.Values.Contains(HornInstance)?"horn:native:"+car.SourceKey:HornInstance;''',
     '''        bool threePart = _host.Engine.HornSpecFor(id)?.NativeThreePart == true;
        string key = threePart ? "horn:classic:" + car.SourceKey :
            _hornCars.Values.Contains(HornInstance) ? "horn:native:" + car.SourceKey : HornInstance;
        if (threePart) _hornReleaseCars.RemoveAll(tail => tail.Key == key);''')

edit("NativeProductionAudio.cs", '''            "id="+id+" instance="+key+" ref=150 authored native horn mode, finite shared-cursor "+
            "sample queue or natural one-shot; voice "+(started?"started":"headless/silent")+" train="+''',
     '''            "id="+id+" instance="+key+(threePart ? " ref=200 authored three-part horn; voice " :
            " ref=150 authored native horn mode, finite shared-cursor sample queue or natural one-shot; voice ")+
            (started?"started":"headless/silent")+" train="+''')

edit("NativeProductionAudio.cs", '''            (immediate?"immediate":"700 ms fade")+"; slot cleared");''',
     '''            (immediate ? "immediate" : key.StartsWith("horn:classic:", StringComparison.Ordinal)
                ? "authored three-part stop" : "700 ms fade")+"; slot cleared");''')
