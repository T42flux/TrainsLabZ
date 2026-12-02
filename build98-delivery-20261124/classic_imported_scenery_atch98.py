"""Supplier edits added with wq.py."""

edit('ClassicStaticIm98.cs', r'''            if (length is < 2 or > 64) throw Invalid(name, "Invalid signal lamp attachment name extent");
            var raw = Take((int)length);
            if (raw[^1] != 0 || raw[..^1].Contains((byte)0))
                throw Invalid(name, "Invalid signal lamp attachment name termination");
            return StrictUtf8.GetString(raw[..^1]);''',
    r'''            if (length is < 2 or > 64) throw Invalid(name, "Invalid ATCH name extent");
            // The original ATCH reader (ANG1 native 0x2afc38) reads a
            // counted string. An aligned name may occupy the entire field.
            var raw = Take((int)length);
            int end = raw.IndexOf((byte)0);
            if (end < 0) end = raw.Length;
            else if (end == 0 || raw[end..].IndexOfAnyExcept((byte)0) >= 0)
                throw Invalid(name, "Invalid ATCH name padding");
            return StrictUtf8.GetString(raw[..end]);''')
