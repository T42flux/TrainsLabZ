#if TRAINZLAB_SURVEYOR_90S1
using System.Text;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private string? _paletteTypeaheadField98;
    private string? _paletteTypeaheadList98;
    private string? _paletteTypeaheadSelected98;
    private (string Key, string Name, Action Pick, bool Selected)[] _paletteTypeaheadRows98 = [];
    private string PaintCatalogueFilter98 => Text90("palette-typeahead:TXTF").Text;

    private void FocusPaletteTypeahead98(string field, string catalogue, string selectedName)
    {
        var text = Text90(field);
        text.Clear();
        if (catalogue != "TXTF") text.InsertText(selectedName);
        else text.InsertText(_paintCatalogueQuery98);
        text.SetCaret(0);
        text.SetCaret(text.ByteLength, extend:true);
        _textFocus90 = _paletteTypeaheadField98 = field;
        _paletteTypeaheadList98 = catalogue;
        _paletteTypeaheadSelected98 = _paletteTypeaheadRows98.FirstOrDefault(row => row.Selected).Key;
    }

    private string _paintCatalogueQuery98 = "";

    private void UpdatePaletteTypeahead98(string field)
    {
        if (field != _paletteTypeaheadField98) return;
        // TXTF's change event feeds the separate TXTL grid's filter.
        if (_paletteTypeaheadList98 == "TXTF")
        {
            _paintCatalogueQuery98 = PaintCatalogueFilter98;
            _paintScroll94 = 0;
            return;
        }
        if (_paletteTypeaheadRows98.Length == 0) return;
        byte[] query = Encoding.UTF8.GetBytes(Text90(field).Text);
        int winner = 0, bestScore = 0;
        bool bestPrefix = false;
        for (int row = 0; row < _paletteTypeaheadRows98.Length; row++)
        {
            var (score, prefix) = PaletteMatch98(Encoding.UTF8.GetBytes(_paletteTypeaheadRows98[row].Name), query);
            if ((prefix && !bestPrefix) || (prefix == bestPrefix && score > bestScore))
                (winner, bestScore, bestPrefix) = (row, score, prefix);
        }
        var choice = _paletteTypeaheadRows98[winner];
        if (choice.Key == _paletteTypeaheadSelected98) return;
        choice.Pick();
        _paletteTypeaheadSelected98 = choice.Key;
        _catalogueGetReveal98 = (_paletteTypeaheadList98!, choice.Key);
    }

    // ANG1 0x859b38 scores case-folded contiguous bytes, with priority for a
    // full match starting at the beginning. Existing row order breaks ties.
    private static (int Score, bool Prefix) PaletteMatch98(ReadOnlySpan<byte> name, ReadOnlySpan<byte> query)
    {
        int best = 0;
        for (int start = 0; start < name.Length; start++)
        {
            int count = 0;
            while (count < query.Length && start + count < name.Length &&
                FoldCatalogueByte98(name[start + count]) == FoldCatalogueByte98(query[count]))
                count++;
            if (count == query.Length) return (count, start == 0);
            best = Math.Max(best, count);
        }
        return (best, false);
    }

    private static byte FoldCatalogueByte98(byte value)
        => value is >= (byte)'A' and <= (byte)'Z' ? (byte)(value + 'a' - 'A') : value;
}
#endif
