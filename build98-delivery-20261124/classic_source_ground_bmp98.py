"""Decode native 8-bit indexed and 32-bit BI_RGB Classic ground bitmaps."""

add("ClassicSourceGroundBmp98.cs")
edit("ClassicSourceGroundTextures98.cs", '''                BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) == 24 &&
                BinaryPrimitives.ReadUInt32LittleEndian(data[30..]) == 0:
                alpha = false;
                break;
            default:''', '''                BinaryPrimitives.ReadUInt16LittleEndian(data[28..]) == 24 &&
                BinaryPrimitives.ReadUInt32LittleEndian(data[30..]) == 0:
                alpha = false;
                break;
            case ".bmp":
                return DecodeClassicGroundBmp(path, data);
            default:''')
