"""Limit Imported Content to a single Android folder picker."""


def apply_android_folder_only_import_picker98(output):
    path = output / "files/src/Game/Android/ShellApp/AndroidShellActivity.cs"
    source = path.read_text(encoding="utf-8-sig")

    def replace(before, after):
        nonlocal source
        if source.count(before) != 1:
            raise ValueError(f"Android folder-only picker anchor differs: {before!r}")
        source = source.replace(before, after, 1)

    replace('        _localKuidPickerPending98 = state?.GetBoolean(LocalKuidPickerState98) == true;\n', '')
    replace('        outState.PutBoolean(LocalKuidPickerState98, _localKuidPickerPending98);\n', '')
    start = '    private const int LocalKuidPickerRequest98 = 0x4982;\n'
    end = '    private void CopyPreparedKuidFolder98('
    if source.count(start) != 1 or source.count(end) != 1 or source.index(start) >= source.index(end):
        raise ValueError("Android folder-only picker boundaries differ.")
    replace(source[source.index(start):source.index(end)], '''    private const int LocalKuidFolderRequest98 = 0x4983;
    private const string LocalKuidFolderState98 = "trainz.local-kuid-folder";
    private bool _localKuidFolderPending98, _localKuidCopying98;

    private void OpenLocalKuidPicker98()
    {
        if (_destroyed || _view is null || _localKuidFolderPending98 || _localKuidCopying98) return;
        try
        {
            using var picker = new Intent(Intent.ActionOpenDocumentTree);
            picker.AddFlags(ActivityFlags.GrantReadUriPermission);
            _localKuidFolderPending98 = true;
            StartActivityForResult(picker, LocalKuidFolderRequest98);
        }
        catch (Exception error) when (error is ActivityNotFoundException or global::Java.Lang.SecurityException)
        {
            _localKuidFolderPending98 = false;
            ShowLocalKuidPickerFailure98(error);
        }
    }

    private async void FinishLocalKuidPicker98(Result result, Intent? data)
    {
        if (_destroyed || !_localKuidFolderPending98) return;
        _localKuidFolderPending98 = false;
        if (result != Result.Ok) return;
        if (data?.Data is not { } uri || uri.Scheme != ContentResolver.SchemeContent ||
            !global::Android.Provider.DocumentsContract.IsTreeUri(uri))
        {
            ShowLocalKuidPickerFailure98(new InvalidDataException("Choose a KUID folder or a Trainz hash folder."));
            return;
        }
        _localKuidCopying98 = true;
        try
        {
            var token = _destroy.Token;
            await Task.Run(() => CopyPreparedKuidFolder98(uri, token), token);
            if (!_destroyed)
                Toast.MakeText(this, "Local content queued. Restart TrainzLab to install it.", ToastLength.Long)?.Show();
        }
        catch (System.OperationCanceledException) when (_destroyed) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            global::Java.IO.IOException or global::Java.Lang.SecurityException or global::Java.Lang.IllegalArgumentException)
        {
            if (!_destroyed) ShowLocalKuidPickerFailure98(error);
        }
        finally { _localKuidCopying98 = false; }
    }

''')
    replace('''        if (requestCode is LocalKuidPickerRequest98 or LocalKuidFolderRequest98)
        {
            FinishLocalKuidPicker98(resultCode, data, requestCode == LocalKuidFolderRequest98);''',
        '''        if (requestCode == LocalKuidFolderRequest98)
        {
            FinishLocalKuidPicker98(resultCode, data);''')
    replace('''            bool classic = rootEntries.Keys.Any(name => IsConfig(name) || IsHashBucket(name)) ||
                rootName is not null && IsHashBucket(rootName) ||
                rootEntries.Values.Any(entry => entry is { } node && node.Mime == directoryMime &&
                    ListChildren(node.Id).Keys.Any(IsConfig));''',
        '''            bool classic = rootName is not null && IsHashBucket(rootName) ||
                rootEntries.Values.Any(entry => entry is { } node &&
                    (node.Mime == directoryMime
                        ? IsHashBucket(node.Name) || node.Name.StartsWith("kuid ", StringComparison.OrdinalIgnoreCase) ||
                          node.Name.StartsWith("kuid2 ", StringComparison.OrdinalIgnoreCase)
                        : IsConfig(node.Name))) ||
                rootEntries.Values.Any(entry => entry is { } folder && folder.Mime == directoryMime &&
                    ListChildren(folder.Id).Values.Any(child => child is { } node && node.Mime != directoryMime &&
                        IsConfig(node.Name)));''')
    replace('''                if (ListChildren(rootId).ContainsKey("package.json") || !TryQueueClassicPicker98(TryQueueClassicFolder))
                    TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);''',
        '''                if (ListChildren(rootId).ContainsKey("package.json"))
                    TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);
                else if (!TryQueueClassicPicker98(TryQueueClassicFolder))
                    throw new InvalidDataException("This folder contains no supported asset, hash bucket or prepared package.");''')
    path.write_text(source, encoding="utf-8")
