"""Supplier edits added with wq.py."""

edit('PreparedRuntimeScenes98.cs', r'''            Publish(target, pending =>
            {
                foreach (var file in members)
                {
                    if (!file.Relative.Equals(Registry, StringComparison.OrdinalIgnoreCase))
                        LinkOrCopy(file.Info.FullName, Member(pending, file.Relative), store);
                }
                foreach (var file in overlay)
                    LinkOrCopy(file.Value.Source, Member(pending, file.Key), store);
                File.WriteAllText(Member(pending, Registry), json);
                foreach (var descriptor in reboundEditors)
                {
                    string file = Member(pending, descriptor.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    File.WriteAllBytes(file, descriptor.Value);
                }''',
    r'''            Publish(target, pending =>
            {
                var directories = new HashSet<string>(StringComparer.Ordinal) { pending };
                string ViewMember(string relative)
                {
                    string destination = Member(pending, relative);
                    string parent = Path.GetDirectoryName(destination)!;
                    if (directories.Add(parent)) Directory.CreateDirectory(parent);
                    return destination;
                }

                foreach (var file in members)
                {
                    if (!file.Relative.Equals(Registry, StringComparison.OrdinalIgnoreCase))
                        LinkOrCopy(file.Info.FullName, ViewMember(file.Relative), store);
                }
                foreach (var file in overlay)
                    LinkOrCopy(file.Value.Source, ViewMember(file.Key), store);
                File.WriteAllText(Member(pending, Registry), json);
                foreach (var descriptor in reboundEditors)
                    File.WriteAllBytes(ViewMember(descriptor.Key), descriptor.Value);''')

edit('PreparedRuntimeScenes98.cs', r'''    private static void LinkOrCopy(string source, string target, string store)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);''',
    r'''    private static void LinkOrCopy(string source, string target, string store)
    {''')
