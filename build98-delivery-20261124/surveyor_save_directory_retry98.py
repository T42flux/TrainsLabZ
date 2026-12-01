"""Retry a transient Windows rename failure without replacing save data."""

edit("SurveyorSaveExport.cs",
     """    public void PublishNewDirectory(string staging,string destination)
    {NoLinkedAncestors(staging);NoLinkedAncestors(Path.GetDirectoryName(Path.GetFullPath(destination))!);if(Exists(destination))throw new IOException("Preserve existing output: "+destination);Directory.Move(staging,destination);}""",
     """    public void PublishNewDirectory(string staging, string destination)
        => MoveNewDirectory98(staging, destination);

    internal static void MoveNewDirectory98(string staging, string destination)
    {
        string parent = Path.GetDirectoryName(Path.GetFullPath(destination))!;
        ReadOnlySpan<int> retryDelayMs = [15, 40, 100, 200];
        for (int attempt = 0; ; attempt++)
        {
            NoLinkedAncestors(staging);
            NoLinkedAncestors(parent);
            if (File.Exists(destination) || Directory.Exists(destination))
                throw new IOException("Preserve existing output: " + destination);
            try
            {
                Directory.Move(staging, destination);
                return;
            }
            catch (Exception error) when (OperatingSystem.IsWindows() && attempt < retryDelayMs.Length &&
                error is (IOException or UnauthorizedAccessException) &&
                unchecked((uint)error.HResult) is (0x80070005 or 0x80070020 or 0x80070021) &&
                Directory.Exists(staging) && !File.Exists(destination) && !Directory.Exists(destination))
            {
                // A transient reader can hold the staged tree open. Keep the
                // verified staging bytes and retry only the same atomic rename.
                Thread.Sleep(retryDelayMs[attempt]);
            }
        }
    }""")

owner = "global::TrainzLab.Engine.Surveyor.SaveIntegration.SurveyorSaveArtifactFileSystem"
for source, old, path in (
    ("SurveyorLocalSaveAs19.cs", "Directory.Move(stage,destination); // commit point, same parent/filesystem", "stage, destination"),
    ("SurveyorAuthoringStore93.cs", "Directory.Move(stage,full);", "stage, full"),
    ("SurveyorNativeRoute.cs", "Directory.Move(stage,full);", "stage, full"),
    ("UserSessionRegistry93.cs", "Directory.Move(stage, destination);", "stage, destination"),
):
    edit(source, old, f"{owner}.MoveNewDirectory98({path});")
