#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private (Vector2 A, Vector2 B)? _clipboardBounds98;
    private (Vector2 A, Vector2 B)? _pastePreview98;
    internal (Vector2 A, Vector2 B)? PastePreview98 => _tool96 == "COPY" ? _pastePreview98 : null;

    private int PasteQuarterTurns98 => (int)MathF.Round(PasteRotation96) & 3;

    private Vector2 RotatePasteOffset98(Vector2 offset) => PasteQuarterTurns98 switch
    {
        1 => new(-offset.Y, offset.X),
        2 => -offset,
        3 => new(offset.Y, -offset.X),
        _ => offset
    };

    private bool CanPasteClipboardChannels98(SurveyorClipboard96 clip)
        => TerrainAllowed93 && (PasteHeight96 && clip.Heights.Count != 0 ||
            PasteTextures96 && clip.Textures.Count != 0) ||
            PasteObjects96 && clip.Objects.Count != 0 || PasteTrack96 && clip.TrackStretches.Count != 0;

    internal void UpdatePastePreview98(SurveyorWorldRay? ray)
    {
        _pastePreview98 = null;
        if (_tool96 != "COPY" || _clipboard96 is not { } clip || !CanPasteClipboardChannels98(clip) ||
            ModalOpen || ray is not { } pointer ||
            _clipboardBounds98 is not { } selection ||
            _editor.PickTerrain96(pointer) is not { } hit) return;

        var target = EN96(hit.Position);
        Vector2 centre = new(target.East, target.North);
        Vector2 sourceCentre = (selection.A + selection.B) * .5f;
        if (TerrainAllowed93 &&
            (PasteHeight96 && clip.Heights.Count != 0 || PasteTextures96 && clip.Textures.Count != 0) &&
            !(PasteObjects96 && clip.Objects.Count != 0 || PasteTrack96 && clip.TrackStretches.Count != 0))
        {
            // Ground copy and paste both anchor their logical vertices on the
            // 10 metre grid. Objects and splines retain their continuous origin.
            centre = new(MathF.Round(centre.X / 10) * 10, MathF.Round(centre.Y / 10) * 10);
            sourceCentre = new(MathF.Round(sourceCentre.X / 10) * 10, MathF.Round(sourceCentre.Y / 10) * 10);
        }
        Vector2 a = centre + RotatePasteOffset98(selection.A - sourceCentre);
        Vector2 b = centre + RotatePasteOffset98(selection.B - sourceCentre);
        _pastePreview98 = (Vector2.ComponentMin(a, b), Vector2.ComponentMax(a, b));
    }

    private void TogglePasteMode98()
    {
        if (_tool96 == "COPY") DeactivateWorldTool98();
        else SelectTool96("COPY");
        _pastePreview98 = null;
    }
}
#endif
