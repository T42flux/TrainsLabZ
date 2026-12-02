"""Recognize the observed printable single-byte license values in Classic CDP and Chump metadata."""

edit("ClassicSourceConsists98.cs", '''                    string text = ReadNativeText(field.Body);
                    if ((field.Name is "username" or "description" or "license") && RestrictedText.IsMatch(text))''',
     '''                    string text = ReadNativeText(field.Body, allowLegacyLicense: field.Name == "license");
                    if ((field.Name is "username" or "description" or "license") && RestrictedText.IsMatch(text))''')
edit("ClassicSourceConsists98.cs", '''    internal static string ReadNativeText(ReadOnlySpan<byte> bytes)''',
     '''    internal static string ReadNativeText(ReadOnlySpan<byte> bytes, bool allowLegacyLicense = false)''')
edit("ClassicSourceConsists98.cs", '''        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid UTF-8 in Classic metadata.", error); }''',
     '''        catch (DecoderFallbackException error)
        {
            var text = bytes[..^1];
            if (!allowLegacyLicense || text.StartsWith("\\uFEFF"u8))
                throw new InvalidDataException("Invalid UTF-8 in Classic metadata.", error);
            // Authored older licences use printable bytes in the range common to Latin-1 and Windows-1252.
            // Tag names, paths and every other config value still use strict UTF-8.
            foreach (byte value in text)
                if (value is not (9 or 10 or 13 or >= 0x20 and <= 0x7e or >= 0xa0))
                    throw new InvalidDataException("Invalid single-byte Classic license metadata.", error);
            return Encoding.Latin1.GetString(text);
        }''')
edit("ClassicSourceConsists98.cs", '''                string text = ReadNativeText(field.Value);
                if ((field.Name is "license" or "username" or "description" || LocalizedText.IsMatch(field.Name)) &&''',
     '''                string text = ReadNativeText(field.Value, allowLegacyLicense: field.Name == "license");
                if ((field.Name is "license" or "username" or "description" || LocalizedText.IsMatch(field.Name)) &&''')
edit("ClassicSourceGroundTextureInput98.cs", '''                0 => BinaryConfig(Envelope(field.Value), depth + 1),
                3 => NativeText(field.Value),''',
     '''                0 => BinaryConfig(Envelope(field.Value), depth + 1),
                3 when depth == 0 && name == "license" => ClassicSourceConsists98.ReadNativeText(field.Value, allowLegacyLicense: true),
                3 => NativeText(field.Value),''')
