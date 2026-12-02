using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class WindowsLocalImportSelection98
{
    private const int Cancelled = unchecked((int)0x800704C7);
    private const uint PickFolders = 0x20, ForceFileSystem = 0x40;
    private static readonly Guid FileOpenDialogClass = new("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");

    [SupportedOSPlatform("windows")]
    internal static Task<string?> PickAndStage(string? state, nint owner, bool folder)
    {
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var picker = new Thread(() =>
        {
            try
            {
                string? startingFolder = folder ? PlayerDataLayout98.ClassicHashWorkspace98(state) : null;
                string? selected = Pick(owner, folder, startingFolder);
                completion.SetResult(selected is null ? null : StageSelection(state, selected));
            }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true, Name = "Import Content picker" };
        picker.SetApartmentState(ApartmentState.STA);
        picker.Start();
        return completion.Task;
    }

    [SupportedOSPlatform("windows")]
    private static string? Pick(nint owner, bool folder, string? startingFolder)
    {
        var dialog = (IFileDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(FileOpenDialogClass, throwOnError: true)!)!;
        try
        {
            dialog.GetOptions(out uint options);
            dialog.SetOptions(options | ForceFileSystem | (folder ? PickFolders : 0));
            dialog.SetTitle(folder ? "Import asset folder" : "Import asset file");
            dialog.SetOkButtonLabel("Import");
            if (startingFolder is not null)
            {
                Guid shellItem = typeof(IShellItem).GUID;
                int hr = SHCreateItemFromParsingName(startingFolder, 0, in shellItem, out nint defaultFolder);
                if (hr >= 0)
                {
                    try { dialog.SetDefaultFolder(defaultFolder); }
                    finally { Marshal.Release(defaultFolder); }
                }
            }
            if (!folder)
                dialog.SetFileTypes(1, [new() { Name = "Trainz asset files", Pattern = "*.cdp;*.cdp2;*.tlkuid;*.zip;*.chump" }]);
            int result = dialog.Show(owner);
            if (result == Cancelled) return null;
            Marshal.ThrowExceptionForHR(result);
            dialog.GetResult(out var item);
            try
            {
                item.GetDisplayName(0x80058000, out nint path);
                try { return Marshal.PtrToStringUni(path) ?? throw new InvalidDataException("The selection has no file path."); }
                finally { Marshal.FreeCoTaskMem(path); }
            }
            finally { Marshal.ReleaseComObject(item); }
        }
        finally { Marshal.ReleaseComObject(dialog); }
    }

    internal static string StageSelection(string? state, string selected)
    {
        string source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(selected));
        UserSessionRegistry93.NoLinks(source);
        string name = Path.GetFileName(source);
        bool folder = Directory.Exists(source);
        if (name.Length == 0 || !folder && (!File.Exists(source) || !IsArchive(source)))
            throw new InvalidDataException("Choose a Trainz asset file, an asset folder or a hash folder.");
        bool scene = folder && PreparedRuntimeScenes98.IsWindowsSceneDrop98(source);
        bool prepared = scene || folder && (File.Exists(Path.Combine(source, "package.json")) ||
            File.Exists(Path.Combine(source, PartitionedNativeProfileImports98.CaptureName)) ||
            File.Exists(Path.Combine(source, PreparedLegacyMapImports98.ReceiptName)));
        if (folder && !prepared && !PartitionedNativeProfileImports98.IsClassicSourceDrop98(source))
            throw new InvalidDataException("This folder contains no supported asset, hash bucket or prepared package.");

        string editing = PlayerDataLayout98.Editing(state);
        string inbox = Path.Combine(editing, "kuid-inbox");
        string destination = Path.Combine(inbox, name);
        if (string.Equals(source, Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
            return name;
        if (folder && IsWithin(source, inbox))
            throw new InvalidDataException("Choose the asset or hash folder inside the selected directory.");
        UserSessionRegistry93.NoLinks(inbox);
        Directory.CreateDirectory(inbox);
        if (File.Exists(destination) || Directory.Exists(destination))
            throw new IOException("An import with this name is already waiting in the inbox.");

        string staging = Path.Combine(editing, ".import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            string copy = Path.Combine(staging, name);
            if (folder)
            {
                Directory.CreateDirectory(copy);
                CopyMembers(source, copy, prepared, scene);
                Directory.Move(copy, destination);
            }
            else
            {
                using (var input = File.OpenRead(source))
                    CopyMember(input, copy, LocalKuidPackage98.MaximumArchiveBytes);
                File.Move(copy, destination);
            }
        }
        finally { Directory.Delete(staging, recursive: true); }
        return name;
    }

    private static void CopyMembers(string source, string destination, bool prepared, bool scene)
    {
        int maximumMembers = scene ? 25_001 : ClassicSourceImports98.MaximumMembers;
        long remaining = prepared ? long.MaxValue : ClassicSourceImports98.MaximumSourceBytes;
        int count = 0;
        foreach (var member in WindowsClassicSourceDrops98.FolderMembers(source))
        {
            if (++count > maximumMembers)
                throw new InvalidDataException("The selected folder contains too many files.");
            using var input = member.Open();
            string target = Path.Combine(destination, member.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            remaining -= CopyMember(input, target, remaining);
        }
        if (count == 0) throw new InvalidDataException("The selected folder is empty.");
    }

    private static long CopyMember(Stream source, string target, long budget)
    {
        long length = source.Length;
        if (length > budget) throw new InvalidDataException("The selected import exceeds the supported size limit.");
        using var copy = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
        source.CopyTo(copy);
        if (copy.Length != length)
            throw new IOException("The selected input changed while it was being copied.");
        return length;
    }

    private static bool IsWithin(string root, string path)
    {
        string relative = Path.GetRelativePath(root, path);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static bool IsArchive(string path) => Path.GetExtension(path).ToLowerInvariant()
        is ".cdp" or ".cdp2" or ".tlkuid" or ".zip" or ".chump";

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, nint bindContext, in Guid type, out nint item);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FilterSpec
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        [MarshalAs(UnmanagedType.LPWStr)] public string Pattern;
    }

    // IFileDialog inherits IModalWindow.Show. Keep the COM vtable order.
    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileDialog
    {
        [PreserveSig] int Show(nint owner);
        void SetFileTypes(uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] FilterSpec[] types);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(nint events, out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(nint item);
        void SetFolder(nint item);
        void GetFolder(out nint item);
        void GetCurrentSelection(out nint item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName(out nint name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void GetResult(out IShellItem item);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint context, in Guid handler, in Guid type, out nint result);
        void GetParent(out nint parent);
        void GetDisplayName(uint mode, out nint name);
    }
}
