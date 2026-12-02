"""Prepare the declared Classic diesel engine/horn banks with the existing prepared audio policy."""

add("ClassicVehicleAudioBanks98.cs")

edit("ClassicSourcePassiveVehicles98.cs", "using OpenTK.Mathematics;",
     "using OpenTK.Mathematics;\nusing TrainzLab.Engine;")
edit("ClassicSourcePassiveVehicles98.cs", '''            "max-coupler-gap", "max-coupler-compression-stress", "max-coupler-expansion-stress", "max-couple-velocity",''',
     '''            ClassicVehicleAudioBanks98.Engine, ClassicVehicleAudioBanks98.Horn,
            "max-coupler-gap", "max-coupler-compression-stress", "max-coupler-expansion-stress", "max-couple-velocity",''')
edit("ClassicSourcePassiveVehicles98.cs", '''        private static readonly HashSet<string> CategoryFields = new(StringComparer.Ordinal);''',
     '''        private static readonly HashSet<string> CategoryFields = new(StringComparer.Ordinal);
        private static readonly HashSet<string> EngineSoundFields = new(StringComparer.Ordinal)
            { "style", "isramping", "isfading", "speedup" };
        private static readonly HashSet<string> HornFields = new(StringComparer.Ordinal) { "two-part", "three-part" };''')
edit("ClassicSourcePassiveVehicles98.cs", '''            ClassicSourceResourceQueues98.Queue[]? Queues = null, SurveyorNativeKuid? Category = null)''',
     '''            ClassicSourceResourceQueues98.Queue[]? Queues = null, SurveyorNativeKuid? Category = null,
            SurveyorNativeKuid? EngineSound = null, SurveyorNativeKuid? HornSound = null)''')
edit("ClassicSourcePassiveVehicles98.cs", '''                if (Category is { } category) yield return category;''',
     '''                if (Category is { } category) yield return category;
                if (EngineSound is { } engineSound) yield return engineSound;
                if (HornSound is { } hornSound) yield return hornSound;''')
edit("ClassicSourcePassiveVehicles98.cs", '''        internal static bool IsKind(string kind) => kind is "traincar" or "bogey" || IsConfigOnlyKind(kind);''',
     '''        internal static bool IsKind(string kind) => kind is "traincar" or "bogey" || IsConfigOnlyKind(kind) ||
            ClassicVehicleAudioBanks98.IsRole(kind);

        internal static int MemberLimit(string kind, string name) =>
            ClassicVehicleAudioBanks98.IsRole(kind) && ClassicVehicleAudioBanks98.IsAudioMember(name)
                ? ClassicVehicleAudioBanks98.MaximumSampleBytes : ClassicSourceImports98.MaximumMemberBytes;''')
edit("ClassicSourcePassiveVehicles98.cs", '''                "product-category" => CategoryFields,''',
     '''                "product-category" => CategoryFields,
                ClassicVehicleAudioBanks98.Engine => EngineSoundFields,
                ClassicVehicleAudioBanks98.Horn => HornFields,''')
edit("ClassicSourcePassiveVehicles98.cs", '''            if (kind is not ("product" or "product-category") || config.ContainsKey("trainz-build"))''',
     '''            if ((kind is not ("product" or "product-category") && !ClassicVehicleAudioBanks98.IsRole(kind)) ||
                config.ContainsKey("trainz-build"))''')
edit("ClassicSourcePassiveVehicles98.cs", '''            if (kind is "product" or "product-category")
                return ReadResource(kind, config, native, key, name);''',
     '''            if (ClassicVehicleAudioBanks98.IsRole(kind))
            {
                if (kind == ClassicVehicleAudioBanks98.Engine) _ = ClassicVehicleAudioBanks98.ReadEnginePolicy(native);
                else _ = ClassicVehicleAudioBanks98.ReadHornPolicy(native);
                var sound = new Owner(kind, key, name, config, null, []);
                RequireDeclaredDependencies(sound);
                return sound;
            }
            if (kind is "product" or "product-category")
                return ReadResource(kind, config, native, key, name);''')
edit("ClassicSourcePassiveVehicles98.cs", '''            var owner = new Owner(kind, key, name, config, engine, bogeys, powered, queues);''',
     '''            var engineSound = ReadSoundRequest(ClassicVehicleAudioBanks98.Engine);
            var hornSound = ReadSoundRequest(ClassicVehicleAudioBanks98.Horn);
            var owner = new Owner(kind, key, name, config, engine, bogeys, powered, queues,
                EngineSound: engineSound, HornSound: hornSound);''')
edit("ClassicSourcePassiveVehicles98.cs", '''            RequireDeclaredDependencies(owner);
            return owner;
        }

        private static Owner ReadResource''',
     '''            RequireDeclaredDependencies(owner);
            return owner;

            SurveyorNativeKuid? ReadSoundRequest(string role)
            {
                var field = native.Fields.SingleOrDefault(field => field.Name == role);
                if (field is null) return null;
                if (!powered || field.Kind != 13 || field.Value.Length != 8)
                    throw new InvalidDataException($"Raw Classic traincar {key} requires a basic powered diesel and an exact {role} KUID.");
                return native.ReadKuid(role);
            }
        }

        private static Owner ReadResource''')
edit("ClassicSourcePassiveVehicles98.cs", '''                Require(engine, "engine");''',
     '''                Require(engine, "engine");
                if (source.Owner.EngineSound is { } engineSound) Require(engineSound, ClassicVehicleAudioBanks98.Engine);
                if (source.Owner.HornSound is { } hornSound) Require(hornSound, ClassicVehicleAudioBanks98.Horn);''')
edit("ClassicSourcePassiveVehicles98.cs", '''            if (productQueues.Count != 0) manifest.Add("productQueues", productQueues);''',
     '''            if (productQueues.Count != 0) manifest.Add("productQueues", productQueues);
            if (owner.EngineSound is { } engineSound) AddSound("engineSound", source[engineSound], true);
            if (owner.HornSound is { } hornSound) AddSound("hornSound", source[hornSound], false);''')
edit("ClassicSourcePassiveVehicles98.cs", '''            void Retain(string role, Source original)''',
     '''            void AddSound(string property, Source sound, bool engineBank)
            {
                string role = sound.Owner.Kind;
                var config = new SurveyorNativeConfig(sound.Members["config.chump"]);
                bool twoPart = !engineBank && ClassicVehicleAudioBanks98.ReadHornPolicy(config);
                var members = engineBank ? ClassicVehicleAudioBanks98.ReadEngineMembers(sound.Members.Keys)
                    : ClassicVehicleAudioBanks98.ReadHornMembers(sound.Members.Keys, twoPart);
                if (engineBank && members.Values.Sum(name => (long)sound.Members[name].Length) > ClassicVehicleAudioBanks98.MaximumEngineBytes)
                    throw new InvalidDataException("Authored EngineSoundSpec exceeds the PCM bank size limit: " + sound.Owner.Key);
                var samples = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var (clip, member) in members)
                {
                    cancellation.ThrowIfCancellationRequested();
                    byte[] bytes = sound.Members[member];
                    var (frames, channels, sampleRate) = ClassicVehicleAudioBanks98.ReadSourcePcm(bytes, member, engineBank);
                    samples.Add(clip, new { file = $"original/{role}/{member}", sha256 = Hash(bytes), frames, channels, sampleRate });
                }
                if (twoPart && !AudioEngine.MatchesPreparedHornQueue98(sound.Members[members["start"]], sound.Members[members["loop"]]))
                    throw new InvalidDataException("Authored two-part horn attack and sustain PCM formats differ.");
                Retain(role, sound);
                manifest.Add(property, new { kuid = Wire(sound.Owner.Key), samples });
            }

            void Retain(string role, Source original)''')

edit("ClassicSourceImports98.cs", '''                source.Add(name, budget.Read(stream, IsConfig(name) ? MaximumConfigBytes : MaximumMemberBytes, cancellation));''',
     '''                source.Add(name, budget.Read(stream, IsConfig(name) ? MaximumConfigBytes : RawVehicle.MemberLimit(kind, name), cancellation));''')
edit("ClassicSourceImports98.Cdp.cs", '''        ReadFiles(files, "", input, budget, cancellation);''',
     '''        ReadFiles(files, "", input, kind, budget, cancellation);''')
edit("ClassicSourceImports98.Cdp.cs", '''    private static void ReadFiles(ReadOnlySpan<byte> remaining, string prefix, Dictionary<string, byte[]> input,
        SourceBudget budget, CancellationToken cancellation)''',
     '''    private static void ReadFiles(ReadOnlySpan<byte> remaining, string prefix, Dictionary<string, byte[]> input,
        string kind, SourceBudget budget, CancellationToken cancellation)''')
edit("ClassicSourceImports98.Cdp.cs", '''                ReadFiles(file.Body, name + "/", input, budget, cancellation);''',
     '''                ReadFiles(file.Body, name + "/", input, kind, budget, cancellation);''')
edit("ClassicSourceImports98.Cdp.cs", '''            int maximum = IsConfig(name) ? MaximumConfigBytes : MaximumMemberBytes;''',
     '''            int maximum = IsConfig(name) ? MaximumConfigBytes : RawVehicle.MemberLimit(kind, name);''')

edit("PreparedDieselAudio98.cs", '''using System.Globalization;
''', "")
edit("PreparedDieselAudio98.cs", '''    private const string Role = "enginesound";
    private const int MaxMemberBytes = 16 * 1024 * 1024;
    private const int MaxBankBytes = 128 * 1024 * 1024;
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".wav", ".ogg", ".mp3", ".flac", ".aac", ".aiff", ".aif", ".wma" };''',
     '''    private const string Role = ClassicVehicleAudioBanks98.Engine;''')
edit("PreparedDieselAudio98.cs", '''        float build = PreparedElectricVehicle98.Number(config, "trainz-build", 1f);
        float style = PreparedElectricVehicle98.Number(config, "style", 0f);
        float ramping = PreparedElectricVehicle98.Number(config, "isramping", 1f);
        float fading = PreparedElectricVehicle98.Number(config, "isfading", 0f);
        float speedup = PreparedElectricVehicle98.Number(config, "speedup", 1f);
        if (build <= 0 || build > 3.8f || style != 0 || ramping != 1 || fading is not (0 or 1) || speedup <= 0 ||
            config.Fields.Any(field => field.Name is "class" or "script" or "soundscript" ||
                field.Name == "kuid-table" && (field.Kind != 0 || PreparedElectricVehicle98.Children(field).Fields.Count != 0)))
            throw new InvalidDataException("The supported diesel EngineSoundSpec must use Classic ramping style 0 without external sound routes.");

        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        var rawMembers = source.GetProperty("members");
        for (int notch = 1; notch <= 8; notch++)
        {
            string n = notch.ToString(CultureInfo.InvariantCulture);
            expected.Add("idle_" + n, "idle " + n + ".wav");
            if (notch < 8)
                expected.Add(FormattableString.Invariant($"up_{notch}_{notch + 1}"),
                    FormattableString.Invariant($"up {notch} - {notch + 1}.wav"));
            if (notch > 1)
                expected.Add(FormattableString.Invariant($"down_{notch}_{notch - 1}"),
                    FormattableString.Invariant($"down {notch} - {notch - 1}.wav"));
        }
        foreach (string optional in new[] { "start", "stop" })
            if (rawMembers.TryGetProperty(optional + ".wav", out _)) expected.Add(optional, optional + ".wav");
        var authored = rawMembers.EnumerateObject().Select(item => item.Name)
            .Where(name => AudioExtensions.Contains(Path.GetExtension(name))).ToHashSet(StringComparer.Ordinal);''',
     '''        var (fading, speedup) = ClassicVehicleAudioBanks98.ReadEnginePolicy(config);
        var expected = ClassicVehicleAudioBanks98.ReadEngineMembers(source.GetProperty("members").EnumerateObject().Select(item => item.Name));''')
edit("PreparedDieselAudio98.cs", '''        if (!authored.SetEquals(expected.Values) || !expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(declared.Keys))''',
     '''        if (!expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(declared.Keys))''')
edit("PreparedDieselAudio98.cs", '''            byte[] bytes = PreparedElectricAudio98.ReadSample98(directory, row, declared[clip], Role, member, MaxMemberBytes, pcm16: true);
            total += bytes.Length;
            if (total > MaxBankBytes)''',
     '''            byte[] bytes = PreparedElectricAudio98.ReadSample98(directory, row, declared[clip], Role, member,
                ClassicVehicleAudioBanks98.MaximumSampleBytes, pcm16: true);
            total += bytes.Length;
            if (total > ClassicVehicleAudioBanks98.MaximumEngineBytes)''')
edit("PreparedDieselAudio98.cs", '''            0, true, fading == 1f, speedup, false);''',
     '''            0, true, fading, speedup, false);''')

edit("PreparedHornAudio98.cs", '''    private const string Role = "hornsound";
    private static readonly Dictionary<string, string> Members = new(StringComparer.Ordinal)
    {
        ["main"] = "horn.wav", ["start"] = "horn_start.wav", ["loop"] = "horn_loop.wav",
        ["end"] = "horn_end.wav", ["bell"] = "idle 1.wav",
    };
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".wav", ".ogg", ".mp3", ".flac", ".aac", ".aiff", ".aif", ".wma" };''',
     '''    private const string Role = ClassicVehicleAudioBanks98.Horn;''')
edit("PreparedHornAudio98.cs", '''        float build = PreparedElectricVehicle98.Number(config, "trainz-build", 1f);
        float twoPart = PreparedElectricVehicle98.Number(config, "two-part", 0f);
        float threePart = PreparedElectricVehicle98.Number(config, "three-part", 0f);
        if (build <= 0 || build > 3.8f || twoPart is not (0 or 1) || threePart != 0)
            throw new InvalidDataException("Supported HornSoundSpec families are one-shot and authored two-part horns.");
        if (config.Fields.Any(field => field.Name is "class" or "script" or "soundscript" ||
            field.Name == "kuid-table" && (field.Kind != 0 || PreparedElectricVehicle98.Children(field).Fields.Count != 0)))
            throw new InvalidDataException("HornSoundSpec declares additional scripted or KUID-owned sound data.");

        var authoredMembers = source.GetProperty("members").EnumerateObject().Select(item => item.Name)
            .Where(name => AudioExtensions.Contains(Path.GetExtension(name))).ToHashSet(StringComparer.Ordinal);
        var expected = Members.Where(member => authoredMembers.Contains(member.Value))
            .ToDictionary(member => member.Key, member => member.Value, StringComparer.Ordinal);''',
     '''        bool twoPart = ClassicVehicleAudioBanks98.ReadHornPolicy(config);
        var expected = ClassicVehicleAudioBanks98.ReadHornMembers(source.GetProperty("members").EnumerateObject()
            .Select(item => item.Name), twoPart);''')
edit("PreparedHornAudio98.cs", '''        string[] required = twoPart == 1 ? ["start", "loop"] : ["main"];
        if (!authoredMembers.SetEquals(expected.Values) || !expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(descriptions.Keys) ||
            required.Any(role => !expected.ContainsKey(role)))''',
     '''        if (!expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(descriptions.Keys))''')
edit("PreparedHornAudio98.cs", '''            samples.Add(role, PreparedElectricAudio98.ReadSample98(directory, row, sample, Role, member, 16 * 1024 * 1024));''',
     '''            samples.Add(role, PreparedElectricAudio98.ReadSample98(directory, row, sample, Role, member,
                ClassicVehicleAudioBanks98.MaximumSampleBytes));''')
edit("PreparedHornAudio98.cs", '''        if (twoPart == 1 && !AudioEngine.MatchesPreparedHornQueue98(samples["start"], samples["loop"]))''',
     '''        if (twoPart && !AudioEngine.MatchesPreparedHornQueue98(samples["start"], samples["loop"]))''')
edit("PreparedHornAudio98.cs", '''            PreparedLocalVehicleStore98.Text(configPin, "sha256"), twoPart == 1, samples);''',
     '''            PreparedLocalVehicleStore98.Text(configPin, "sha256"), twoPart, samples);''')
