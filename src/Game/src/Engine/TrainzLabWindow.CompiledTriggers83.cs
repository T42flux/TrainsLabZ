namespace TrainzLab.Engine;

/// <summary>M7 stage-2 window binder (staged, unapplied). Implements the typed trigger host
/// over the existing owners only: AudioEngine horn/bell/sound, the native slack listener
/// (PlayNativeSlackSound), the GslHost typed portal/turntable seams and the native train
/// stable keys. It never edits the owners, the M1.1 queue, Python or the fallbacks.
///
/// Default OFF: the field is only assigned when CompiledTriggerRuntime83.Requested, and the
/// binder object is constructed lazily inside the M7 tick hook, so the OFF path allocates
/// nothing. Every refusal is named and counted by the runtime (SND-13 receipts); unresolved
/// owner APIs are returned as explicit refusals and listed in the stage-2 compile contract.</summary>
public sealed partial class TrainzLabWindow
{
    private CompiledTriggerWindowHost83? _compiledTriggerHost83;

    private sealed class CompiledTriggerWindowHost83 : ICompiledTriggerHost83
    {
        private readonly TrainzLabWindow window;
        private readonly Dictionary<string, bool> bellLoops = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> hornInstances = new(StringComparer.Ordinal);
        private readonly Dictionary<string, float> sceneryLast = new(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> vehicleLoops = new(StringComparer.Ordinal);
        private readonly HashSet<string> authoredPortalKeys = new(StringComparer.Ordinal);

        public CompiledTriggerWindowHost83(TrainzLabWindow window) => this.window = window;

        public double ClockSeconds => window._gslHost?.LastAuthoritativeSubmittedClock ?? 0d;
        public bool AudioDeviceReady => window._audio is { Enabled: true };
        public long VoiceStarts { get; private set; }
        public long VoiceStops { get; private set; }
        public long Refusals { get; private set; }
        public long BellLoopRestores { get; private set; }
        public long SceneryEvents { get; private set; }
        public long SceneryDuplicatesSuppressed { get; private set; }
        public long VehicleAssetEvents { get; private set; }
        public long VehicleLoopRestores { get; private set; }
        public long JunctionPasses { get; private set; }
        public long PortalPasses { get; private set; }
        public long PortalRefusals { get; private set; }
        public long TurntableCommands { get; private set; }

        private bool Refuse(string what, string reason)
        {
            Refusals++;
            window._audioStubs.Add("compiled-triggers:" + what + ": " + reason);
            Console.Error.WriteLine("compiled-triggers: " + what + " refused: " + reason);
            return false;
        }

        private bool TryTrain(string stableKey, out Train train)
        {
            train = null!;
            if (window._sim is not { } world ||
                !stableKey.StartsWith("native-train:", StringComparison.Ordinal) ||
                !uint.TryParse(stableKey[13..], out uint identity)) return false;
            foreach (Train candidate in world.Trains)
                if (candidate.NativeIdentity == identity) { train = candidate; return true; }
            return false;
        }

        private bool TryVehicle(string stableKey, out TrainVehicle car)
        {
            car = null!;
            if (window._sim is not { } world ||
                !stableKey.StartsWith("vehicle:", StringComparison.Ordinal)) return false;
            string key = stableKey[8..];
            foreach (Train train in world.Trains)
                foreach (TrainVehicle candidate in train.Vehicles)
                    if (string.Equals(candidate.SourceKey, key, StringComparison.Ordinal))
                    { car = candidate; return true; }
            return false;
        }

        public bool StartHorn(string trainStableKey, string hornId, string sourceKey)
        {
            if (window._audio is not { Enabled: true } audio)
                return Refuse("horn", "audio device unavailable (SND-13)");
            if (!TryTrain(trainStableKey, out Train train))
                return Refuse("horn", "no live train for stable key '" + trainStableKey + "'");
            string instance = "horn:m7:" + trainStableKey;
            bool started = audio.StartHorn(hornId, window.HornPosition(train), 1f, instance,
                train.Name);
            hornInstances[trainStableKey] = instance;
            if (started) VoiceStarts++;
            return started;
        }

        public bool ReleaseHorn(string trainStableKey)
        {
            if (window._audio is not { Enabled: true } audio)
                return Refuse("horn-release", "audio device unavailable (SND-13)");
            string instance = hornInstances.TryGetValue(trainStableKey, out string? existing)
                ? existing : "horn:m7:" + trainStableKey;
            audio.ReleaseHorn(instance);
            VoiceStops++;
            return true;
        }

        public bool SetBell(string trainStableKey, bool on)
        {
            if (window._audio is not { Enabled: true })
                return Refuse("bell", "audio device unavailable (SND-13)");
            if(window._gslHost is{IsInProcess83:true})
            {
                if(!window.ApplyDirectBellAudio83(trainStableKey,on))return Refuse("bell","the actual emitter/audio clip is unavailable");
            }
            else
            {
                if (!TryTrain(trainStableKey, out Train train))
                    return Refuse("bell", "no live train for stable key '" + trainStableKey + "'");
                if (bellLoops.TryGetValue(trainStableKey, out bool previous) && previous == on)return true;
                if (window._bellOn != on) window.ToggleBell(train);
            }
            bellLoops[trainStableKey] = on;
            if (on) BellLoopRestores++;
            return true;
        }

        public bool StartSound(string id, string sourceKey, float gain, bool loop,
            string eventKind, string? assetKuid)
        {
            if (window._audio is not { Enabled: true } audio)
                return Refuse("sound", "audio device unavailable (SND-13)");
            if (string.IsNullOrWhiteSpace(id))
                return Refuse("sound", "no sound id");
            bool played = audio.Play(id, null, gain, loop,
                "m7:" + sourceKey + ":" + id, AudioEngine.VoiceClass.Event, 30f, 900f,
                false, 1.2f, 1f);
            if (played) VoiceStarts++;
            _ = eventKind;
            _ = assetKuid;
            return played;
        }

        public bool StopSound(string id, string sourceKey)
        {
            if (window._audio is not { Enabled: true } audio)
                return Refuse("sound-stop", "audio device unavailable (SND-13)");
            audio.Stop("m7:" + sourceKey + ":" + id);
            VoiceStops++;
            return true;
        }

        public bool TriggerScenerySound(string sceneryKey, string sample, bool loop)
        {
            if (window._audio is not { Enabled: true })
                return Refuse("scenery", "audio device unavailable (SND-13)");
            if (window._sceneryAudio is not { } scenery)
                return Refuse("scenery", "scenery owner is not loaded");
            var source = scenery.Sources.FirstOrDefault(item =>
                string.Equals(item.Key, sceneryKey, StringComparison.Ordinal) ||
                string.Equals("scenery:" + item.Kuid, sceneryKey, StringComparison.Ordinal) ||
                sceneryKey.StartsWith("scenery:" + item.Kuid + ":", StringComparison.Ordinal));
            if (source is null)
                return Refuse("scenery", "no authored scenery owner for stable key '" +
                    sceneryKey + "'");
            // SND-06/one-impact-one-event: the same authored impact must not deliver twice on
            // one clock tick even if two producers reach the typed owner.
            string stamp = source.Key + "|" + sample;
            double now = ClockSeconds;
            if (sceneryLast.TryGetValue(stamp, out float last) &&
                Math.Abs(last - now) < 1e-9)
            { SceneryDuplicatesSuppressed++; return false; }
            sceneryLast[stamp] = (float)now;
            bool played = scenery.Event(new GslSoundEvent(sample, 1f, loop, false,
                source.Key, source.Position, "sound-script", source.Kuid, source.Key));
            if (played) SceneryEvents++;
            return played;
        }

        public bool TriggerVehicleAssetSound(string assetKuid, string trigger, string sourceKey)
        {
            if (window._audio is not { Enabled: true })
                return Refuse("vehicle-asset", "audio device unavailable (SND-13)");
            if (window._vehicleSoundScripts is not { } scripts)
                return Refuse("vehicle-asset", "vehicle sound-script owner is not loaded");
            if (!TryVehicle(sourceKey, out TrainVehicle car))
                return Refuse("vehicle-asset", "no live vehicle for stable key '" +
                    sourceKey + "'");
            bool stop = trigger.StartsWith("/", StringComparison.Ordinal);
            string name = stop ? trigger[1..] : trigger;
            bool ok = scripts.Event(new GslSoundEvent(name, 1f, !stop, stop,
                "vehicle:" + car.SourceKey, null, "sound-script", assetKuid,
                car.SourceKey));
            if (ok)
            {
                VehicleAssetEvents++;
                if (stop) vehicleLoops.Remove(car.SourceKey);
                else if (!vehicleLoops.ContainsKey(car.SourceKey))
                { vehicleLoops[car.SourceKey] = true; VehicleLoopRestores++; }
            }
            return ok;
        }

        public bool PlayJunctionPass(string junctionKey, float speedKmh)
        {
            if (window._gslHost is not { } host)
                return Refuse("junction", "no GslHost seam");
            if (window.NativeAudioOwner is not { } audio)
                return Refuse("junction", "native production audio owner is not bound");
            if (!host.TryTakeCompiledJunctionTrainKey(junctionKey, out string trainKey) ||
                !TryTrain(trainKey, out Train train))
                return Refuse("junction", "no typed train for junction pass '" +
                    junctionKey + "'");
            // Stable authoring key is the identity; the pass record is rebuilt from the
            // typed speed through the decoded clip selectors, never from a list index.
            float speedMps = MathF.Abs(speedKmh) / 3.6f;
            var pass = new NativeJunctionPass((float)ClockSeconds,
                unchecked((int)train.NativeIdentity), -1, -1, speedMps,
                train.FrontPosition, junctionKey)
            {
                Complexity = 2,
                ClipId = NativeJunctionAudioOwner.SelectClip(speedMps),
                PointsVariant = NativeJunctionAudioOwner.PointsVariant(speedMps),
                ReferenceDistance = NativeJunctionAudioOwner.PointsReferenceDistance,
                MaximumDistance = NativeJunctionAudioOwner.JunctionMaximumDistance,
                Gain = 1f,
                Pitch = 1f,
                Priority = NativeJunctionAudioOwner.JunctionPriority,
                VehicleKey = "native-train:" + train.NativeIdentity.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
            };
            bool ok = audio.PlayJunctionPass(train, pass);
            if (ok)
            {
                JunctionPasses++;
                host.CompleteCompiledJunctionPass(junctionKey);
            }
            return ok;
        }

        public bool PlayCouplingSlack(string memberStableKey, int variant,
            CompiledTriggerImpactKey83 impact)
        {
            if (window._audio is not { Enabled: true })
                return Refuse("slack", "audio device unavailable (SND-13)");
            if (!TryVehicle(memberStableKey, out TrainVehicle car))
                return Refuse("slack", "no live vehicle for stable key '" + memberStableKey + "'");
            window.PlayNativeSlackSound(car, variant);
            VoiceStarts++;
            return true;
        }

        public bool PortalEnter(string trainStableKey, string portalStableKey, string direction)
        {
            if (window._gslHost is not { } host)
                return Refuse("portal", "no GslHost seam");
            if (window._scene is null || window._scene.Assets.Portals.Count == 0)
                return Refuse("portal", "no authored portals in this map");
            if (!CompiledTriggerRuntime83.IsStablePortalKey(portalStableKey))
            { PortalRefusals++; return Refuse("portal", "unstable portal key '" +
                portalStableKey + "' (fail-closed)"); }
            foreach (var portal in window._scene.Assets.Portals)
                authoredPortalKeys.Add("portal:" +
                    portal.KuidUser.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    ":" + portal.KuidContent.ToString(
                        System.Globalization.CultureInfo.InvariantCulture));
            if (!authoredPortalKeys.Contains(portalStableKey))
            { PortalRefusals++; return Refuse("portal", "portal key '" + portalStableKey +
                "' is not an authored portal (fail-closed)"); }
            if (direction is not ("enter" or "leave"))
            { PortalRefusals++; return Refuse("portal", "invalid portal direction '" +
                direction + "'"); }
            bool ok = host.PortalEnterByStableKey(trainStableKey, portalStableKey, direction);
            if (ok) PortalPasses++;
            else PortalRefusals++;
            return ok;
        }

        public bool TurntableCommand(string turntableKey, string method, bool stop)
        {
            if (window._gslHost is not { } host)
                return Refuse("turntable", "no GslHost seam");
            if (!turntableKey.StartsWith("turntable:", StringComparison.Ordinal) ||
                !int.TryParse(turntableKey[10..], out int offset))
                return Refuse("turntable", "unstable turntable key '" + turntableKey + "'");
            bool queued = host.EnqueueCompiledTurntableCommand(offset, method, stop ? 1 : 0);
            if (queued) TurntableCommands++;
            return queued;
        }

        public void Log(string message) => Console.Error.WriteLine("compiled-triggers: " +
            message);
    }
}
