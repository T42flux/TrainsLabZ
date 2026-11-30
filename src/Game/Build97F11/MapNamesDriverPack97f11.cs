namespace TrainzLab.Engine;

public sealed partial class NativeMapNameSource
{
    internal void WriteDriverPack97f11(BinaryWriter writer)
    {
        writer.Write(SourceHashes.Count);
        foreach (var pair in SourceHashes) { writer.Write(pair.Key); writer.Write(pair.Value); }
        writer.Write(_records.Count);
        foreach (var pair in _records) { writer.Write(pair.Key); WriteRecord(writer, pair.Value); }
        writer.Write(_actors.Count);
        foreach (var pair in _actors) { writer.Write(pair.Key); WriteRecord(writer, pair.Value); }
        writer.Write(_tracks.Count);
        foreach (var pair in _tracks)
        {
            writer.Write(pair.Key.Kuid);
            writer.Write(pair.Key.Handle);
            writer.Write(pair.Key.Distance);
            WriteRecord(writer, pair.Value);
        }
    }

    internal static NativeMapNameSource ReadDriverPack97f11(BinaryReader reader)
    {
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        int count = DriverMetadataPack97f11.Count(reader);
        for (int i = 0; i < count; i++) hashes.Add(reader.ReadString(), reader.ReadString());
        var names = new NativeMapNameSource { SourceHashes = hashes };
        count = DriverMetadataPack97f11.Count(reader);
        for (int i = 0; i < count; i++) names._records.Add(reader.ReadUInt32(), ReadRecord(reader));
        count = DriverMetadataPack97f11.Count(reader);
        for (int i = 0; i < count; i++) names._actors.Add(reader.ReadString(), ReadRecord(reader));
        count = DriverMetadataPack97f11.Count(reader);
        for (int i = 0; i < count; i++)
            names._tracks.Add(new(reader.ReadString(), reader.ReadUInt32(), reader.ReadInt32()), ReadRecord(reader));
        return names;
    }

    private static void WriteRecord(BinaryWriter writer, NativeMapNameRecord record)
    {
        writer.Write(record.AuthoredName);
        writer.Write(record.Identity);
        writer.Write((byte)record.Family);
        writer.Write(record.NameFlags);
    }

    private static NativeMapNameRecord ReadRecord(BinaryReader reader)
        => new(reader.ReadString(), reader.ReadUInt32(), (NativeMapNameFamily)reader.ReadByte(), reader.ReadUInt64());
}
