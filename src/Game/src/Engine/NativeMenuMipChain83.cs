using StbImageSharp;
using System.Security.Cryptography;

namespace TrainzLab.Engine;

internal readonly record struct NativeMenuMipLevel83(int Level,int Width,int Height,byte[] Rgba);

/// <summary>Exact CPU-generated mip bytes uploaded by original Simulator39ee64.
/// Only the two pinned menu frame/sheen sources use these levels. Other UI art
/// keeps its existing sampling policy; modified source pixels use that fallback.
/// The source RGB mip chain is converted losslessly to RGBA with opaque alpha.
/// This is an upload contract, not a whole original framebuffer-match claim.</summary>
internal static class NativeMenuMipChain83
{
    private sealed record LevelSource(string File,int Level,int Width,int Height,string RgbaSha256);
    private sealed record ChainSource(string File,string BaseSha256,LevelSource[] Levels);
    private static readonly ChainSource[] Sources={
        new("browser_menubutton_bg.png","28e87aa087ffcf3636935b77cf01aa08e36969bbed24cf42b0dc0f6428b3a832", new[] {
            new LevelSource("browser_menubutton_bg_native83_mip1.png",1,128,64,"91cd57cec59f452638a4ea3c0e191d9d3408bdec6cb7b957b50b18c01ab68d87"),
            new LevelSource("browser_menubutton_bg_native83_mip2.png",2,64,32,"e0d3127c68691dabb8bc36933adeb597ee681d8a943a0e7fc950e0ed35402857"),
            new LevelSource("browser_menubutton_bg_native83_mip3.png",3,32,16,"068ad57e73eb89c88f70fa45609645185ef6c3c6dcbb2734a8d1b983bd79c1a3"),
            new LevelSource("browser_menubutton_bg_native83_mip4.png",4,16,8,"731a204b42199f2ec5c093705322f14243e162a280095e2c56b1fd8d66f967ef"),
            new LevelSource("browser_menubutton_bg_native83_mip5.png",5,8,4,"2699472e758d61757148ec26b0bc8b0422303a6206a1566caf7adb0ed9026335"),
            new LevelSource("browser_menubutton_bg_native83_mip6.png",6,4,2,"4497b30b11ee2132933110ecf9ea86b2f79e38c8871481fb54bb1488ce368de7"),
            new LevelSource("browser_menubutton_bg_native83_mip7.png",7,2,1,"8661a4c138c556e546a37ee70781e024e0dcf184dc016510736bb51b98f736be"),
            new LevelSource("browser_menubutton_bg_native83_mip8.png",8,1,1,"9f058821b5a573c423d70c16de04584ce31f3e57ad710c8c0aa743072626e687")
        }),
        new("browser_menubutton_sheen.png","3389a443600a27eb771b511ece46ee3e39527bb9dcdc3fad4b4df0e8988a118d", new[] {
            new LevelSource("browser_menubutton_sheen_native83_mip1.png",1,128,64,"ad5947994f8890086a5abfe8dabf7a8631db2ea9c8259bee779bbff2df8d6a34"),
            new LevelSource("browser_menubutton_sheen_native83_mip2.png",2,64,32,"3588039f9287d4899004fb9354c7f7a793ffeeae3fa276f97cff67ba8ee349f8"),
            new LevelSource("browser_menubutton_sheen_native83_mip3.png",3,32,16,"1031b43b696f27b8de7caf35de3f377019310a7d9d0398f15ab5c36c8944fbd6"),
            new LevelSource("browser_menubutton_sheen_native83_mip4.png",4,16,8,"1f45b49a55b84f87f139199cc20a02b2af45f32908fcdac222434bf8414557e5"),
            new LevelSource("browser_menubutton_sheen_native83_mip5.png",5,8,4,"3ef0f1f9b5479463b28a0a3d53e67023ae00473bb6dba3464f3bd7848119a7ba"),
            new LevelSource("browser_menubutton_sheen_native83_mip6.png",6,4,2,"8ebc759c8e65ceafcd3dfc03d6f6df629893e87675d9b4c9cfefff5388be756f"),
            new LevelSource("browser_menubutton_sheen_native83_mip7.png",7,2,1,"fca1ffe81d37bcdbe432c074882207b700e9f81f31e6924b4da2ec5d16c67acf"),
            new LevelSource("browser_menubutton_sheen_native83_mip8.png",8,1,1,"0856cef3e84b6ae6ea7b62a33ef1cd135a2e4eed7c57738b7503f92a1cfba249")
        })
    };
    internal static IReadOnlyList<NativeMenuMipLevel83>? Read(string imagePath,int width,int height,byte[] rgba)
    {
        var source=Array.Find(Sources,s=>string.Equals(s.File,Path.GetFileName(imagePath),StringComparison.OrdinalIgnoreCase));
        if(source is null||width!=256||height!=128||rgba.Length!=width*height*4||
            !string.Equals(Convert.ToHexString(SHA256.HashData(rgba)),source.BaseSha256,StringComparison.OrdinalIgnoreCase))return null;
        var result=new NativeMenuMipLevel83[source.Levels.Length];
        for(int i=0;i<result.Length;i++)
        {
            var entry=source.Levels[i];using var stream=File.OpenRead(Path.Combine(Path.GetDirectoryName(imagePath)!,entry.File));
            var image=ImageResult.FromStream(stream,ColorComponents.RedGreenBlueAlpha);
            if(image.Width!=entry.Width||image.Height!=entry.Height||image.Data.Length!=entry.Width*entry.Height*4||
                !string.Equals(Convert.ToHexString(SHA256.HashData(image.Data)),entry.RgbaSha256,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Original menu mip identity mismatch: "+entry.File);
            result[i]=new(entry.Level,entry.Width,entry.Height,image.Data);
        }
        return result;
    }
}
