"""Retain legacy archive-only inbox copies and unblock loose imports of the same bucket name."""

edit("WindowsClassicSourceDrops98.cs", '''        catch
        {
            // Preserve both copies if a new drop arrived under the same name.
''', '''        catch (InvalidDataException error) when (error.Message == ClassicSourceImports98.PackedHashFolderMessage)
        {
            string retained = Path.ChangeExtension(pending, ".unsupported");
            Directory.Move(pending, retained);
            DebugLog.Add(DebugSeverity.Warning, "local-asset-import",
                name + ": " + error.Message + " Inbox copy kept in " + retained);
            return;
        }
        catch
        {
            // Preserve both copies if a new drop arrived under the same name.
''')
