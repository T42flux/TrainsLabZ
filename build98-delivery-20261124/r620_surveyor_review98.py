"""Supplier edits added with wq.py."""

edit('SurveyorEditorDesktop.Tools96.cs', r'''    private void BeginNumber96(string com) { EndTextEntry96Number(); var t = Text90("value96:" + com); t.Clear(); t.InsertText(NumberText96(com).TrimEnd('%')); _textFocus90 = "value96:" + com; }
    private void EndTextEntry96Number()
    {
        if (_textFocus90 is not { } field || !field.StartsWith("value96:", StringComparison.Ordinal)) return;''',
    r'''    private bool _numberEdited96;

    private void BeginNumber96(string com)
    {
        EndTextEntry96Number();
        string field = "value96:" + com;
        var text = Text90(field);
        text.Clear();
        text.InsertText(NumberText96(com).TrimEnd('%'));
        _textFocus90 = field;
        _numberEdited96 = false;
    }

    private void EndTextEntry96Number()
    {
        // Formatting the value for display must preserve the exact tool setting
        // when the player opens and closes the well without editing it.
        if (!_numberEdited96 || _textFocus90 is not { } field ||
            !field.StartsWith("value96:", StringComparison.Ordinal)) return;''')

edit('SurveyorEditorDesktop.Ui90.cs', r'''        if (Text90(field).InsertText(actualComposedText))
            UpdatePaletteTypeahead98(field);''',
    r'''        if (Text90(field).InsertText(actualComposedText))
        {
            if (field.StartsWith("value96:", StringComparison.Ordinal)) _numberEdited96 = true;
            UpdatePaletteTypeahead98(field);
        }''')

edit('SurveyorEditorDesktop.Ui90.cs', r'''        var text = Text90(field);
        text.ApplySourceKey(sourceKey,sourceFlags);
        if (text.LastNotification == 0x6c) UpdatePaletteTypeahead98(field);''',
    r'''        var text = Text90(field);
        int previousLength = text.ByteLength;
        text.ApplySourceKey(sourceKey,sourceFlags);
        if (text.ByteLength != previousLength && field.StartsWith("value96:", StringComparison.Ordinal))
            _numberEdited96 = true;
        if (text.LastNotification == 0x6c) UpdatePaletteTypeahead98(field);''')
