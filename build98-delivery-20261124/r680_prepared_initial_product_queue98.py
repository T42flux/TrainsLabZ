"""Serialize source-authenticated initial loads for simple prepared Product queues."""

edit("PreparedVehicleQueues98.cs", r'''    internal sealed record Queue(string Name, uint Capacity, SurveyorNativeKuid Product, float UnitMass);''',
     r'''    internal sealed record Queue(string Name, uint Capacity, uint InitialCount,
        SurveyorNativeKuid Product, float UnitMass, SurveyorNativeKuid? ActiveCategory);''')

edit("PreparedVehicleQueues98.cs", r'''            float count = PreparedElectricVehicle98.Number(config, "initial-count", 0);
            float capacity = PreparedElectricVehicle98.Number(config, "size");''',
     r'''            uint count = ReadQuantity(config, "initial-count", optional: true);
            uint capacity = ReadQuantity(config, "size");
            uint preparedCount = item.TryGetProperty("initialCount", out var initial) ? initial.GetUInt32() : 0;''')

edit("PreparedVehicleQueues98.cs", r'''                count != 0 || capacity != item.GetProperty("capacity").GetUInt32() || capacity <= 0 ||
                product.ReadText("kind") != "product" || product.ReadKuid("kuid") != physical)
                throw new InvalidDataException("Prepared passive queue differs from its authored empty source.");''',
     r'''                count != preparedCount || count > capacity || capacity == 0 ||
                capacity != item.GetProperty("capacity").GetUInt32() ||
                product.ReadText("kind") != "product" || product.ReadKuid("kuid") != physical)
                throw new InvalidDataException("Prepared passive queue differs from its authored source.");''')

edit("PreparedVehicleQueues98.cs", r'''            result.Add(new(source.Name, checked((uint)capacity), physical, mass));''',
     r'''            SurveyorNativeKuid? category = null;
            if (count != 0)
            {
                var declaredCategory = product.ReadKuid("product-category");
                var categoryConfig = PreparedElectricVehicle98.ReadConfig(directory, row, "product-category-" + result.Count);
                if (declaredCategory != PreparedLocalVehicleStore98.Kuid(item.GetProperty("activeCategory")) ||
                    categoryConfig.ReadText("kind") != "product-category" || categoryConfig.ReadKuid("kuid") != declaredCategory)
                    throw new InvalidDataException("The initial Product category differs from its authored source.");
                category = declaredCategory;
            }
            else if (item.TryGetProperty("activeCategory", out _))
                throw new InvalidDataException("An empty queue cannot declare an active Product category.");
            result.Add(new(source.Name, capacity, count, physical, mass, category));''')

edit("PreparedVehicleQueues98.cs", r'''Capacity = queue.Capacity, Quantity = 0,''',
     r'''Capacity = queue.Capacity, Quantity = queue.InitialCount,''')

edit("PreparedVehicleQueues98.cs", r'''            writer.Write(0u); // Initial quantity.
            writer.Write(0u); // Product stack count.
            writer.Write(0u); // Attachment-coverage bytes.
            writer.Write(0u); // Selection word.
            writer.Write(uint.MaxValue);
            writer.Write(uint.MaxValue);''',
     r'''            writer.Write(queue.InitialCount);
            writer.Write(queue.InitialCount == 0 ? 0u : 1u);
            if (queue.InitialCount != 0)
            {
                writer.Write(queue.Product.Content);
                writer.Write(queue.Product.PackedUser);
                writer.Write(queue.InitialCount);
                writer.Write(-1); // No attachment-coverage offset.
            }
            writer.Write(0u); // Attachment-coverage bytes.
            writer.Write(0u); // Selection word.
            // The original ProductQueue writer serializes the loaded Product's category.
            writer.Write(queue.ActiveCategory?.Content ?? uint.MaxValue);
            writer.Write(queue.ActiveCategory?.PackedUser ?? uint.MaxValue);''')

edit("PreparedVehicleQueues98.cs", r'''    private static SurveyorNativeConfig Container(SurveyorNativeConfigField field)''',
     r'''    private static uint ReadQuantity(SurveyorNativeConfig config, string name, bool optional = false)
    {
        var field = config.Fields.SingleOrDefault(field => field.Name == name);
        if (field is null && optional) return 0;
        if (field is { Kind: 1, Value.Length: 4 } && BinaryPrimitives.ReadInt32LittleEndian(field.Value) is >= 0 and var integer)
            return (uint)integer;
        if (optional && PreparedElectricVehicle98.Number(config, name) == 0) return 0;
        throw new InvalidDataException("Expected a nonnegative original ProductQueue integer: " + name);
    }

    private static SurveyorNativeConfig Container(SurveyorNativeConfigField field)''')
