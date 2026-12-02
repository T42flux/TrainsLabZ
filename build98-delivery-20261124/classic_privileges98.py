"""Admit Classic permit-edit/commit/listing metadata after claude_importer_general98.py."""

edit("ClassicRightsText98.cs", '''using System.Linq;
''', '''using System.Collections.Generic;
using System.Linq;
''')
edit("ClassicRightsText98.cs", '''/// permission or freeware cue is not a claim. The explicit payware, is-payware, payware-status, privileges and drm
/// fields keep their existing checks. The Windows host uses the same rule (import_local_kuid98.claims_restricted).
''', '''/// permission or freeware cue is not a claim. The Windows host uses the same rule (import_local_kuid98).
''')
edit("ClassicRightsText98.cs", '''    internal bool IsMatch(string text) => ClaimsRestricted(text);
''', '''    internal static bool IsFlag(string field) => field is
        "payware" or "is-payware" or "is-payware-content" or "payware-status" or "privileges" or "drm";

    internal static bool IsUnrestrictedFlag(string field, object? value)
    {
        // The Classic DLS configs declare these three permissions as 0 or 1.
        if (field == "privileges" && value is Dictionary<string, object> permissions)
            return permissions.Count > 0 && permissions.All(entry =>
                entry.Key is ("permit-edit" or "permit-commit" or "permit-listing") &&
                entry.Value is (0 or 1 or "0" or "1"));

        return value is 0 || value is string flag &&
            (flag is "" or "0" || flag.Equals("false", System.StringComparison.OrdinalIgnoreCase));
    }

    internal bool IsMatch(string text) => ClaimsRestricted(text);
''')

edit("ClassicSourceGroundTextureInput98.cs", '''    private static Dictionary<string, object> BinaryConfig(byte[] bytes, int depth = 0)
''', '''    internal static Dictionary<string, object> BinaryConfig(byte[] bytes, int depth = 0)
''')
edit("ClassicSourceGroundTextures98.cs", '''    private static readonly string[] RightsFlags = ["payware", "is-payware", "payware-status", "privileges", "drm"];
''', '')
edit("ClassicSourceGroundTextures98.cs", '''        if (RightsFlags.Contains(name))
        {
            if (value is 0 || value is string flag && (flag.Length == 0 || flag == "0" ||
                flag.Equals("false", StringComparison.OrdinalIgnoreCase))) return true;
''', '''        if (ClassicRightsText98.IsFlag(name))
        {
            if (ClassicRightsText98.IsUnrestrictedFlag(name, value)) return true;
''')

edit("ClassicSourceTrackside98.cs", '''                if (Metadata.Contains(field) || LocalizedMetadata.IsMatch(field) || field == "trackside" ||
''', '''                if (Metadata.Contains(field) || LocalizedMetadata.IsMatch(field) || field == "trackside" ||
                    ClassicRightsText98.IsFlag(field) && CheckUnrestrictedField("Classic Track Object", field, value) ||
''')

edit("ClassicSourceConsists98.cs", '''            if (field is "payware" or "is-payware" or "payware-status" or "privileges" or "drm")
            {
                if (value is not string restricted || restricted.ToLowerInvariant() is not ("" or "0" or "false"))
''', '''            if (ClassicRightsText98.IsFlag(field))
            {
                if (!ClassicRightsText98.IsUnrestrictedFlag(field, value))
''')
edit("ClassicSourceConsists98.cs", '''            if (field.Name is "payware" or "is-payware" or "payware-status" or "privileges" or "drm")
            {
                bool clear = field.Kind == 1 && field.Value.Length == 4 && BinaryPrimitives.ReadInt32LittleEndian(field.Value) == 0 ||
                    field.Kind == 3 && ReadNativeText(field.Value).ToLowerInvariant() is "" or "0" or "false";
                if (!clear) throw new InvalidDataException("The Classic consist is payware or rights-restricted.");
''', '''            string rightsField = field.Name.ToLowerInvariant();
            if (ClassicRightsText98.IsFlag(rightsField))
            {
                object? value = field.Kind switch
                {
                    0 when rightsField == "privileges" => ClassicSourceGroundTextures98.BinaryConfig(
                        ClassicSourceGroundTextures98.Envelope(field.Value)),
                    1 when field.Value.Length == 4 => BinaryPrimitives.ReadInt32LittleEndian(field.Value),
                    3 => ReadNativeText(field.Value),
                    _ => null
                };
                if (!ClassicRightsText98.IsUnrestrictedFlag(rightsField, value))
                    throw new InvalidDataException("The Classic consist is payware or rights-restricted.");
''')
