"""Use the shared bounded image decoder for authored Classic JPEG materials."""

edit("ClassicSourceGroundTextures98.cs", '''            case ".bmp":
                return DecodeClassicGroundBmp(path, data);
            default:''', '''            case ".bmp":
                return DecodeClassicGroundBmp(path, data);
            case ".jpg" or ".jpeg" when data.Length >= 4 &&
                data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff &&
                data[^2] == 0xff && data[^1] == 0xd9:
                alpha = false;
                break;
            default:''')
