"""Route prepared native captures through the existing Windows Import inbox and Android document picker."""

add("PartitionedNativeProfileImports98.Archive.cs")

edit('AndroidLocalContentRestart98.cs', r'''            if (!Directory.Exists(Path.Combine(userData, "editing", "kuid-inbox")) && !Directory.Exists(removals)) return;
            string legacy =''',
    r'''            if (!Directory.Exists(Path.Combine(userData, "editing", "kuid-inbox")) && !Directory.Exists(removals)) return;
            if (!applyAndroidRemovals)
                PartitionedNativeProfileImports98.QueueWindowsDropInputs(state);
            string legacy =''')

edit('TrainzLabWindow.Browser93.cs', r'''            using var folder = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(inbox) { UseShellExecute = true });''',
    r'''            using var folder = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(inbox) { UseShellExecute = true });
            _importedStatus98 = "Copy a .tlkuid package, prepared profile ZIP or prepared profile folder here. Restart TrainzLab.";''')
