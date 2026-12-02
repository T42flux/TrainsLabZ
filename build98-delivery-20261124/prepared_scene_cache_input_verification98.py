"""Authenticate a prepared scene selection even when its sealed receipt is cached."""

owner = "PreparedRuntimeScenes98.cs"
edit(owner, '''        UserSessionRegistry93.NoLinks(target);
        if (!Directory.Exists(target))
        {
            try
            {
                Publish(target, pending =>''', '''        UserSessionRegistry93.NoLinks(target);
        bool inputVerified = false;
        if (!Directory.Exists(target))
        {
            try
            {
                Publish(target, pending =>''')

edit(owner, '''                    _ = ReadPackage(pending);
                    cancellation.ThrowIfCancellationRequested();
                });
            }
            catch (IOException) when (Directory.Exists(target)) { }
        }
        var queued = ReadPackage(target);
        if (queued.Digest != digest || queued.Files.Any(file => HashFile(Member(target, file.Key)) != file.Value))
            throw new InvalidDataException("Queued prepared scene differs from its original receipt.");''', '''                    _ = ReadPackage(pending);
                    cancellation.ThrowIfCancellationRequested();
                    inputVerified = true;
                });
            }
            catch (IOException) when (inputVerified && Directory.Exists(target)) { }
        }
        var queued = ReadPackage(target);
        if (queued.Digest != digest || queued.Files.Any(file => HashFile(Member(target, file.Key)) != file.Value))
            throw new InvalidDataException("Queued prepared scene differs from its original receipt.");
        if (!inputVerified)
        {
            // An explicit selection must authenticate its own bytes before it can reactivate the cache.
            long remaining = archiveMembers is null ? MemberLimit : MemberLimit - bytes.LongLength;
            foreach (var file in queued.Files)
            {
                cancellation.ThrowIfCancellationRequested();
                long limit = Math.Min(remaining, new FileInfo(Member(target, file.Key)).Length);
                using var input = openMember(file.Key) ?? throw new InvalidDataException("Missing prepared scene member: " + file.Key);
                using var hash = SHA256.Create();
                using var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
                long count = CopyBounded(input, sink, limit, cancellation);
                sink.FlushFinalBlock();
                if (!Convert.ToHexString(hash.Hash!).Equals(file.Value, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Prepared scene file differs from its receipt: " + file.Key);
                if (archiveMembers is not null) remaining -= count;
            }
        }''')

edit(owner, '''    private static void CopyBounded(Stream source, Stream destination, long limit, CancellationToken cancellation)''',
     '''    private static long CopyBounded(Stream source, Stream destination, long limit, CancellationToken cancellation)''')

edit(owner, '''            destination.Write(buffer, 0, read);
        }
        cancellation.ThrowIfCancellationRequested();
    }

    private static byte[] ReadReceipt''', '''            destination.Write(buffer, 0, read);
        }
        cancellation.ThrowIfCancellationRequested();
        return bytes;
    }

    private static byte[] ReadReceipt''')
