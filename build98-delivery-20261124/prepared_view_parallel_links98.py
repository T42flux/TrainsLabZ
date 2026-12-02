"""Bound same-drive Windows stock hardlink work while preserving serial copy fallback."""

edit("PreparedRuntimeScenes98.cs", """                foreach (var file in members)
                {
                    if (!file.Relative.Equals(Registry, StringComparison.OrdinalIgnoreCase))
                        LinkOrCopy(file.Info.FullName, ViewMember(file.Relative), store);
                }
                foreach (var file in overlay)""", """                var stockLinks = members
                    .Where(file => !file.Relative.Equals(Registry, StringComparison.OrdinalIgnoreCase))
                    .Select(file => (Source: file.Info.FullName, Target: ViewMember(file.Relative)));
                bool sameDrive = OperatingSystem.IsWindows() && members.Length >= 256 &&
                    string.Equals(Path.GetPathRoot(stock), Path.GetPathRoot(pending), StringComparison.OrdinalIgnoreCase);
                LinkStockMembers(stockLinks, store, sameDrive ? Math.Min(4, Environment.ProcessorCount) : 1);
                foreach (var file in overlay)""")

edit("PreparedRuntimeScenes98.cs", """    private static void LinkOrCopy(string source, string target, string store)
    {
        if (CreateLink(target, source)) return;
        int error = Marshal.GetLastWin32Error();
        if (error != (OperatingSystem.IsWindows() ? 17 : 18))""", """    private static void LinkStockMembers(IEnumerable<(string Source, string Target)> pairs, string store, int workers)
    {
        if (workers == 1)
        {
            foreach (var (source, target) in pairs) LinkOrCopy(source, target, store);
            return;
        }

        // Materialize the validated destinations and create their parents on the owning thread.
        var links = pairs.ToArray();
        var failed = new (int? Error, System.Runtime.ExceptionServices.ExceptionDispatchInfo? Failure)[links.Length];
        Parallel.For(0, links.Length, new ParallelOptions { MaxDegreeOfParallelism = workers }, (index, loop) =>
        {
            var (source, target) = links[index];
            try
            {
                if (CreateLink(target, source)) return;
                int error = Marshal.GetLastWin32Error();
                failed[index].Error = error;
                if (!CrossVolumeLinkError(error)) loop.Break();
            }
            catch (Exception error)
            {
                failed[index].Failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error);
                loop.Break();
            }
        });

        // Revisit failures in stock order. Only the owning thread may touch the shared copy bank.
        for (int index = 0; index < links.Length; index++)
        {
            var (error, failure) = failed[index];
            failure?.Throw();
            if (error is int reason)
                CompleteFailedLink(links[index].Source, links[index].Target, store, reason);
        }
    }

    private static bool CrossVolumeLinkError(int error) => error == (OperatingSystem.IsWindows() ? 17 : 18);

    private static void LinkOrCopy(string source, string target, string store)
    {
        if (!CreateLink(target, source))
            CompleteFailedLink(source, target, store, Marshal.GetLastWin32Error());
    }

    private static void CompleteFailedLink(string source, string target, string store, int error)
    {
        if (!CrossVolumeLinkError(error))""")
