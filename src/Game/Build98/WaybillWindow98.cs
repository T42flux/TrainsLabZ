using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal sealed record WaybillRow98(string Destination, string Product, string? Icon, int Amount);
internal sealed record WaybillWindowState98(int Identity, WaybillRow98[] Rows, WaybillRow98? Selected)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? DuplicateSelectionIndex98 { get; init; }
}
internal sealed record WaybillSaved98(int NextIdentity, WaybillWindowState98? Open, WaybillRow98? LastSelection);

public sealed partial class GslHost
{
    private const string WaybillActorKey98 = "script-library:-16:11413:0";
    private const string WaybillActorSha98 = "0eca701b1ef2fee89523974549cddcc943c6ba543c0a502997bb4d97ecae22d7";
    private WaybillRow98? _lastWaybillSelection98;
    private int _nextWaybillWindow98;
    private IReadOnlyDictionary<string, string>? _waybillStrings98;
    internal WaybillWindowState98? WaybillWindow98 { get; private set; }

    private void ShowWaybills98(bool visible)
    {
        if (visible && !directMiscCamera83.Touch)
        {
            if (WaybillWindow98 is not null) return;
            var rows = ReadWaybillRows98();
            var selected=RebindWaybillSelection98(rows,_lastWaybillSelection98);
            if(selected is not null)_lastWaybillSelection98=selected;
            WaybillWindow98 = new(checked(++_nextWaybillWindow98), rows, selected);
            PostWaybillWindow98("WaybillsWindowShown");
        }
        else
        {
            WaybillWindow98 = null;
            PostWaybillWindow98("WaybillsWindowHidden");
        }
    }

    private static WaybillRow98? RebindWaybillSelection98(WaybillRow98[] rows,WaybillRow98? previous)
    {
        if(previous is null)return rows.FirstOrDefault();
        if(rows.FirstOrDefault(row=>row==previous) is { } exact)return exact;
        // A refreshed demand can differ in amount. Match a destination/product
        // only when that pair identifies a single row in the new window.
        WaybillRow98? match=null;
        foreach(var row in rows)
        {
            if(row.Destination!=previous.Destination||row.Product!=previous.Product)continue;
            if(match is not null)return rows.FirstOrDefault();
            match=row;
        }
        return match??rows.FirstOrDefault();
    }

    internal void CloseWaybillWindow98(int identity)
    {
        if (WaybillWindow98?.Identity != identity) return;
        ShowWaybills98(false);
    }

    internal void ResetWaybillWindow98()
    {
        _lastWaybillSelection98 = null;
        WaybillWindow98 = null;
    }

    private WaybillSaved98? CaptureWaybill98() => _nextWaybillWindow98 != 0 || WaybillWindow98 is not null || _lastWaybillSelection98 is not null
        ? new(_nextWaybillWindow98,WaybillWindow98,_lastWaybillSelection98) : null;

    private static void ValidateWaybill98(WaybillSaved98? saved)
    {
        if (saved is null) return;
        if (saved.NextIdentity < 0 || saved.Open is { } page && (page.Identity <= 0 || page.Identity > saved.NextIdentity ||
            page.Rows is null || page.Rows.Length > 65536 || !page.Rows.All(Valid) ||
            page.Selected is { } row && (!Valid(row) || !page.Rows.Contains(row)) ||
            page.DuplicateSelectionIndex98 is int index &&
                ((uint)index >= (uint)page.Rows.Length || page.Selected is null || page.Rows[index] != page.Selected)) ||
            saved.LastSelection is { } selection && !Valid(selection))
            throw new InvalidDataException("Invalid saved Waybill window state.");

        static bool Valid(WaybillRow98? row) => row is { Destination: not null, Product: not null };
    }

    private void RestoreWaybill98(WaybillSaved98? saved)
    {
        _nextWaybillWindow98 = saved?.NextIdentity ?? 0;
        _lastWaybillSelection98 = saved?.LastSelection;
        WaybillWindow98 = saved?.Open is { } page
            ? page with { Selected = page.DuplicateSelectionIndex98 is int index
                ? page.Rows[index] : page.Rows.FirstOrDefault(row => row == page.Selected) }
            : null;
    }

    internal void SelectWaybill98(int identity, int row)
    {
        if (WaybillWindow98 is not { } page || page.Identity != identity || (uint)row >= (uint)page.Rows.Length) return;
        _lastWaybillSelection98 = page.Rows[row];
        WaybillWindow98 = page with { Selected = _lastWaybillSelection98,
            DuplicateSelectionIndex98 = Array.IndexOf(page.Rows,_lastWaybillSelection98) == row ? null : row };
    }

    private void PostWaybillWindow98(string minor)
    {
        uint actor = AdmitInProcessServiceActor83(WaybillActorKey98, "WaybillManager", WaybillActorSha98);
        if (NativePostedRouter?.Post(actor, 0, "WaybillManager", minor) != true)
            throw new InvalidOperationException("The Waybill window event was refused.");
    }

    private WaybillRow98[] ReadWaybillRows98()
    {
        if (NativeServiceWorld?.IndustrySource83?.Industries is not { Count: > 0 } industries) return [];
        EnsureDirectIndustryLoading83();
        var products = ReadInProcessProducts83().ToDictionary(product => product.Kuid, StringComparer.Ordinal);
        var rows = new List<WaybillRow98>();
        foreach (var industry in industries)
        {
            int offset = industry.RecordOffset;
            if (directIndustryLoading83?.Runtime(offset) is not { } runtime) continue;
            foreach (var requirement in runtime.Script.Requirements(
                name => directIndustryLoading83.QueueQuantity(offset, name),
                name => runtime.Processes.HasAmount(name, false)))
            {
                string? asset = directIndustryLoading83.WaybillProduct98(offset, requirement.Queue);
                var product = asset is null ? null : products.GetValueOrDefault(asset);
                rows.Add(new(industry.Name, product?.Name ?? "", product?.Icon, requirement.Amount));
            }
        }
        return rows.ToArray();
    }

    internal string WaybillDescription98(WaybillRow98 row)
    {
        if (_waybillStrings98 is null)
        {
            string file = Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", "..", "backend", "vehicle-details-source78.json"));
            using var json = JsonDocument.Parse(File.ReadAllBytes(file));
            _waybillStrings98 = json.RootElement.GetProperty("assets").GetProperty("-3:10126:127")
                .GetProperty("config").GetProperty("string-table").EnumerateObject()
                .Where(field => field.Name.StartsWith("waybill", StringComparison.Ordinal))
                .ToDictionary(field => field.Name, field => field.Value.GetString()!, StringComparer.Ordinal);
        }
        long amount = Math.Abs((long)row.Amount);
        string group = row.Amount > 0 ? "required" : "ready";
        string destination = row.Destination.Length != 0 ? row.Destination : _waybillStrings98["waybills-unknown-location"];
        string result = row.Product.Length == 0 ? _waybillStrings98["waybills-unknown-requirement"]
            : row.Amount == 0
            ? _waybillStrings98["waybills-unknown-dest-requirement"].Replace("$0", destination, StringComparison.Ordinal)
            : amount == 1
                ? _waybillStrings98["waybill_entry_" + group + "_one"].Replace("$0", row.Product, StringComparison.Ordinal)
                    .Replace("$1", destination, StringComparison.Ordinal)
                : _waybillStrings98["waybill_entry_" + group + "_plr"].Replace("$0", amount.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                    .Replace("$1", row.Product, StringComparison.Ordinal).Replace("$2", destination, StringComparison.Ordinal);
        return System.Net.WebUtility.HtmlDecode(Regex.Replace(result, "<[^>]+>", ""));
    }
}

public sealed partial class TrainzLabWindow
{
    private const string WaybillPaper98 = "profile-rules/waybill-paper.png";
    private int _waybillIdentity98, _waybillScroll98;
    private const int WaybillVisibleRows98=4;

    private bool CloseDriverWaybillOnBack98()
    {
        if(WaybillCoveredByDriverTool98||SourceHelpOwnsInput78||_cabAccessOpen89||
            _gslHost is not { WaybillWindow98:{ } page } host)return false;
        host.CloseWaybillWindow98(page.Identity);
        return true;
    }

    private (Vector4 Bounds, float Scale) WaybillBounds98(float width, float height)
    {
        float scale = MathF.Min(DriverDp, MathF.Min(width / 711f, height / 332f));
        return (new((width - 711 * scale) * .5f, (height - 332 * scale) * .5f, 711 * scale, 332 * scale), scale);
    }

    private void LayoutWaybillWindow98(float width, float height)
    {
        if (_gslHost is not { WaybillWindow98: { } page } host || _ui is null) return;
        if (_waybillIdentity98 != page.Identity)
        {
            _waybillIdentity98 = page.Identity;
            int selectedIndex=Array.FindIndex(page.Rows,row=>ReferenceEquals(row,page.Selected));
            _waybillScroll98=Math.Max(0,selectedIndex-WaybillVisibleRows98+1);
        }
        if (!_shellArt.ContainsKey(WaybillPaper98))
            _shellArt.Add(WaybillPaper98, _ui.Load(Path.Combine(_options.AssetsDir, "ui", WaybillPaper98)));
        var (box, scale) = WaybillBounds98(width, height);
        AddControl(new UiControl { Id = "waybill-paper", Text = "", X = box.X, Y = box.Y, W = box.Z, H = box.W, HitOnly = true,
            OnClick = () => { } });
        DriverButton("waybill-close", "Close", box.X + 679 * scale, box.Y, 32 * scale, 32 * scale,
            () => host.CloseWaybillWindow98(page.Identity), "hud_cancel_but_off.png");
        const int slots = WaybillVisibleRows98;
        _waybillScroll98 = Math.Clamp(_waybillScroll98, 0, Math.Max(0, page.Rows.Length - slots));
        for (int row = 0; row < slots && row + _waybillScroll98 < page.Rows.Length; row++)
        {
            int index = row + _waybillScroll98;
            AddControl(new UiControl
            {
                Id = "waybill-row-" + index, Text = page.Rows[index].Product,
                X = box.X + 25 * scale, Y = box.Y + (24 + row * 54) * scale,
                W = 48 * scale, H = 48 * scale, HitOnly = true, OnClick = () => host.SelectWaybill98(page.Identity, index)
            });
        }
        if (page.Rows.Length > slots)
        {
            DriverButton("waybill-up", "Scroll up", box.X + 96 * scale, box.Y + 24 * scale, 24 * scale, 24 * scale,
                () => _waybillScroll98 = Math.Max(0, _waybillScroll98 - 1), "hud_ai_scrollup_off.png");
            DriverButton("waybill-down", "Scroll down", box.X + 96 * scale, box.Y + 260 * scale, 24 * scale, 24 * scale,
                () => _waybillScroll98 = Math.Min(page.Rows.Length - slots, _waybillScroll98 + 1), "hud_ai_scrolldown_off.png");
        }
    }

    private void DrawWaybillWindow98(float width, float height)
    {
        if (_gslHost is not { WaybillWindow98: { } page } host || _ui is null) return;
        var (box, scale) = WaybillBounds98(width, height);
        DriverImage(WaybillPaper98, box.X, box.Y, box.Z, box.W);
        for (int i = 0; i < WaybillVisibleRows98 && i + _waybillScroll98 < page.Rows.Length; i++)
        {
            var item = page.Rows[i + _waybillScroll98];
            if (item.Icon is not { } icon) continue;
            float shade = ReferenceEquals(item, page.Selected) ? 1f : 187f / 255f;
            DriverImage(icon, box.X + 25f * scale, box.Y + (24f + i * 54f) * scale, 48f * scale, 48f * scale,
                new(shade, shade, shade, 1f));
        }
        if (page.Selected is { } selected)
            _ui.AndroidText(box.X + 121f * scale, box.Y + 134f * scale, host.WaybillDescription98(selected),
                new(0f, 0f, 0f, 1f), scale);
        foreach (var control in _shellControls.Where(item => item.Id.StartsWith("waybill-", StringComparison.Ordinal) && item.Icon is not null))
            DrawUiSprite(control);
    }
}
