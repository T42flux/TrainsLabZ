"""Apply the exact prepared Garratt's LM attachment cutoff to its named Cull bogies."""

edit("PreparedLocalVehicles98.cs",
    '''internal sealed record PreparedVehicleLod98(float Threshold, int[] Meshes);''',
    '''internal sealed record PreparedVehicleLod98(float Threshold, int[] Meshes);
internal sealed record PreparedAttachmentLod98(float Cutoff, int[] Meshes);''')
edit("PreparedLocalVehicles98.cs",
    '''    internal VehicleMeshSlotCatalogue.Slot[] MeshSlots { get; init; } = [];''',
    '''    internal VehicleMeshSlotCatalogue.Slot[] MeshSlots { get; init; } = [];
    internal PreparedAttachmentLod98? AttachmentLod98 { get; init; }''')
edit("PreparedLocalVehicles98.cs",
    '''            MeshSlots = slots.ToArray(),
            Interior = electric ? PreparedElectricVehicle98.Cab''',
    '''            MeshSlots = slots.ToArray(),
            AttachmentLod98 = garratt ? PreparedGarrattVehicle98.AttachmentLod(row, parts, bogies) : null,
            Interior = electric ? PreparedElectricVehicle98.Cab''')

edit("PreparedGarrattVehicle98.cs",
    '''    internal static Matrix4 BogieMount(JsonElement bogie, int ordinal, VehicleAnimationCatalogue.Attachment frame,''',
    '''    internal static PreparedAttachmentLod98 AttachmentLod(JsonElement row, IReadOnlyList<ConsistPartData> parts,
        IReadOnlyList<VehicleAnimationCatalogue.Bogie> bogies)
    {
        var lod = row.GetProperty("lod");
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        float cutoff = float.Parse(PreparedLocalVehicleStore98.Text(lod, "attachmentCutOff"), invariant);
        float render = float.Parse(PreparedLocalVehicleStore98.Text(lod, "renderCutOff"), invariant);
        float multiplier = float.Parse(PreparedLocalVehicleStore98.Text(lod, "multiplier"), invariant);
        // The original LM builder uses the greater cutoff, normalized by the LM multiplier.
        if (!float.IsFinite(cutoff) || cutoff < 0f || !float.IsFinite(render) || render < 0f || multiplier != 1f)
            throw new InvalidDataException("Unexpected detail values in the authenticated Garratt LM.");
        int[] meshes = bogies.Where(bogie => BogieAttachments[bogie.Ordinal].EndsWith(":Cull", StringComparison.OrdinalIgnoreCase))
            .SelectMany(bogie => bogie.Parts).Select(ordinal => parts[ordinal].MeshId).Distinct().ToArray();
        return new(MathF.Max(cutoff, render) / multiplier, meshes);
    }

    internal static Matrix4 BogieMount(JsonElement bogie, int ordinal, VehicleAnimationCatalogue.Attachment frame,''')

edit("Scene.VehicleLod97f9.cs",
    '''    private sealed record LodDefinition(float Threshold, int[] Meshes, int[] AvailableAlternates);''',
    '''    private sealed record LodDefinition(float Threshold, int[] Meshes, int[] AvailableAlternates)
    {
        internal PreparedAttachmentLod98? AttachmentLod98 { get; init; }
    }
    private sealed record LodAttachment(ConsistDraw[] Parts, float Cutoff);''')
edit("Scene.VehicleLod97f9.cs",
    '''        public float[] Thresholds { get; } = Levels.Select(level => level.Threshold).ToArray();''',
    '''        internal LodAttachment? AttachmentLod98 { get; init; }
        public float[] Thresholds { get; } = Levels.Select(level => level.Threshold).ToArray();''')
edit("Scene.VehicleLod97f9.cs",
    '''                ? new LodDefinition(level.Threshold, level.Meshes, Array.Empty<int>())
                : new LodDefinition(level.Threshold, Array.Empty<int>(), level.Meshes)).ToArray();''',
    '''                ? new LodDefinition(level.Threshold, level.Meshes, Array.Empty<int>()) { AttachmentLod98 = vehicle.AttachmentLod98 }
                : new LodDefinition(level.Threshold, Array.Empty<int>(), level.Meshes)).ToArray();''')
edit("Scene.VehicleLod97f9.cs",
    '''                result.Add(new(levels.ToArray(), anchor, (min + max) * .5f, (max - min).Length * .5f + LodRadiusMargin));''',
    '''                var binding = new LodSlot(levels.ToArray(), anchor, (min + max) * .5f, (max - min).Length * .5f + LodRadiusMargin);
                if (slot[^1].AttachmentLod98 is { } attachment)
                {
                    var children = Enumerable.Range(0, count)
                        .Where(p => car.Parts[p].IsBogey && attachment.Meshes.Contains(car.Parts[p].MeshId))
                        .Select(p => consist.Parts[start + p]).ToArray();
                    if (children.Length != attachment.Meshes.Length)
                        throw new InvalidDataException("A prepared vehicle lost an authored Cull attachment.");
                    binding = binding with { AttachmentLod98 = new(children, attachment.Cutoff) };
                }
                result.Add(binding);''')
edit("Scene.VehicleLod97f9.cs",
    '''                var selected = slot.Levels[level];''',
    '''                if (slot.AttachmentLod98 is { } attachment)
                {
                    bool hidden = LowEnd97f10.Enabled && size < attachment.Cutoff;
                    foreach (var part in attachment.Parts) part.LodHidden = hidden;
                }
                var selected = slot.Levels[level];''')
