"""Supplier edits added with wq.py."""

edit('ClassicScenerySmoke98.cs', r'''        internal sealed record Definition(int Index, string Attachment, string Mode, float[] Color, float[] Accel,
            float Start, float Period, float Rate, float Velocity, float Lifetime, float Minimum, float Maximum, bool Enabled);''',
    r'''        private const int MaximumWindows = 64;

        internal sealed record Definition(int Index, string Attachment, string Mode, float[] Color, float[] Accel,
            float[] Starts, float[] Periods, float Rate, float Velocity, float Lifetime, float Minimum, float Maximum, bool Enabled);''')

edit('ClassicScenerySmoke98.cs', r'''                float[] Values(string tag, int count, float[]? fallback = null)
                {
                    if (parameters[tag] is null && fallback is not null) return fallback;
                    if (parameters[tag] is not JsonArray values || values.Count != count)
                        throw Invalid(name, "requires " + count.ToString(CultureInfo.InvariantCulture) + " value(s) in " + tag);''',
    r'''                float[] Values(string tag, int count, float[]? fallback = null, int maximum = 0)
                {
                    if (parameters[tag] is null && fallback is not null) return fallback;
                    if (parameters[tag] is not JsonArray values || values.Count < count || values.Count > Math.Max(count, maximum))
                        throw Invalid(name, maximum > count ? "invalid authored schedule extent in " + tag :
                            "requires " + count.ToString(CultureInfo.InvariantCulture) + " value(s) in " + tag);''')

edit('ClassicScenerySmoke98.cs', r'''                float start = Values("start", 1, timed ? [0] : null)[0];
                float period = Values("period", 1, timed ? [-1] : null)[0];
                float enabled = Values("enabled", 1, [1])[0];
                definitions.Add(Check(new(index, attachment, mode, color, accel, start, period,''',
    r'''                // Original mode 3 supplies the same omitted start and duration as mode 0.
                var starts = Values("start", 1, [0], timed ? 1 : MaximumWindows);
                var periods = Values("period", 1, [-1], timed ? 1 : MaximumWindows);
                float enabled = Values("enabled", 1, [1])[0];
                definitions.Add(Check(new(index, attachment, mode, color, accel, starts, periods,''')

edit('ClassicScenerySmoke98.cs', r'''                !float.IsFinite(row.Accel[0] * row.Accel[0] + row.Accel[1] * row.Accel[1]) ||
                !float.IsFinite(row.Start) || row.Start < 0 ||
                !float.IsFinite(row.Period) || (row.Mode == "timeofday" ? row.Start >= 1 || row.Period is <= 0 or > 1 :
                    row.Period <= 0 && row.Period != -1) || !float.IsFinite(row.Rate) || row.Rate < 0 ||''',
    r'''                !float.IsFinite(row.Accel[0] * row.Accel[0] + row.Accel[1] * row.Accel[1]) ||
                !float.IsFinite(row.Rate) || row.Rate < 0 ||''')

edit('ClassicScenerySmoke98.cs', r'''                throw Invalid("smoke" + row.Index, "unsupported ordinary timed emitter data");
            return row;
        }''',
    r'''                throw Invalid("smoke" + row.Index, "unsupported ordinary timed emitter data");

            bool day = row.Mode == "timeofday";
            if (row.Starts.Length is < 1 or > MaximumWindows || !day && row.Starts.Length != 1 ||
                row.Periods.Length != row.Starts.Length)
                throw Invalid("smoke" + row.Index, "unsupported schedule pairing");
            for (int i = 0; i < row.Starts.Length; i++)
            {
                float start = row.Starts[i], period = row.Periods[i];
                if (!float.IsFinite(start) || !float.IsFinite(period) || start < 0 ||
                    day && (start >= 1 || period > 1) || period < 0 && period != -1 || !day && period == 0 ||
                    i > 0 && (start <= row.Starts[i - 1] || row.Periods[i - 1] < 0 ||
                        start < row.Starts[i - 1] + row.Periods[i - 1]))
                    throw Invalid("smoke" + row.Index, "expected ordered, disjoint authored schedule windows");
            }
            return row;
        }''')

edit('ClassicScenerySmoke98.cs', r'''                return new { index = row.Index, attachment = row.Attachment, mode = row.Mode,
                    color = row.Color, accel = row.Accel, start = row.Start, period = row.Period, rate = row.Rate,''',
    r'''                // Keep the same scalar descriptor for previously supported emitters.
                object Schedule(float[] values) => values.Length == 1 ? (object)values[0] : values;
                return new { index = row.Index, attachment = row.Attachment, mode = row.Mode,
                    color = row.Color, accel = row.Accel, start = Schedule(row.Starts), period = Schedule(row.Periods), rate = row.Rate,''')

edit('ClassicScenerySmoke98.cs', r'''                var definition = Check(new(row.GetProperty("index").GetInt32(), row.GetProperty("attachment").GetString() ?? "",
                    row.GetProperty("mode").GetString() ?? "", Values("color", 4), Values("accel", 3), Number("start"),
                    Number("period"), Number("rate"), Number("velocity"), Number("lifetime"), Number("minimum"),''',
    r'''                float[] Schedule(string name)
                {
                    var values = row.GetProperty(name);
                    if (values.ValueKind == JsonValueKind.Number) return [values.GetSingle()];
                    if (values.ValueKind != JsonValueKind.Array || values.GetArrayLength() is < 1 or > MaximumWindows)
                        throw Invalid("smoke", "invalid installed " + name);
                    return values.EnumerateArray().Select(value => value.GetSingle()).ToArray();
                }
                var definition = Check(new(row.GetProperty("index").GetInt32(), row.GetProperty("attachment").GetString() ?? "",
                    row.GetProperty("mode").GetString() ?? "", Values("color", 4), Values("accel", 3), Schedule("start"),
                    Schedule("period"), Number("rate"), Number("velocity"), Number("lifetime"), Number("minimum"),''')

edit('ClassicScenerySmoke98.cs', r'''                    new(accel[0], accel[1], accel[2]), new(.2f, .2f, 1), 0, 20, [definition.Start], [definition.Period],''',
    r'''                    new(accel[0], accel[1], accel[2]), new(.2f, .2f, 1), 0, 20, definition.Starts, definition.Periods,''')

edit('PlacedSceneryPfxCatalog27.cs', r'''        if(!double.IsFinite(nativeDayFraction))throw new ArgumentOutOfRangeException(nameof(nativeDayFraction));double phase=emitter.Mode=="timeofday"?nativeDayFraction-Math.Floor(nativeDayFraction):nativeDayFraction;int active=-1;
        for(int i=0;i<emitter.Start.Length;i++){double distance=phase-emitter.Start[i];if(distance<0&&emitter.Mode=="timeofday")distance+=1;float period=emitter.Period[Math.Min(i,emitter.Period.Length-1)];if(distance>=0&&(period<0||distance<period))active=i;}return active;''',
    r'''        if (!double.IsFinite(nativeDayFraction)) throw new ArgumentOutOfRangeException(nameof(nativeDayFraction));
        // ANG1 0x275d28 folds the biased clock and then picks the newest
        // start. A period crossing one does not create another segment.
        float phase = Math.Max(0, (float)nativeDayFraction);
        if (emitter.Mode == "timeofday" && phase > 1f) phase %= 1f;
        for (int i = emitter.Start.Length - 1; i >= 0; i--)
        {
            float start = emitter.Start[i];
            if (phase < start) continue;
            float period = At(emitter.Period, i);
            return period < 0 || phase < start + period ? i : -1;
        }
        return -1;''')

edit('PlacedSceneryPfx27.cs', r'''            int window=PlacedSceneryPfxCatalog27.ActiveWindow(d,d.Mode=="timeofday"?nativeDayFraction+.5:owner.Age);''',
    r'''            int window=PlacedSceneryPfxCatalog27.ActiveWindow(d,d.Mode=="timeofday"?(float)nativeDayFraction+.5f:owner.Age);''')
