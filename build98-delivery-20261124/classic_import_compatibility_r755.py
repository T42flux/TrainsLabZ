"""Correct the Windows folder picker's two shell item bindings."""

edit("WindowsLocalImportSelection98.cs", '''                int hr = SHCreateItemFromParsingName(startingFolder, 0, in shellItem, out nint item);
                if (hr >= 0)
                {
                    try { dialog.SetDefaultFolder(item); }
                    finally { Marshal.Release(item); }
                }''', '''                int hr = SHCreateItemFromParsingName(startingFolder, 0, in shellItem, out nint defaultFolder);
                if (hr >= 0)
                {
                    try { dialog.SetDefaultFolder(defaultFolder); }
                    finally { Marshal.Release(defaultFolder); }
                }''')
