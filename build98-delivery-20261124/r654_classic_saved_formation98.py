"""Decode the Classic saved vehicle object and movement passes before rule restore."""

add("ClassicSavedFormation98.cs")

edit("OlderHighlandFirstSave98.cs", '''internal sealed record OlderHighlandVehicle98(uint Actor, SurveyorNativeKuid Asset, int Offset);

''', '')

edit("OlderHighlandFirstSave98.cs", '''    float CleanupDelay, IReadOnlyList<OlderHighlandVehicle98> Roster, ReadOnlyMemory<byte> Dat, int OpaqueTailOffset)
{
''', '''    float CleanupDelay, ClassicSavedFormation98 Formation, ReadOnlyMemory<byte> Dat, int OpaqueTailOffset)
{
    public IReadOnlyList<ClassicSavedVehicle98> Roster => Formation.Vehicles;

''')

edit("OlderHighlandFirstSave98.cs", '''    private static readonly int[] VehicleOffsets = [13777, 14034, 14285, 14633, 14981, 15329, 15677, 16025];
''', '')

edit("OlderHighlandFirstSave98.cs", '''        var roster = ReadRoster(dat);
        var setup = ReadSetup(configs[0], roster[0].Actor);''', '''        var setup = ReadSetup(configs[0]);
        var formation = ClassicSavedFormation98.Read(dat, tail, dat.Length, setup.VehicleActor);
        if (!string.Equals(formation.Vehicles[0].Name, setup.VehicleName, StringComparison.Ordinal))
            throw new InvalidDataException("The original Driver Setup vehicle name differs from the saved lead.");''')

edit("OlderHighlandFirstSave98.cs", '''            setup, Array.AsReadOnly(commands), cleanup, Array.AsReadOnly(roster), dat, tail);''', '''            setup, Array.AsReadOnly(commands), cleanup, formation, dat, tail);''')

edit("OlderHighlandFirstSave98.cs", '''    private static OlderHighlandSetup98 ReadSetup(SurveyorNativeConfig config, uint actor)''', '''    private static OlderHighlandSetup98 ReadSetup(SurveyorNativeConfig config)''')

edit("OlderHighlandFirstSave98.cs", '''            !words.SequenceEqual(new[] { 0, 3, checked((int)actor), 2, 0 }) || vehicle[5] != name)
            throw new InvalidDataException("The original Driver Setup stage or explicit vehicle owner differs.");
        return new(stage, automatic, camera, driver, row.ReadText("name"), owner, actor, name, Array.AsReadOnly(words));''', '''            words[2] <= 0 || !words.SequenceEqual(new[] { 0, 3, words[2], 2, 0 }) || vehicle[5] != name)
            throw new InvalidDataException("The original Driver Setup stage or explicit vehicle owner differs.");
        return new(stage, automatic, camera, driver, row.ReadText("name"), owner, (uint)words[2], name, Array.AsReadOnly(words));''')

edit("OlderHighlandFirstSave98.cs", '''    private static OlderHighlandVehicle98[] ReadRoster(byte[] dat)
    {
        if (Word(dat, VehicleOffsets[0] - 4) != VehicleOffsets.Length)
            throw new InvalidDataException("The original older Highland roster count differs.");
        var result = VehicleOffsets.Select(offset => new OlderHighlandVehicle98(Word(dat, offset),
            new(Word(dat, offset + 5), Word(dat, offset + 9)), offset)).ToArray();
        if (VehicleOffsets.Any(offset => dat[offset + 4] != 1) ||
            !result.Select(row => row.Actor).SequenceEqual(Enumerable.Range(0, 8).Select(i => 46820u + 2u * (uint)i)) ||
            result[0].Asset.ToString() != "591356:100076:0")
            throw new InvalidDataException("The original older Highland roster identities differ.");
        return result;
    }

''', '')
