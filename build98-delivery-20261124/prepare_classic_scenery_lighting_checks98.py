"""Reuse the production world framebuffer probe with installed raw lighting panels."""
from pathlib import Path

from prepare_highland_turntable_editor_check98 import replace, section

HERE = Path(__file__).resolve().parent


def prepare_pixels():
    source = (HERE / "Build98ClassicMaterialPixelsProbe.cs").read_text(encoding="utf-8-sig")
    source = replace(source, section(source, "    private const int Width", "    private static void WriteUnusedTerrainInputs"),
                     "    private const int Width = 257, Height = 193;\n\n" +
                     (HERE / "Build98ClassicSceneryLightingPixelsBody98.cs.txt").read_text(encoding="utf-8") + """

    private static SceneAssets FixtureScene(string root, MeshData mesh, List<MaterialData> materials,
        Dictionary<string, TextureImage> textures) => new()
    {
        MapId = Map, MapName = Map, AssetsDir = root,
        Terrain = new TerrainData { Vertices = [], Indices = [], Sections = [] },
        Track = new TrackData { Vertices = [], Edges = [], Junctions = [] },
        TrackStyles = [], RoadStyles = [], FenceStyles = [], WireStyles = [], TreeStyles = [],
        Bridges2 = [], LegacyBridges = [], SplineAssets = [],
        TrackMaterials = new TrackMaterialIds { Rail = 0, Sleeper = 0, Ballast = 0 },
        Portals = [], Consists = [], Counts = new AssetCounts(), Materials = materials, Textures = textures,
        Meshes = [mesh], Placements = [new SceneryPlacementData { MeshId = 0 }],
    };

""")
    source = replace(source, section(source, "    private static Vector3 Interpolate", "    private static Vector4 Texel"), "")
    source = replace(source, "    private static int Distance(int[] a, int[] b) => a.Zip(b, (x, y) => Math.Abs(x - y)).Sum();\n", "")
    source = replace(source, "    private sealed record Frame(string Mode, byte[] Bytes, string Sha256, int Draws, int Instances);\n", "")
    (HERE / "classic-scenery-lighting-pixels.generated.cs").write_text(source, encoding="utf-8")


def prepare_window():
    source = (HERE / "raw-static-scenery-window.generated.cs").read_text(encoding="utf-8")
    source = replace(source, "Build98ClassicSceneryWindowProbe", "Build98ClassicSceneryLightingWindowProbe")
    source = replace(source, "Classic scenery acceptance", "Classic scenery lighting acceptance")
    source = replace(source, "native-scenery-failure.png", "scenery-lighting-failure.png")
    source = replace(source, section(source, "            void RenderObject", "            var surveyor ="),
                     (HERE / "Build98ClassicSceneryLightingWindowBody98.cs.txt").read_text(encoding="utf-8"))
    source = replace(source, '''            RenderObject("surveyor-violet", sites[0], true);
            RenderObject("surveyor-copper", sites[1], false);''', '            RenderLightingPanels("Surveyor");')
    source = replace(source, '''            RenderObject("driver-violet", sites[0], true);
            RenderObject("driver-copper", sites[1], false);''', '            RenderLightingPanels("Driver");')
    (HERE / "classic-scenery-lighting-window.generated.cs").write_text(source, encoding="utf-8")


def main():
    prepare_pixels()
    prepare_window()


if __name__ == "__main__":
    main()
