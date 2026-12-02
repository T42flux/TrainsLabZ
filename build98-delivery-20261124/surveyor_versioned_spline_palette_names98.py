"""Supplier edits added with wq.py."""

edit('SurveyorEditorDesktop.Original93.cs', r'''        string text=key.ToString();var words=text.Split(':');
        return words.Length>=2&&TrackNames93 is{}names&&names.TryGetValue(words[0]+":"+words[1],out var name)&&!string.IsNullOrWhiteSpace(name)?name:text;''',
    r'''        if (TrackNames93 is { } names)
        {
            string wire = FormattableString.Invariant($"{unchecked((int)key.PackedUser)}:{key.Content}");
            if (names.TryGetValue(wire, out string? exact) && !string.IsNullOrWhiteSpace(exact)) return exact;
            string legacy = FormattableString.Invariant($"{key.User}:{key.Content}");
            if (names.TryGetValue(legacy, out string? unversioned) && !string.IsNullOrWhiteSpace(unversioned)) return unversioned;
        }
        return key.ToString();''')
