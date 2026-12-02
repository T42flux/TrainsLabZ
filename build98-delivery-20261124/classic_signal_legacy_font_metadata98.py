"""Permit dormant legacy MOSignal style metadata and report live name effects precisely."""

add("ClassicSourceSignalLabels98.cs")
owner = "ClassicSourceTrackside98.cs"
edit(owner, '''    internal static class RawTrackside
''', '''    internal static partial class RawTrackside
''')
edit(owner, '''                    isSignal && (field is "signals" or "lights" or "overlap" || SignalFlags.Contains(field)))
''', '''                    isSignal && (field is "signals" or "lights" or "overlap" || SignalFlags.Contains(field) || IsSignalLabelField98(field)))
''')
edit(owner, '''            float offset = Number(config.GetValueOrDefault("trackside"), "trackside");
''', '''            if (isSignal) ValidateSignalLabelStyle98(config, binary);
            float offset = Number(config.GetValueOrDefault("trackside"), "trackside");
''')
edit(owner, '''            foreach (var point in attachments ?? [])
            {
                int index = point.Name.StartsWith("a.light", StringComparison.OrdinalIgnoreCase)
''', '''            foreach (var point in attachments ?? [])
            {
                RefuseActiveSignalName98(point.Name);
                int index = point.Name.StartsWith("a.light", StringComparison.OrdinalIgnoreCase)
''')
