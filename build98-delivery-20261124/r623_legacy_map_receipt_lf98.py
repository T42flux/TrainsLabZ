"""Match the host receipt's canonical LF bytes on every platform."""

edit("PreparedLegacyMapImports98.cs", r'''        bytes.WriteByte((byte)'\n');
        return Hex(SHA256.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length)));''', r'''        bytes.WriteByte((byte)'\n');
        // Utf8JsonWriter in .NET 8 indents with platform line endings.
        string canonical = System.Text.Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length)
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        return Hex(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(canonical)));''')
