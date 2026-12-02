"""Donor-free native placement for imported traincars (Claude, 1 December 2026).

Adds PreparedFreshNativeStock98.cs: a fresh native train record written from the car's own traincar and enginespec
configs for any queue-free, unscripted, non-steam traincar. A prepared vehicle package selects it with
"nativePlacement": "queue-free/1" and no "donor" (prepare_local_vehicle98.py --fresh). Donor-based /2 packages,
the electric /3 path and the Garratt are unchanged. Evidence: eleven original ANG1 factory records, compared
field by field (VEHICLE-IMPORT98.md, compare_fresh_placement98.py). Apply on r630 or later.
"""

add("PreparedFreshNativeStock98.cs")

edit("PreparedLocalVehicles98.cs",
     """            source = PreparedElectricNativeStock98.Create(directory, row, resource, Store);
        }
        else
        {
            var proof = row.GetProperty("donor");""",
     """            source = PreparedElectricNativeStock98.Create(directory, row, resource, Store);
        }
        else if (!row.TryGetProperty("donor", out _) &&
                 Text(row, "nativePlacement") == PreparedFreshNativeStock98.Placement)
        {
            // Imported car without an original train bank: write its fresh record from its own configs.
            source = PreparedFreshNativeStock98.Create(directory, row, resource, Store);
        }
        else
        {
            var proof = row.GetProperty("donor");""")
