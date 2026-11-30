#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.TerrainIntegration;

/// <summary>build96 Surveyor tools on the original GND: batch height/water/paint writes (one file pass each, all
/// peer copies of a logical 10 m vertex), used by Adjust height, Plateau, Use height, water height, displacement,
/// paste, paint fill and Add ground. Same history contract as the existing setters: inside a stroke the stroke owns
/// the single history entry, otherwise every call is one entry.</summary>
public sealed partial class SurveyorTerrainController
{
    internal byte[] GroundBytes96 => _ground.Encode();
    // Terrain edits publish replacement parsed sources. The atlas publisher
    // retains this instance for comparisons on the same owning thread.
    internal SurveyorNativeGround GroundMaterialSnapshot98
    {
        get { Owner(); return _ground; }
    }

    internal bool SetHeights96(IReadOnlyDictionary<(long X, long Y), float> heights)
    {
        Editable();
        if (_ground.EditHeights14(heights) is not { } after) return false;
        byte[]? before = InStroke ? null : _ground.Encode();
        var constructionBefore22 = InStroke ? null : _boards20?.Capture22();
        Publish(new SurveyorNativeGround(after));
        if (before is not null) Remember(before, constructionBefore22);
        return true;
    }

    internal bool SetWater96(IReadOnlyDictionary<(int BX, int BY, short X, short Y), float?> cells)
    {
        Editable();
        byte[] before = _ground.Encode(); var constructionBefore22 = _boards20?.Capture22();
        byte[] after = SurveyorGndFast96.SetWater(before, cells);
        if (ReferenceEquals(after, before)) return false;
        Publish(new SurveyorNativeGround(after));
        if (!InStroke) Remember(before, constructionBefore22);
        return true;
    }

    /// <summary>Paint logical vertices (full weight) with one original ground resource and rotation byte.</summary>
    internal bool PaintLogical96(IEnumerable<(long X, long Y)> points, SurveyorNativeKuid material, byte rotation)
    {
        Editable();
        var materials = _materials18 ?? throw new InvalidOperationException("Actual loaded ground resource owner is not bound.");
        materials.Require(material);
        var boards = _ground.Sections.Select(s => (s.X, s.Y)).ToHashSet();
        var list = new List<(int, int, int, int)>();
        foreach (var p in points.Distinct())
        {
            int bx = (int)Math.Floor(p.X / 72d), by = (int)Math.Floor(p.Y / 72d);
            if (!boards.Contains((bx, by))) continue;
            list.Add((bx, by, (int)(p.X - (long)bx * 72 + 2), (int)(p.Y - (long)by * 72 + 2)));
        }
        return PaintOwnedPoints11(list, material, rotation);
    }

    internal bool PaintBox11(long x0, long y0, long x1, long y1, SurveyorNativeKuid material, byte rotation)
    {
        Editable();
        var materials = _materials18 ?? throw new InvalidOperationException("Actual loaded ground resource owner is not bound.");
        materials.Require(material);
        var list = new List<(int, int, int, int)>();
        foreach (var board in _ground.Sections)
        {
            long east = 72L * board.X, north = 72L * board.Y;
            if (x0 > east + 71 || x1 < east || y0 > north + 71 || y1 < north) continue;
            int left = (int)(Math.Max(x0, east) - east), right = (int)(Math.Min(x1, east + 71) - east);
            int top = (int)(Math.Max(y0, north) - north), bottom = (int)(Math.Min(y1, north + 71) - north);
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                    list.Add((board.X, board.Y, x + 2, y + 2));
        }
        return PaintOwnedPoints11(list, material, rotation);
    }

    private bool PaintOwnedPoints11(List<(int, int, int, int)> list, SurveyorNativeKuid material, byte rotation)
    {
        if (list.Count == 0) return false;
        var after=TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorGroundOperations18.Paint98(_ground,list,material,rotation);
        if(after is null)return false;
        byte[]? before=InStroke?null:_ground.Encode();
        var constructionBefore22=InStroke?null:_boards20?.Capture22();
        Publish(after);
        if(before is not null)Remember(before,constructionBefore22);
        return true;
    }

    internal bool PastePaint09(IReadOnlyList<(long X, long Y, (SurveyorNativeKuid Resource, byte Weight, byte Rotation)[] Layers)> paint)
    {
        Editable();
        var materials = _materials18 ?? throw new InvalidOperationException("Actual loaded ground resource owner is not bound.");
        foreach (var resource in paint.SelectMany(point => point.Layers).Select(layer => layer.Resource).Distinct())
            materials.Require(resource);
        var sectors = _ground.Sections.Select(board => (board.X, board.Y)).ToHashSet();
        var points = new List<(int X, int Y, int PadX, int PadY)>();
        var blends = new List<(SurveyorNativeKuid Resource, byte Weight, byte Rotation)[]>();
        foreach (var point in paint)
        {
            int bx = (int)Math.Floor(point.X / 72d), by = (int)Math.Floor(point.Y / 72d);
            if (!sectors.Contains((bx, by)))
            {
                var (west,east,south,north)=TrainzLab.Engine.Surveyor.CoreOperations18
                    .SurveyorGroundOperations18.PaintSectors15(point.X, point.Y);
                (int X,int Y)? owner=null;
                for (long sy=south;sy<=north && owner is null;sy++)
                    for (long sx=west;sx<=east;sx++)
                        if (sectors.Contains(((int)sx,(int)sy)) &&
                            (ulong)(point.X-sx*72L+2)<76 && (ulong)(point.Y-sy*72L+2)<76)
                        { owner=((int)sx,(int)sy); break; }
                if (owner is not { } padded) continue;
                (bx,by)=padded;
            }
            points.Add((bx, by, (int)(point.X - bx * 72L + 2), (int)(point.Y - by * 72L + 2)));
            blends.Add(point.Layers);
        }
        if (points.Count == 0) return false;
        var after = TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorGroundOperations18.PasteMaterials09(_ground, points, blends);
        if (after is null) return false;
        byte[]? before = InStroke ? null : _ground.Encode();
        var construction = InStroke ? null : _boards20?.Capture22();
        Publish(after);
        if (before is not null) Remember(before, construction);
        return true;
    }

    /// <summary>Replace the whole ground with prepared bytes for the same board set (minimap refresh etc.).</summary>
    internal bool ReplaceGround96(byte[] after)
    {
        Editable();
        byte[] before = _ground.Encode(); var constructionBefore22 = _boards20?.Capture22();
        if (after.AsSpan().SequenceEqual(before)) return false;
        Publish(new SurveyorNativeGround(after));
        if (!InStroke) Remember(before, constructionBefore22);
        return true;
    }
}
#endif
