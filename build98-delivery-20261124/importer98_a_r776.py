"""Supplier edits added with wq.py."""

edit('ClassicScenerySound98.cs', r'''                    if (missing.Count != 0 || declaration.Groups[0].Samples.Length == 0)
                        throw new InvalidDataException("Classic scenery SoundScript is missing its attached recording: " + frame);''',
    r'''                    // ANG1 resolves the sample on first stream read and queues no buffer for
                    // an absent file. Retain the authored frame and the missing-sample record.
                    if (declaration.Groups[0].Samples.Length == 0)
                        throw new InvalidDataException("Classic scenery SoundScript has no attached sample declaration: " + frame);''')

edit('ClassicScenerySound98.cs', r'''                position.Length != 3 || position.Any(value => !float.IsFinite(value)) ||
                sound.GetProperty("missingSamples").GetArrayLength() != 0))''',
    r'''                position.Length != 3 || position.Any(value => !float.IsFinite(value))))''')

edit('ClassicScenerySound98.cs', r'''            if (position is not null && groups[0].Value.GetProperty("samples").EnumerateArray().Any(clip =>
                    !samples.Any(sample => sample.Item1 == clip.GetString())))
                throw new InvalidDataException("Imported rigid scenery SoundScript is missing its declared recording.");''',
    r'''            if (position is not null)
            {
                var present = samples.Select(sample => sample.Item1).ToHashSet(StringComparer.Ordinal);
                var expectedMissing = groups[0].Value.GetProperty("samples").EnumerateArray()
                    .Select(clip => clip.GetString()!).Where(clip => !present.Contains(clip)).ToArray();
                var missing = sound.GetProperty("missingSamples").EnumerateArray().ToArray();
                if (missing.Length != expectedMissing.Length || missing.Where((entry, index) =>
                        entry.GetProperty("group").GetString() != groups[0].Name ||
                        entry.GetProperty("sample").GetString() != expectedMissing[index]).Any())
                    throw new InvalidDataException("Imported rigid scenery SoundScript is missing its declared sample information.");
            }''')
