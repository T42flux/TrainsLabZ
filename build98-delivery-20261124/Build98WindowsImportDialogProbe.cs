using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine;

internal static class Build98WindowsImportDialogProbe
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly FrameEventArgs Frame = new(1d / 30d);
    private static readonly string[] Starter = ["hash-01", "hash-02", "hash-03", "hash-04", "hash-05"];

    public static int Main(string[] args)
    {
        string stage = Required("BUILD93_PAYLOAD");
        string stock = Environment.GetEnvironmentVariable("B98_DIALOG_STOCK") ?? stage;
        string state = Required("B98_DIALOG_STATE");
        string output = args[1];
        Directory.CreateDirectory(output);
        string editing = Path.Combine(state, "UserData", "editing");
        string buckets = Path.Combine(editing, "hash-buckets");
        string inbox = Path.Combine(editing, "kuid-inbox");
        bool folderOnly = Environment.GetEnvironmentVariable("B98_DIALOG_FOLDER_ONLY") == "1";
        string? file = folderOnly ? null : Path.GetFullPath(Required("B98_DIALOG_ARCHIVE"));
        string? sourceFolder = folderOnly ? null : Path.GetFullPath(Required("B98_DIALOG_BUCKET"));
        var checks = new List<string>();
        string step = "Open Imported Content";
        Exception? failure = null;
        TrainzLabWindow? game = null;
        try
        {
            Require(!Directory.Exists(state), "Use a fresh private player state.");
            AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", stock + Path.DirectorySeparatorChar);
            _ = NativeLibrary.Load(Path.Combine(stock, "runtimes", "win-x64", "native", "glfw3.dll"));
            game = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = Path.Combine(stock, "TrainzResources"), StateDir = state, LogDir = Path.Combine(output, "logs"),
                ShellMode = true, Hidden = true, ShellWidth = 1080, ShellHeight = 670,
            });
            game.Title += " - Import dialog check " + Environment.ProcessId;
            nint owner = FindWindow(null, game.Title);
            Require(Owned(owner) && SystemParametersInfoW(48, 0, out _, 0), "Cannot locate the test window.");
            SystemParametersInfoW(48, 0, out var desk, 0);
            int width = Math.Min(1080, (desk.Right - desk.Left) / 2 - 24);
            Require(SetWindowPos(owner, 0, desk.Right - width - 12, desk.Top + 36, width,
                Math.Min(670, desk.Bottom - desk.Top - 80), 0x54), "Cannot show the test window.");
            game.Context.MakeCurrent();
            Call(game, "OnLoad");
            Call(game, "ShellFocusChanged", true, false);
            void Pump()
            {
                GLFW.PollEvents();
                if (Get(game, "_shellFocus") is false) Call(game, "ShellFocusChanged", true, false);
                Call(game, "OnUpdateFrame", Frame);
                Call(game, "OnRenderFrame", Frame);
                Thread.Sleep(5);
            }
            bool HasControl(string id)
            {
                Call(game, "LayoutShellControls");
                var ui = ((IEnumerable)Get(game, "_shellControls")!).Cast<object>();
                return ui.Any(button => Equals(Get(button, "Id"), id) && Get(button, "Enabled") is true);
            }
            void Click(string id)
            {
                Require(HasControl(id), "Missing enabled control " + id);
                Call(game, "ShellSyntheticClick", id);
            }
            void Select(string control, string title, string? selection)
            {
                var action = Task.Run(() => NativeSelection(title, owner, selection));
                Click(control);
                var timer = Stopwatch.StartNew();
                while (!action.IsCompleted || Get(game, "_importedWindowsImport98") is not null)
                {
                    if (timer.Elapsed > TimeSpan.FromSeconds(18))
                        throw new TimeoutException("Picker completion. " + Get(game, "_importedStatus98"));
                    Pump();
                }
                action.GetAwaiter().GetResult();
                string status = Get(game, "_importedStatus98")?.ToString() ?? "";
                if (selection is not null)
                    Require(status.Contains("Restart TrainzLab", StringComparison.Ordinal), "Unexpected picker status: " + status);
                checks.Add(step);
            }
            Pump();
            Click("main-content");
            var opening = Stopwatch.StartNew();
            while (!Equals(Get(game, "ImportedPageActive98"), true))
            {
                if (opening.Elapsed > TimeSpan.FromSeconds(8))
                    throw new TimeoutException("Imported Content did not open. " + Get(game, "_shellMessage"));
                Pump();
            }
            if (folderOnly)
            {
                step = "Imported Content offers folder import and no file action";
                Require(HasControl("imported98-import-folder") && !HasControl("imported98-import"),
                    "Expected a folder action with no file action.");
                checks.Add(step);
            }
            else if (file is not null)
            {
                step = "Open and cancel the actual Windows file picker";
                Select("imported98-import", "Import asset file", null);
                Require(!Directory.Exists(inbox) || !Directory.EnumerateFileSystemEntries(inbox).Any(),
                    "Cancel added an inbox entry.");
                step = "Select the exact original CDP through the Windows file picker";
                Select("imported98-import", "Import asset file", file);
                Require(Hash(Path.Combine(inbox, Path.GetFileName(file))) == Hash(file), "The queued archive differs from the original.");
            }
            step = "Open the Windows folder picker and initialize exactly five empty buckets";
            Select("imported98-import-folder", folderOnly ? "Import KUID or hash folder" : "Import asset folder", null);
            Require(Directory.GetDirectories(buckets).Select(Path.GetFileName).Order().SequenceEqual(Starter) &&
                Directory.GetDirectories(buckets).All(path => !Directory.EnumerateFileSystemEntries(path).Any()),
                "Expected only five empty starter buckets.");
            if (sourceFolder is not null)
            {
                string custom = Path.Combine(buckets, "hash-af");
                var members = Directory.GetFiles(sourceFolder, "*", SearchOption.AllDirectories)
                    .ToDictionary(path => Path.GetRelativePath(sourceFolder, path), Hash);
                foreach (string member in members.Keys)
                {
                    string destination = Path.Combine(custom, member);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(Path.Combine(sourceFolder, member), destination);
                }
                step = "Select a custom hash bucket through the Windows folder picker";
                Select("imported98-import-folder", "Import asset folder", custom);
                Require(members.Count > 0 && members.All(member => Hash(Path.Combine(inbox, "hash-af", member.Key)) == member.Value &&
                    Hash(Path.Combine(custom, member.Key)) == member.Value), "The queued bucket changed the original data.");
            }
        }
        catch (Exception error)
        {
            failure = error;
            Console.Error.WriteLine(error);
        }
        finally
        {
            if (game is not null)
            {
                try { game.Dispose(); }
                catch (Exception error) { failure ??= error; }
            }
        }
        File.WriteAllText(Path.Combine(output, "picker-result.json"), JsonSerializer.Serialize(new
        {
            passed = failure is null, stage, stock, assembly = Hash(typeof(TrainzLabWindow).Assembly.Location),
            step, checks, error = failure?.ToString(),
        }, new JsonSerializerOptions { WriteIndented = true }));
        return failure is null ? 0 : 1;
    }

    private static void NativeSelection(string title, nint owner, string? path)
    {
        var timer = Stopwatch.StartNew();
        nint dialog;
        do
        {
            dialog = FindWindow("#32770", title);
            if (Owned(dialog)) break;
            if (timer.Elapsed > TimeSpan.FromSeconds(12)) throw new TimeoutException("No test-process dialog titled " + title);
            Thread.Sleep(25);
        } while (true);
        nint actualOwner = GetWindow(dialog, 4);
        Require(actualOwner == owner || actualOwner == 0, "The dialog belongs to a different owner.");
        if (path is null) { PostMessage(dialog, 0x111, 2, GetDlgItem(dialog, 2)); return; }
        var ids = new List<string>();
        nint edit = 0;
        EnumChildWindows(dialog, (child, _) =>
        {
            int id = GetDlgCtrlID(child);
            var buffer = new char[96];
            string cls = new(buffer, 0, GetClassName(child, buffer, buffer.Length));
            ids.Add(cls + "/" + id);
            if (cls == "Edit" && (id == 1148 || GetDlgCtrlID(GetParent(child)) == 1148 ||
                GetDlgCtrlID(GetParent(GetParent(child))) == 1148))
                edit = child;
            return true;
        }, 0);
        if (edit == 0)
        {
            PostMessage(dialog, 0x111, 2, GetDlgItem(dialog, 2));
            throw new InvalidDataException("Cannot locate the path edit. " + string.Join(", ", ids));
        }
        Require(SendMessage(edit, 0x000c, 0, path) != 0, "Cannot enter the selected path.");
        nint ok = GetDlgItem(dialog, 1);
        Require(ok != 0 && PostMessage(ok, 0x00f5, 0, 0), "Cannot submit the selection.");
    }

    private static bool Owned(nint hwnd) => hwnd != 0 && GetWindowThreadProcessId(hwnd, out uint pid) != 0 &&
        pid == Environment.ProcessId;
    private static object? Get(object obj, string name) => obj.GetType().GetField(name, Members)?.GetValue(obj) ??
        obj.GetType().GetProperty(name, Members)?.GetValue(obj);
    private static object? Call(object obj, string name, params object?[] args) =>
        obj.GetType().GetMethods(Members).Single(method => method.Name == name &&
            method.GetParameters().Length == args.Length).Invoke(obj, args);
    private static string Required(string name) => Environment.GetEnvironmentVariable(name) ?? throw new ArgumentException(name);
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    private static string Hash(string file)
    {
        using var input = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WorkArea { public int Left, Top, Right, Bottom; }
    private delegate bool EnumWindow(nint window, nint parameter);
    [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string? cls, string title);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint process);
    [DllImport("user32.dll")] private static extern bool SystemParametersInfoW(uint action, uint parameter, out WorkArea rect, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll")] private static extern nint GetParent(nint hwnd);
    [DllImport("user32.dll")] private static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("user32.dll")] private static extern int GetDlgCtrlID(nint hwnd);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(nint hwnd, EnumWindow callback, nint parameter);
    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hwnd, [Out] char[] name, int count);
    [DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode)]
    private static extern nint SendMessage(nint hwnd, uint message, nint wParam, string lParam);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);
}
