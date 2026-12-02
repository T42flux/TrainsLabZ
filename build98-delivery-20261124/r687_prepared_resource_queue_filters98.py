# Bound generic passive admission to exact single-Product resource filters and authored ATCH names.
# Queue100 resource wire remains unchanged because these Products have no instance or texture payload.

edit("PreparedVehicleQueues98.cs", '''        SurveyorNativeKuid Product, float UnitMass, SurveyorNativeKuid? ActiveCategory);''', '''        SurveyorNativeKuid Product, float UnitMass, SurveyorNativeKuid? ActiveCategory, string[]? AttachmentPoints);''')

edit("PreparedVehicleQueues98.cs", '''        var result = new List<Queue>();
        foreach''', '''        var result = new List<Queue>();
        HashSet<string>? originalBodyPoints = null;
        foreach''')

edit("PreparedVehicleQueues98.cs", '''            var wire = config.ReadKuid("product-kuid");
            var requested''', '''            var defaultField = config.Fields.SingleOrDefault(field => field.Name == "product-kuid");
            SurveyorNativeKuid? defaultProduct = defaultField is null ? null : config.ReadKuid("product-kuid");
            var filter = config.Fields.SingleOrDefault(field => field.Name == "allowed-products");
            var points = config.Fields.SingleOrDefault(field => field.Name == "attachment-points");
            var requested''')

edit("PreparedVehicleQueues98.cs", '''            if (source.Name != item.GetProperty("name").GetString() || wire != requested ||
                config.Fields.Any(field => field.Name is not ("size" or "initial-count" or "product-kuid")) ||''', '''            if (source.Name != item.GetProperty("name").GetString() ||
                (defaultProduct.HasValue ? defaultProduct != requested : filter is null || count != 0) ||
                config.Fields.Any(field => field.Name is not ("size" or "initial-count" or "product-kuid" or
                    "allowed-products" or "attachment-points")) ||''')

edit("PreparedVehicleQueues98.cs", '''            if (requested != physical)
''', '''            if (filter is not null)
            {
                var allowed = Container(filter);
                if (allowed.Fields.Count != 1 || allowed.ReadKuid("0") != requested)
                    throw new InvalidDataException("Requires an alternate filter receiver for the original allowed Products.");
            }
            if (filter is not null || points is not null)
            {
                var meshTable = product.Fields.SingleOrDefault(field => field.Name == "mesh-table");
                if (product.ReadText("instance-type") != "resource" ||
                    (meshTable is not null && Container(meshTable).Fields.Count != 0) ||
                    product.Fields.Any(field => field.Name == "product-texture"))
                    throw new InvalidDataException("Requires an item-mesh or product-texture receiver for this Product.");
            }
            string[]? attachments = null;
            if (points is not null)
            {
                var names = Container(points);
                if (names.Fields.Count == 0 || names.Fields.Count > capacity)
                    throw new InvalidDataException("Original ProductQueue attachment count exceeds its supported range.");
                attachments = Enumerable.Range(0, names.Fields.Count)
                    .Select(index => names.ReadText(index.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray();
                if (!NativeProductInventory.QueueState.ValidAttachmentPoints(attachments, capacity) ||
                    !attachments.SequenceEqual(item.GetProperty("attachmentPoints").EnumerateArray().Select(point => point.GetString())))
                    throw new InvalidDataException("Prepared attachment order differs from the original ProductQueue.");
                if (originalBodyPoints is null)
                {
                    var bodyLevel = row.GetProperty("bodyLevels").EnumerateArray().Last();
                    originalBodyPoints = PreparedLocalVehicleStore98.ReadAttachmentFrames(directory,
                        PreparedLocalVehicleStore98.Text(bodyLevel, "source"),
                        PreparedLocalVehicleStore98.Text(bodyLevel, "sourceMeshSha256"))
                        .Select(frame => frame.Name).ToHashSet(StringComparer.Ordinal);
                }
                if (attachments.Any(name => !originalBodyPoints.Contains(name)))
                    throw new InvalidDataException("The original TrainCar model lacks a ProductQueue attachment point.");
            }
            else if (item.TryGetProperty("attachmentPoints", out _))
                throw new InvalidDataException("Prepared TrainCar invents ProductQueue attachment points.");
            if (requested != physical)
''')

edit("PreparedVehicleQueues98.cs", '''            result.Add(new(source.Name, capacity, count, physical, mass, category));''', '''            result.Add(new(source.Name, capacity, count, physical, mass, category, attachments));''')

edit("PreparedVehicleQueues98.cs", '''                ProductKuid = $"{queue.Product.User}:{queue.Product.Content}", MassPerUnit = queue.UnitMass });''', '''                ProductKuid = $"{queue.Product.User}:{queue.Product.Content}", MassPerUnit = queue.UnitMass,
                AttachmentPoints = queue.AttachmentPoints });''')

edit("NativeProductInventory.cs", '''        public float MassPerUnit {get;init;}
''', '''        public float MassPerUnit {get;init;}
        public IReadOnlyList<string>? AttachmentPoints {get;init;}
''')

edit("NativeProductInventory.cs", '''            q.ProductKuid is null or {Length:>0 and <=256}&&float.IsFinite(q.MassPerUnit)&&q.MassPerUnit>=0&&q.Quantity<=q.Capacity)&&''', '''            q.ProductKuid is null or {Length:>0 and <=256}&&float.IsFinite(q.MassPerUnit)&&q.MassPerUnit>=0&&q.Quantity<=q.Capacity&&
            (q.AttachmentPoints is null || q.ProductKuid is not null && QueueState.ValidAttachmentPoints(q.AttachmentPoints,q.Capacity)))&&''')

edit("NativeProductInventory.cs", '''        public float MassPerUnit {get;set;}
''', '''        public float MassPerUnit {get;set;}
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string[]? AttachmentPoints {get;set;}

        internal static bool ValidAttachmentPoints(string[] points, uint capacity) =>
            points.Length > 0 && points.Length <= capacity &&
            points.All(name => name is { Length: > 0 and <= 1024 } && !name.Contains('\\0')) &&
            points.Distinct(StringComparer.Ordinal).Count() == points.Length;
''')

edit("NativeProductInventory.cs", '''        Capacity=q.Capacity,Quantity=q.Quantity,MassPerUnit=q.MassPerUnit}).ToList()};''', '''        Capacity=q.Capacity,Quantity=q.Quantity,MassPerUnit=q.MassPerUnit,
        AttachmentPoints=q.AttachmentPoints?.ToArray()}).ToList()};''')

edit("NativeProductInventory.cs", '''            ProductKuid=q.ProductKuid,Capacity=q.Capacity,Quantity=q.Quantity,MassPerUnit=q.MassPerUnit});return result;''', '''            ProductKuid=q.ProductKuid,Capacity=q.Capacity,Quantity=q.Quantity,MassPerUnit=q.MassPerUnit,
            AttachmentPoints=q.AttachmentPoints is null ? null : Array.AsReadOnly(q.AttachmentPoints.ToArray())});return result;''')

edit("NativeProductCatalog.cs", '''                var t=template.Queues[i];return q.Name!=t.Name||q.ProductKuid!=t.ProductKuid||q.Capacity!=t.Capacity||q.MassPerUnit!=t.MassPerUnit;''', '''                var t=template.Queues[i];return q.Name!=t.Name||q.ProductKuid!=t.ProductKuid||q.Capacity!=t.Capacity||q.MassPerUnit!=t.MassPerUnit||
                    (q.AttachmentPoints is null ? t.AttachmentPoints is not null :
                        t.AttachmentPoints is null || !q.AttachmentPoints.SequenceEqual(t.AttachmentPoints,StringComparer.Ordinal));''')
