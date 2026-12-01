"""Retain the exact single accepted product in Steaming Chips' empty freight queues."""

edit("HighlandProfile4Cargo98.cs",
    '''                result.Add(car.Actor, ReadQueues(raw, end, movement, definitions.GetProperty(key), products));''',
    '''                result.Add(car.Actor, ReadQueues(raw, end, movement, definitions.GetProperty(key), products, key));''')
edit("HighlandProfile4Cargo98.cs",
    '''        JsonElement names, JsonElement products)
    {''',
    '''        JsonElement names, JsonElement products, string traincar)
    {''')
edit("HighlandProfile4Cargo98.cs",
    '''        void ReadFilters()
        {
            uint count = Word();
            if (count > 32) throw new InvalidDataException("Unrecognized source product filters.");
            for (uint i = 0; i < count; i++) _ = Kuid();
        }''',
    '''        SurveyorNativeKuid[] ReadFilters()
        {
            uint count = Word();
            if (count > 32) throw new InvalidDataException("Unrecognized source product filters.");
            var values = new SurveyorNativeKuid[checked((int)count)];
            for (int i = 0; i < values.Length; i++) values[i] = Kuid();
            return values;
        }''')
edit("HighlandProfile4Cargo98.cs",
    '''            ReadFilters();
            ReadFilters();
            state.Queues.Add(new() { Name = PreparedLocalVehicleStore98.Text(row, "name"),
                ProductKuid = product, Capacity = capacity, Quantity = amount, MassPerUnit = mass });''',
    '''            var accepted = ReadFilters();
            var rejected = ReadFilters();
            string name = PreparedLocalVehicleStore98.Text(row, "name");
            string? exactAccepted = (traincar, name) switch
            {
                ("-25:30:127", "load0") => "-3:10002:127",
                ("-25:64:127" or "44179:60006:1", "load0") => "44179:60013:10",
                _ => null,
            };
            if (exactAccepted is not null)
            {
                if (accepted.Length != 1 || rejected.Length != 1 ||
                    FormattableString.Invariant($"{accepted[0].User}:{accepted[0].Content}:{accepted[0].Version}") != exactAccepted ||
                    FormattableString.Invariant($"{rejected[0].User}:{rejected[0].Content}:{rejected[0].Version}") != "-3:10040:127")
                    throw new InvalidDataException("The original Highland freight product filters changed: " + traincar);
                // The port inventory's ProductKuid names the single configured
                // product even when its quantity is zero. The saved wire frame
                // above still authenticates a separate empty stack list.
                if (stacks == 0)
                {
                    product = FormattableString.Invariant($"{accepted[0].User}:{accepted[0].Content}");
                    // Woodchips config Base.ja c90333ef... stores binary32 0x3ecccccd.
                    mass = exactAccepted == "-3:10002:127" ? BitConverter.UInt32BitsToSingle(0x3ecccccd) :
                        PreparedLocalVehicleStore98.Number(products.GetProperty(exactAccepted).GetProperty("mass"));
                }
            }
            state.Queues.Add(new() { Name = name, ProductKuid = product, Capacity = capacity,
                Quantity = amount, MassPerUnit = mass });''')
