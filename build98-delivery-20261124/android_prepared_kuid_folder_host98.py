"""Add the read-only Android document-tree option after the existing picker."""

import json
from pathlib import Path


def apply_android_prepared_kuid_folder_host98(output, desktop):
    manifest = json.loads((desktop / "sources.json").read_text(encoding="utf-8-sig"))
    if not any(row["logical"].endswith("/PreparedKuidFolderIntake98.cs") for row in manifest["sources"]):
        return
    route_folders = any(row["logical"].endswith("/SurveyorAuthoringStore93.LocalRouteFolder98.cs")
                        for row in manifest["sources"])
    native_profiles = any(row["logical"].endswith("/PartitionedNativeProfileImports98.cs")
                          for row in manifest["sources"])
    native_profile_archives = any(row["logical"].endswith("/PartitionedNativeProfileImports98.Archive.cs")
                                  for row in manifest["sources"])
    prepared_maps = any(row["logical"].endswith("/PreparedLegacyMapImports98.cs")
                        for row in manifest["sources"])
    prepared_scenes = any(row["logical"].endswith("/PreparedRuntimeScenes98.cs")
                          for row in manifest["sources"])
    path = output / "files/src/Game/Android/ShellApp/AndroidShellActivity.cs"
    text = path.read_text(encoding="utf-8-sig")

    def replace(before, after):
        nonlocal text
        if text.count(before) != 1:
            raise ValueError(f"Android prepared KUID folder anchor differs: {before!r}")
        text = text.replace(before, after, 1)

    replace('        _localKuidPickerPending98 = state?.GetBoolean(LocalKuidPickerState98) == true;',
            '''        _localKuidPickerPending98 = state?.GetBoolean(LocalKuidPickerState98) == true;
        _localKuidFolderPending98 = state?.GetBoolean(LocalKuidFolderState98) == true;''')
    replace('        outState.PutBoolean(LocalKuidPickerState98, _localKuidPickerPending98);',
            '''        outState.PutBoolean(LocalKuidPickerState98, _localKuidPickerPending98);
        outState.PutBoolean(LocalKuidFolderState98, _localKuidFolderPending98);''')
    replace('''        if (requestCode == LocalKuidPickerRequest98)
        {
            FinishLocalKuidPicker98(resultCode, data);''', '''        if (requestCode is LocalKuidPickerRequest98 or LocalKuidFolderRequest98)
        {
            FinishLocalKuidPicker98(resultCode, data, requestCode == LocalKuidFolderRequest98);''')
    replace('''    private bool _localKuidPickerPending98, _localKuidCopying98;

    private void OpenLocalKuidPicker98()
    {
        if (_destroyed || _view is null || _localKuidPickerPending98 || _localKuidCopying98) return;
        try
        {
            using var picker = new Intent(Intent.ActionOpenDocument);
            picker.AddCategory(Intent.CategoryOpenable);
            picker.SetType("*/*");
            _localKuidPickerPending98 = true;
            Toast.MakeText(this, "Choose a .tlkuid asset package", ToastLength.Short)?.Show();
            StartActivityForResult(picker, LocalKuidPickerRequest98);''',
            '''    private const int LocalKuidFolderRequest98 = 0x4983;
    private const string LocalKuidFolderState98 = "trainz.local-kuid-folder";
    private bool _localKuidPickerPending98, _localKuidFolderPending98, _localKuidCopying98;

    private void OpenLocalKuidPicker98()
    {
        if (_destroyed || _view is null || _localKuidPickerPending98 || _localKuidFolderPending98 || _localKuidCopying98) return;
        using var choices = new AlertDialog.Builder(this);
        choices.SetTitle("Import local content");
        choices.SetItems(new[] { "Asset package (.tlkuid)", "Prepared folder (package.json)" },
            (sender, choice) => OpenLocalKuidSource98(choice.Which == 1));
        choices.Show();
    }

    private void OpenLocalKuidSource98(bool folder)
    {
        if (_destroyed || _view is null || _localKuidPickerPending98 || _localKuidFolderPending98 || _localKuidCopying98) return;
        try
        {
            using var picker = new Intent(folder ? Intent.ActionOpenDocumentTree : Intent.ActionOpenDocument);
            picker.AddFlags(ActivityFlags.GrantReadUriPermission);
            if (!folder)
            {
                picker.AddCategory(Intent.CategoryOpenable);
                picker.SetType("*/*");
            }
            _localKuidFolderPending98 = folder;
            _localKuidPickerPending98 = !folder;
            StartActivityForResult(picker, folder ? LocalKuidFolderRequest98 : LocalKuidPickerRequest98);''')
    replace('''            _localKuidPickerPending98 = false;
            ShowLocalKuidPickerFailure98(error);''',
            '''            _localKuidPickerPending98 = false;
            _localKuidFolderPending98 = false;
            ShowLocalKuidPickerFailure98(error);''')
    replace('''    private async void FinishLocalKuidPicker98(Result result, Intent? data)
    {
        if (!_localKuidPickerPending98 || _destroyed) return;
        _localKuidPickerPending98 = false;''', '''    private async void FinishLocalKuidPicker98(Result result, Intent? data, bool folder)
    {
        if (_destroyed || !(folder ? _localKuidFolderPending98 : _localKuidPickerPending98)) return;
        _localKuidFolderPending98 = false;
        _localKuidPickerPending98 = false;''')
    replace('''            await Task.Run(() => CopyLocalKuidDocument98(uri, token), token);''',
            '''            await Task.Run(() =>
            {
                if (folder) CopyPreparedKuidFolder98(uri, token);
                else CopyLocalKuidDocument98(uri, token);
            }, token);''')
    replace('''    private void CopyLocalKuidDocument98(global::Android.Net.Uri uri, CancellationToken cancellation)''',
            '''    private void CopyPreparedKuidFolder98(global::Android.Net.Uri uri, CancellationToken cancellation)
    {
        if (uri.Scheme != ContentResolver.SchemeContent)
            throw new InvalidDataException("The folder picker did not supply a document tree.");
        var resolver = ContentResolver ?? throw new IOException("The document provider is unavailable.");
        string rootId = global::Android.Provider.DocumentsContract.GetTreeDocumentId(uri)
            ?? throw new IOException("The prepared folder is unavailable.");
        string userData = Path.Combine(FilesDir?.AbsolutePath ?? throw new IOException("No application data folder."), "UserData");
        const string directoryMime = "vnd.android.document/directory";
        var children = new Dictionary<string, Dictionary<string, (string Name, string Id, string Mime)?>>(StringComparer.Ordinal);
        int listed = 0;

        Stream? OpenMember(string path)
        {
            string id = rootId;
            string[] parts = path.Split('/');
            for (int part = 0; part < parts.Length; part++)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!children.TryGetValue(id, out var entries))
                {
                    using var childUri = global::Android.Provider.DocumentsContract.BuildChildDocumentsUriUsingTree(uri, id);
                    using var cursor = resolver.Query(childUri, new[] { "document_id", "_display_name", "mime_type" },
                        null, null, null) ?? throw new IOException("The selected folder cannot be listed.");
                    entries = new(StringComparer.OrdinalIgnoreCase);
                    while (cursor.MoveToNext())
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (++listed > 32768) throw new InvalidDataException("The prepared folder has too many document entries.");
                        string? name = cursor.GetString(1);
                        string? childId = cursor.GetString(0);
                        string? mime = cursor.GetString(2);
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(childId) || string.IsNullOrEmpty(mime)) continue;
                        if (!entries.TryAdd(name, (name, childId, mime))) entries[name] = null;
                    }
                    children.Add(id, entries);
                }
                if (!entries.TryGetValue(parts[part], out var match)) return null;
                if (match is not { } node) throw new InvalidDataException($"Ambiguous prepared member {path}.");
                if (node.Name != parts[part] || (node.Mime == directoryMime) != (part < parts.Length - 1))
                    throw new InvalidDataException($"Unexpected prepared member {path}.");
                id = node.Id;
            }
            using var document = global::Android.Provider.DocumentsContract.BuildDocumentUriUsingTree(uri, id);
            return resolver.OpenInputStream(document);
        }

        TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);
    }

    private void CopyLocalKuidDocument98(global::Android.Net.Uri uri, CancellationToken cancellation)''')
    if route_folders:
        replace('Prepared folder (package.json)', 'Prepared asset or Surveyor export folder')
        replace('Asset package queued. Restart TrainzLab to install it.', 'Local content queued. Restart TrainzLab to install it.')
        replace('Could not queue the asset package. ', 'Could not queue the local content. ')
        replace('        TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);',
                '''        using var routeManifest = OpenMember("surveyor93.json");
        if (routeManifest is not null)
        {
            TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorAuthoringStore93.QueueLocalRouteFolder98(
                userData, routeManifest, OpenMember, cancellation);
        }
        else
        {
            TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);
        }''')
    if native_profiles:
        replace('Prepared asset or Surveyor export folder', 'Prepared asset, route or session folder')
        replace('''        else
        {
            TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);
        }
    }

    private void CopyLocalKuidDocument98''', '''        else
        {
            using var capture = OpenMember(TrainzLab.Engine.PartitionedNativeProfileImports98.CaptureName);
            if (capture is not null)
                TrainzLab.Engine.PartitionedNativeProfileImports98.QueueFolder(userData, capture, OpenMember, cancellation);
            else
                TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);
        }
    }

    private void CopyLocalKuidDocument98''')
    if native_profile_archives:
        replace('Asset package (.tlkuid)', 'Asset package (.tlkuid) or profile ZIP')
        replace('''        string folder = FilesDir?.AbsolutePath ?? throw new IOException("No application data folder.");
        foreach (string component''', '''        string folder = FilesDir?.AbsolutePath ?? throw new IOException("No application data folder.");
        string userData = Path.Combine(folder, "UserData");
        foreach (string component''')
        replace('            File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);',
                '''            if (!TrainzLab.Engine.PartitionedNativeProfileImports98.TryQueueArchive(userData, temporary, cancellation))
                File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);''')
    if prepared_maps:
        replace('Asset package (.tlkuid) or profile ZIP', 'Asset package (.tlkuid), map or profile ZIP')
        replace('Prepared asset, route or session folder', 'Prepared asset, map, route or session folder')
        replace('''            else
                TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);''',
                '''            else
            {
                using var preparedMap = OpenMember(TrainzLab.Engine.PreparedLegacyMapImports98.ReceiptName);
                if (preparedMap is null ||
                    !TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueFolder(userData, preparedMap, OpenMember, cancellation))
                    TrainzLab.Assets.AssetLoader.QueuePreparedLocalKuidFolder98(userData, OpenMember, cancellation);
            }''')
        replace('''            if (!TrainzLab.Engine.PartitionedNativeProfileImports98.TryQueueArchive(userData, temporary, cancellation))
                File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);''',
                '''            if (!TrainzLab.Engine.PartitionedNativeProfileImports98.TryQueueArchive(userData, temporary, cancellation) &&
                !TrainzLab.Engine.PreparedLegacyMapImports98.TryQueueArchive(userData, temporary, cancellation))
                File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);''')
    if prepared_scenes:
        replace('Prepared asset, map, route or session folder', 'Prepared asset, map, scene, route or session folder')
        replace('        using var routeManifest = OpenMember("surveyor93.json");',
                '''        using var preparedScene = OpenMember(TrainzLab.Engine.PreparedRuntimeScenes98.ReceiptName);
        if (preparedScene is not null &&
            TrainzLab.Engine.PreparedRuntimeScenes98.TryQueueFolder(userData, preparedScene, OpenMember, cancellation))
            return;
        using var routeManifest = OpenMember("surveyor93.json");''')
        replace('''            await Task.Run(() => TrainzLab.Assets.AssetLoader.ApplyAndroidLocalContentAtStartup98(deployment.AssetRoot, userData), token);
            if (_destroyed''', '''            await Task.Run(() => TrainzLab.Assets.AssetLoader.ApplyAndroidLocalContentAtStartup98(deployment.AssetRoot, userData), token);
            string runtimeAssets = await Task.Run(() => TrainzLab.Engine.PreparedRuntimeScenes98.Resolve(deployment.AssetRoot, userData), token);
            if (_destroyed''')
        replace('AssetsDir=deployment.AssetRoot,', 'AssetsDir=runtimeAssets,')
        if any(row["logical"].endswith("/PreparedRuntimeSceneCompanions98.cs") for row in manifest["sources"]):
            replace('''            await Task.Run(() => TrainzLab.Assets.AssetLoader.ApplyAndroidLocalContentAtStartup98(deployment.AssetRoot, userData), token);
            string runtimeAssets = await Task.Run(() => TrainzLab.Engine.PreparedRuntimeScenes98.Resolve(deployment.AssetRoot, userData), token);''',
                    '''            string runtimeAssets = await Task.Run(() => TrainzLab.Engine.PreparedRuntimeScenes98.Resolve(deployment.AssetRoot, userData), token);
            await Task.Run(() => TrainzLab.Assets.AssetLoader.ApplyAndroidLocalContentAtStartup98(runtimeAssets, userData), token);''')
    if any(row["logical"].endswith("/LocalKuidPackages98.cs") and
           "ValidatePreparedLocalKuidDocument98(" in Path(row["source"]).read_text(encoding="utf-8-sig")
           for row in manifest["sources"]):
        replace('                File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);',
                '''            {
                TrainzLab.Assets.AssetLoader.ValidatePreparedLocalKuidDocument98(temporary, cancellation);
                File.Move(temporary, name + TrainzLab.Assets.LocalKuidPackage98.Extension);
            }''')
    path.write_text(text, encoding="utf-8")
