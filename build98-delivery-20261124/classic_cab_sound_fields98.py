"""Read the three original cabin sound fields in source order."""

edit("PreparedClassicSteamCab98.cs", '''            if (tokens.Length == 0) continue;
            if (tokens.Length != 3 || tokens[2].IndexOfAny(['/', '\\\\', ':']) >= 0 ||
                !tokens[2].EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unsupported Classic interior cabin.txt sound record.");''', '''            // ANG1 reads up to three fields from each physical line with %s %s %s.
            if (tokens.Length < 3) continue;
            if (tokens[2].IndexOfAny(['/', '\\\\', ':']) >= 0)
                throw new InvalidDataException("Classic interior cabin.txt sound must refer to a local member.");''')

edit("PreparedClassicSteamCab98.cs", '''            if (!files.TryGetProperty(member, out var hash))''', '''            if (!tokens[2].EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ||
                !files.TryGetProperty(member, out var hash))''')
