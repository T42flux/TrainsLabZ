"""Resolve prepared KUID inbox dependencies within one admission call."""

packages = "LocalKuidPackages98.cs"

edit(packages,
     '''    private sealed record PortableMember98(ZipArchiveEntry Entry, string Sha256);''',
     '''    private sealed record PortableMember98(ZipArchiveEntry Entry, string Sha256);
    private sealed class PortableDependencyUnavailable98(string message) : IOException(message) { }''')

edit(packages,
     '''                foreach (string package in packages)
                {
                    try
                    {
                        AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground, startup, assets);
                        // The inbox owns this staged copy. Leave the picker source alone.
                        File.Delete(package);
                    }
                    catch (Exception error) when (LocalAddonDataError98(error))
                    {
                        AddPackageFailure98(loaded, Path.GetFileName(package), error);
                    }
                }''',
     '''                while (packages.Length != 0)
                {
                    var deferred = new List<(string Path, PortableDependencyUnavailable98 Error)>();
                    bool admitted = false;
                    foreach (string package in packages)
                    {
                        try
                        {
                            AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground, startup, assets);
                            admitted = true;
                            // The inbox owns this staged copy. Leave the picker source alone.
                            File.Delete(package);
                        }
                        catch (PortableDependencyUnavailable98 error)
                        {
                            deferred.Add((package, error));
                        }
                        catch (Exception error) when (LocalAddonDataError98(error))
                        {
                            AddPackageFailure98(loaded, Path.GetFileName(package), error);
                        }
                    }

                    // Retry only missing dependencies after progress; a missing chain or cycle stays queued.
                    if (!admitted)
                    {
                        foreach (var (path, error) in deferred)
                            AddPackageFailure98(loaded, Path.GetFileName(path), error);
                        break;
                    }
                    packages = deferred.Select(item => item.Path).ToArray();
                }''')

edit(packages,
     '''                    throw new InvalidDataException($"{row.Key} requires {dependency}. Import that dependency first or in the same package.");''',
     '''                    throw new PortableDependencyUnavailable98($"{row.Key} requires {dependency}. Import that dependency first or in the same package.");''')
