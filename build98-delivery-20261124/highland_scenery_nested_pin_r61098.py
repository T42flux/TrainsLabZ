"""Use the same canonical nested member path as the Windows descriptor pins."""

edit("HighlandSavedScenery98.cs",
    '''            string path = Path.Combine(directory, name);
            UserSessionRegistry93.NoLinks(path);''',
    '''            string path = Path.GetFullPath(Path.Combine(directory, name));
            UserSessionRegistry93.NoLinks(path);''')
