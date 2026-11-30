#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    internal readonly record struct AdvancedCriterion98(int Type, string Value);
    internal sealed record FilterPreset98(string Name, string Keyword, AdvancedCriterion98[] Criteria);
    internal sealed record FilterPick98(string Key, string Name);
    internal sealed record FilterLibrary98(string Schema, FilterPreset98[] Filters, FilterPreset98[] History, FilterPick98[] Picks, bool DefaultsCreated = false);

    private static readonly (int Type, string Label, int Mode)[] FilterTypes98 =
    {
        (0,"Asset KUID",0), (1,"Author",0), (2,"Built-in",3), (3,"Category",1),
        (4,"Date installed",2), (5,"Date modified",2), (6,"Era",1), (7,"Faulty",3),
        (8,"Warnings",3), (9,"Missing dependencies",3), (10,"Faulty dependencies",3),
        (11,"Keywords",0), (12,"Locally modified",3), (13,"Location",1), (14,"Name",0),
        (17,"Out of date",3), (18,"Rating",1), (19,"Region",1), (20,"Minimum build version",0),
        (21,"Scripted",3), (23,"AND",4), (24,"AND NOT",4), (25,"OR",4),
    };
    internal static bool KnownFilterCriterion98(int type) => FilterTypes98.Any(row => row.Type == type);
    private readonly List<AdvancedCriterion98> _advancedCriteria98 = new();
    private FilterLibrary98? _filterLibrary98;
    private FilterLibrary98 FilterLibrary => _filterLibrary98 ??= _editor.Preferences93?.LoadFilterLibrary98() ?? EmptyFilterLibrary98();
    internal static FilterLibrary98 EmptyFilterLibrary98() => new("trainslabz-surveyor-search/1", [], [], []);
    private sealed record FilterMenu98(float X, float Y, float Width, (string Label, Action Select)[] Options, int DateRow = -1);
    private FilterMenu98? _filterMenu98;
    private int _filterMenuScroll98, _filterScroll98, _filterMove98 = -1;
    private bool _filterNaming98, _filterReplacePrompt98, _pickThumbs98;
    private string? _filterTitle98;
    private DateOnly _filterMonth98;
    private readonly Dictionary<string, FilterPick98> _filterSources98 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _filterMoveSources98 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (int Slot,bool Populated,float X,float Y)> _filterBookmarkHits98 = new(StringComparer.Ordinal);
    private FilterPick98? _filterDrag98;
    private string? _filterBookmarkCapture98;
    private int _filterMoveCapture98 = -1;
    private float _filterCriteriaTop98;
    internal double AdvancedBookmarkPressed98 { get; private set; }
    private (float X,float Y,float W,float H) _filterDrop98;
    private float _filterDensity98;
    private object? _filterStockSource98;
    private IReadOnlyDictionary<string,string>? _filterStockKeys98;

    private IReadOnlyDictionary<string,string> FilterStockKeys98()
    {
        var source=_editor.NativeStockTypes97f10();
        if(!ReferenceEquals(source,_filterStockSource98))
        {
            _filterStockKeys98=source.ToDictionary(item=>item.Stock.Key.ToString(),
                item=>item.Stock.Vehicle.Resource.ToString(),StringComparer.Ordinal);
            _filterStockSource98=source;
        }
        return _filterStockKeys98!;
    }

    // Registration modes and admission flags are the ANG1 0x7a0360 / 0x249410 table.
    partial void MatchAdvancedFilter98(string key, string name, IReadOnlyList<AdvancedCriterion98> rows, ref bool accepted);
    partial void ReadAdvancedFilterChoices98(int type, ref IReadOnlyList<(string Value, string Label)> choices);
    partial void ReadAdvancedFilterSupport98(int type, ref bool supported);
    partial void ReadAdvancedBookmark98(int slot, ref bool populated);
    partial void ActivateAdvancedBookmark98(int slot, string action);

    internal bool AcceptAdvancedFilter98(string key, string name)
    {
        bool accepted = true;
        MatchAdvancedFilter98(key, name, _advancedCriteria98, ref accepted);
        return accepted;
    }

    private void CommitFilterLibrary98(FilterLibrary98 value)
    {
        _editor.Preferences93?.SaveFilterLibrary98(value);
        _filterLibrary98 = value;
    }

    private void SeedAdvancedFilters98()
    {
        var library = FilterLibrary;
        if (library.DefaultsCreated) return;
        // ANG1 0x24b5ac seeds search-filters on first use.
        var defaults = new List<FilterPreset98>
        {
            new("Favorite Content","",[new(18,"$srch_rating_five")]),
            new("Today","",[new(4,""),new(25,""),new(5,"")]),
        };
        if (_localContent90?.SearchFilterAuthor98 is { } user)
            defaults.Add(new("My Content","",[new(1,"#"+user.ToString(CultureInfo.InvariantCulture))]));
        CommitFilterLibrary98(library with { DefaultsCreated = true, Filters = library.Filters.Concat(defaults)
            .DistinctBy(preset => preset.Name,StringComparer.OrdinalIgnoreCase).ToArray() });
    }

    private void RefreshAdvancedFilter98()
    {
        FilterApplied96 = true;
        _assetPage90 = _listScroll93 = _paintScroll94 = 0;
    }

    private void RememberAdvancedFilter98()
    {
        if (Search.Length == 0 && !_advancedCriteria98.Any(row => row.Value.Length != 0)) return;
        var previous = FilterLibrary;
        var current = new FilterPreset98(Search.Length > 0 ? Search : string.Join(", ", _advancedCriteria98
            .Where(row => row.Value.Length > 0)
            .Select(row => $"{FilterTypes98.First(type => type.Type == row.Type).Label} {row.Value}")), Search, _advancedCriteria98.ToArray());
        if (previous.History.FirstOrDefault() is { } first && first.Keyword == current.Keyword && first.Criteria.SequenceEqual(current.Criteria)) return;
        CommitFilterLibrary98(previous with { History = previous.History
            .Where(item => item.Keyword != current.Keyword || !item.Criteria.SequenceEqual(current.Criteria)).Prepend(current).ToArray() });
    }

    private void ResetAdvancedFilter98(FilterPreset98? preset = null)
    {
        RememberAdvancedFilter98();
        Search = preset?.Keyword ?? "";
        Text90("search").Clear();
        Text90("search").InsertText(Search);
        for (int i = 0; i < _advancedCriteria98.Count; i++) _text90.Remove(FilterTextKey98(i));
        _advancedCriteria98.Clear();
        if (preset is not null) _advancedCriteria98.AddRange(preset.Criteria);
        _filterTitle98 = preset?.Name;
        _filterScroll98 = 0;
        _filterMove98 = -1;
        RefreshAdvancedFilter98();
    }

    private void SaveCurrentFilter98(bool replace = false)
    {
        string label = Text90("advanced-filter-name").Text.Trim();
        if (label.Length == 0) return;
        var previous = FilterLibrary;
        if (!replace && previous.Filters.Any(item => item.Name.Equals(label,StringComparison.OrdinalIgnoreCase)))
        {
            _filterReplacePrompt98 = true;
            return;
        }
        var preset = new FilterPreset98(label, Search, _advancedCriteria98.ToArray());
        CommitFilterLibrary98(previous with { Filters = previous.Filters
            .Where(item => !item.Name.Equals(label, StringComparison.OrdinalIgnoreCase)).Append(preset).ToArray() });
        _filterNaming98 = false;
        _filterReplacePrompt98 = false;
        _filterTitle98 = label;
    }

    private static string FilterTextKey98(int index) => $"advanced-filter-row:{index}";

    private void UpdateAdvancedFilterText98(string field)
    {
        const string prefix = "advanced-filter-row:";
        if (field.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(field.AsSpan(prefix.Length), out int row) &&
            row >= 0 && row < _advancedCriteria98.Count) SetCriterionValue98(row, Text90(field).Text);
    }

    private void SetCriterionValue98(int row, string value)
    {
        _advancedCriteria98[row] = _advancedCriteria98[row] with { Value = value };
        RefreshAdvancedFilter98();
    }

    private void ChangeCriterion98(int row, int type)
    {
        _text90.Remove(FilterTextKey98(row));
        _advancedCriteria98[row] = new(type, "");
        RefreshAdvancedFilter98();
    }

    private void MoveCriterion98(int row)
    {
        int from = _filterMove98;
        _filterMove98 = from < 0 ? row : -1;
        if (from < 0 || from == row) return;
        ReorderCriterion98(from,row);
    }

    private void ReorderCriterion98(int from,int row)
    {
        var value = _advancedCriteria98[from];
        _advancedCriteria98.RemoveAt(from);
        _advancedCriteria98.Insert(row, value);
        for (int i = Math.Min(row, from); i <= Math.Max(row, from); i++) _text90.Remove(FilterTextKey98(i));
        _filterMove98 = -1;
        RefreshAdvancedFilter98();
    }

    private void RemoveCriterion98(int row)
    {
        _advancedCriteria98.RemoveAt(row);
        _filterMove98 = -1;
        for (int i = row; i <= _advancedCriteria98.Count; i++) _text90.Remove(FilterTextKey98(i));
        RefreshAdvancedFilter98();
    }

    private void ShowFilterMenu98(float x, float y, float width, IEnumerable<(string Label, Action Select)> options)
    {
        _filterMenu98 = new(x, y, width, options.ToArray());
        _filterMenuScroll98 = 0;
    }

    internal bool DismissAdvancedFilterOverlay98()
    {
        if (!KeywordPane98 || (_filterMenu98 is null && !_filterNaming98)) return false;
        EndTextEntry90();
        _filterMenu98 = null;
        _filterNaming98 = _filterReplacePrompt98 = false;
        return true;
    }

    private void ShowSavedFilters98(float y)
    {
        RememberAdvancedFilter98();
        var library = FilterLibrary;
        var rows = library.History.Select(item => ($"{item.Name} (History)", (Action)(() => ResetAdvancedFilter98(item)))).ToList();
        if (library.Filters.Length != 0)
        {
            rows.AddRange(library.Filters.OrderBy(item => item.Name,StringComparer.OrdinalIgnoreCase)
                .Select(item => ($"{item.Name} (Filter)",(Action)(() => ResetAdvancedFilter98(item)))));
            rows.Add(("Delete a filter", () => ShowFilterMenu98(112,y,172,
                library.Filters.Select(item => (item.Name, (Action)(() =>
                    CommitFilterLibrary98(library with { Filters = library.Filters.Where(saved => saved != item).ToArray() })))))));
        }
        if (rows.Count > 0) ShowFilterMenu98(52,y,234,rows);
    }

    private void BookmarkFilterClick98(int slot, bool populated, float x, float y, bool context = false)
    {
        if (populated && !context) { ActivateAdvancedBookmark98(slot,"Go"); return; }
        var menu = new List<(string Label, Action Select)> { ("Set", () => ActivateAdvancedBookmark98(slot,"Set")) };
        if (populated)
        {
            menu.Add(("Go", () => ActivateAdvancedBookmark98(slot,"Go")));
            menu.Add(("Clear", () => ActivateAdvancedBookmark98(slot,"Clear")));
        }
        ShowFilterMenu98(x,y,90,menu);
    }

    private void BeginAdvancedFilterLayout98(float density)
    {
        _filterSources98.Clear();
        _filterMoveSources98.Clear();
        _filterBookmarkHits98.Clear();
        _filterDensity98 = density;
        _filterDrop98 = default;
    }

    private void RegisterAdvancedPickSource98(string id, string key, string name)
    {
        if (!KeywordPane98 || !TryFilterKuid98(key,out _)) return;
        _filterSources98[id] = new(key,name);
    }

    private static bool TryFilterKuid98(string key,out SurveyorNativeKuid kuid)
    {
        kuid = default;
        string[] words = key.Split(':');
        if (words.Length != 3 || !int.TryParse(words[0],out int user) || !uint.TryParse(words[1],out uint content) ||
            !byte.TryParse(words[2],out byte version) || version > 127) return false;
        if (user is < -0x1000000 or >= 0x1000000) return false;
        kuid = new(content,(unchecked((uint)user)&0x1ffffff)|((uint)version<<25));
        return true;
    }

    private void SelectFilterPick98(FilterPick98 entry)
    {
        if (!TryFilterKuid98(entry.Key,out var key)) return;
        void Open(string group) => SelectGroup93(Array.FindIndex(Groups93,item => item.Com == group));
        if (_editor.GroundPalette18.Contains(key))
        {
            Open("M_PT");
            SelectPaintAsset18(key);
        }
        else if (_editor.TrackPalette18.Contains(key))
        {
            bool rail = _editor.SplineClass96(key) == "rail";
            if (rail) TrackMode96 = 0;
            else SplineMode96 = true;
            Open(rail?"M_TK":"M_OB");
            SelectTrackAsset18(key);
        }
        // An attached asset can also have a generic preview mesh. Its
        // typed placement owner takes priority when reopening a KUID.
        else if (_editor.TracksideTemplates97(true).Any(asset => asset.Key == key))
        {
            TrackMode96 = 2;
            Open("M_TK");
            SelectTrackside97(key);
        }
        else if (_editor.TracksideTemplates97(false).Any(asset => asset.Key == key))
        {
            TrackMode96 = 1;
            Open("M_TK");
            SelectTrackside97(key);
        }
        else if (_editor.Palette.Any(asset => asset.Key == key))
        {
            SplineMode96 = false;
            Open("M_OB");
            SelectAsset(key);
        }
        else if (_editor.NativeStockTypes97f10().FirstOrDefault(item => item.Stock.Vehicle.Resource == key).Stock is { } stock)
        {
            Open("M_TN");
            SetTrainMode98(false);
            SelectTrainStock98(stock.Key);
            ArmTrainAdd97f5();
        }
    }

    private string? FilterPickThumbnail98(FilterPick98 item)
    {
        string image = "sv94g:"+item.Key;
        if (ThumbnailAvailable94?.Invoke(image) == true) return image;
        return TryFilterKuid98(item.Key,out var key)&&
            _editor.NativeStockTypes97f10().FirstOrDefault(candidate=>candidate.Stock.Vehicle.Resource==key).Stock is { } stock
            ?TrainIconFor97f10(stock.Key.ToString()):null;
    }

    private void SortFilterPicks98(bool ascending)
    {
        var library = FilterLibrary;
        var order = ascending ? library.Picks.OrderBy(item => item.Name,StringComparer.OrdinalIgnoreCase) :
            library.Picks.OrderByDescending(item => item.Name,StringComparer.OrdinalIgnoreCase);
        CommitFilterLibrary98(library with { Picks = order.ToArray() });
    }

    internal void CancelAdvancedFilterPointer98()
    {
        _filterDrag98 = null;
        _filterBookmarkCapture98 = null;
        _filterMoveCapture98 = -1;
    }

    internal bool BeginAdvancedFilterDrag98(float x,float y,double now)
    {
        CancelAdvancedFilterPointer98();
        if (!KeywordPane98 || !OriginalMode93) return false;
        var control = _controls.LastOrDefault(control => control.Contains(x,y));
        if (control is not { Enabled:true }) return false;
        if (_filterBookmarkHits98.ContainsKey(control.Id))
        {
            _filterBookmarkCapture98 = control.Id;
            AdvancedBookmarkPressed98 = now;
            return true;
        }
        if (_filterMoveSources98.TryGetValue(control.Id,out var row))
        {
            _filterMoveCapture98 = row;
            return true;
        }
        if (_filterSources98.TryGetValue(control.Id,out var source)) _filterDrag98 = source;
        return false;
    }

    internal void ContextAdvancedBookmark98(float x,float y)
    {
        if (!KeywordPane98 || !OriginalMode93) return;
        var control = _controls.LastOrDefault(control => control.Contains(x,y));
        if (control is { Enabled:true } && _filterBookmarkHits98.TryGetValue(control.Id,out var bookmark))
            BookmarkFilterClick98(bookmark.Slot,bookmark.Populated,bookmark.X,bookmark.Y,context:true);
    }

    internal bool EndAdvancedBookmarkPointer98(float x,float y,bool context)
    {
        if (_filterBookmarkCapture98 is not { } capture) return false;
        _filterBookmarkCapture98 = null;
        if (!KeywordPane98 || !OriginalMode93) return true;
        var control = _controls.LastOrDefault(control => control.Contains(x,y));
        if (control is { Enabled:true } && control.Id == capture && _filterBookmarkHits98.TryGetValue(capture,out var bookmark))
            BookmarkFilterClick98(bookmark.Slot,bookmark.Populated,bookmark.X,bookmark.Y,context);
        return true;
    }

    internal bool EndAdvancedFilterDrag98(float x,float y)
    {
        if (_filterMoveCapture98 >= 0)
        {
            int from = _filterMoveCapture98;
            _filterMoveCapture98 = -1;
            int row = (int)MathF.Floor((y / _filterDensity98 - _filterCriteriaTop98)/30);
            if (KeywordPane98 && OriginalMode93 && x >= 0 && x < 286*_filterDensity98 &&
                from < _advancedCriteria98.Count && row >= 0 && row < _advancedCriteria98.Count)
            {
                if (row == from) MoveCriterion98(row);
                else ReorderCriterion98(from,row);
            }
            return true;
        }
        var source = _filterDrag98;
        _filterDrag98 = null;
        var drop = _filterDrop98;
        if (source is null || x < drop.X || y < drop.Y || x >= drop.X + drop.W || y >= drop.Y + drop.H) return false;
        var library = FilterLibrary;
        if (!library.Picks.Any(item => item.Key == source.Key))
            CommitFilterLibrary98(library with { Picks = library.Picks.Append(source).ToArray() });
        return true;
    }

    private void LayoutAdvancedFilter98(Visual93 visual, Hit93 hit, float width, float height, float paneTop)
    {
        if (!KeywordPane98) return;
        const float paneWidth = 310, rowStep = 30, pickRowHeight = 20;
        var library = FilterLibrary;
        var picks = library.Picks;
        float offset = _advancedCriteria98.Count * rowStep;
        int pickLines = _pickThumbs98 ? Math.Max(1,(picks.Length + 3)/4) : Math.Max(1,picks.Length);
        float pickLineHeight = _pickThumbs98 ? 58 : pickRowHeight;
        float fullHeight = 198 + offset + pickLines * pickLineHeight;
        float paneHeight = MathF.Min(fullHeight, MathF.Max(0, height - paneTop));
        int maxScroll = Math.Max(0,(int)MathF.Ceiling((fullHeight - paneHeight) / pickRowHeight));
        _filterScroll98 = Math.Clamp(_filterScroll98,0,maxScroll);
        float y = paneTop + 8 - _filterScroll98 * pickRowHeight;
        _filterCriteriaTop98 = y+60;
        bool Visible(float top,float size) => top >= paneTop && top + size <= paneTop + paneHeight;
        visual("panel",0,paneTop,paneWidth,paneHeight);
        hit("sv98-keyword-pane",0,paneTop,paneWidth,paneHeight,() => _filterMenu98 = null);

        void Heading(string label,float top,float frameOffset=0)
        {
            if (!Visible(top,20)) return;
            visual("image",8,top+frameOffset,280,16,"profile-rules/surveyor-title-trains.png");
            visual("text",12,top,244,18,null,label);
        }
        void Field(string id,float x,float top,float w,string value,Action action,bool enabled=true,bool arrow=false,bool caret=false)
        {
            if (!Visible(top,20)) return;
            Well97f10(visual,x,top,w,20);
            visual("text",x+4,top,w-(arrow?20:8),20,null,value+(caret?"|":""),false,enabled);
            if (arrow) visual("image",x+w-18,top+2,16,16,"hud_sv93_arrowdown_off.png");
            hit(id,x,top,w,20,action,enabled);
        }
        void Icon(string id,string art,float x,float top,float size,Action action,bool selected=false)
        {
            if (!Visible(top,size)) return;
            visual("sv98-radio",x,top,size,size,art,id,selected);
            hit(id,x,top,size,size,action,true,selected);
        }
        void Button(string id,string label,float x,float top,Action action)
        {
            if (!Visible(top,32)) return;
            visual("sv98-text-button",x,top,80,32,null,id);
            visual("textc",x,top+8,80,16,null,label);
            hit(id,x,top,80,32,action);
        }

        Heading(_filterTitle98??"Content Search Filter",y);
        const string arrow = "hud_sv93_arrowdown_off.png|hud_sv93_arrowdown_on.png";
        Icon("sv98-filter-load",arrow,260,y-4,24,() => ShowSavedFilters98(y+20));
        Field("sv98-keyword",12,y+30,270,Text90("search").DisplayText,() => _textFocus90="search",caret:_textFocus90=="search");

        for (int i = 0; i < _advancedCriteria98.Count; i++)
        {
            int row = i;
            float rowY = y+60+row*rowStep;
            if (!Visible(rowY,26)) continue;
            var criterion = _advancedCriteria98[row];
            var type = FilterTypes98.First(entry => entry.Type == criterion.Type);
            string moveId = $"sv98-filter-move:{row}";
            _filterMoveSources98[moveId] = row;
            Icon(moveId,"hud_sv93_move_but_off.png|hud_sv93_move_but_on.png",8,rowY,26,
                () => MoveCriterion98(row),_filterMove98==row);
            Field($"sv98-filter-type:{row}",38,rowY+3,108,type.Label,() => ShowFilterMenu98(38,rowY+23,164,
                FilterTypes98.Select(entry => (entry.Label,(Action)(() => ChangeCriterion98(row,entry.Type))))),arrow:true);
            bool supported = true;
            ReadAdvancedFilterSupport98(type.Type,ref supported);
            string field = FilterTextKey98(row);
            if (type.Mode == 0)
                Field(field,156,rowY+3,100,Text90(field,criterion.Value).DisplayText,() => _textFocus90=field,supported,caret:_textFocus90==field);
            else if (type.Mode == 2)
                Field(field,156,rowY+3,100,criterion.Value,() => OpenFilterDate98(row,156,rowY+23),arrow:true);
            else if (type.Mode is 1 or 3)
            {
                IReadOnlyList<(string Value,string Label)> choices = type.Mode == 3 ? [("1","True"),("0","False")] : [];
                if (type.Mode == 1) ReadAdvancedFilterChoices98(type.Type,ref choices);
                string value = choices.FirstOrDefault(item => item.Value == criterion.Value).Label ??
                    (criterion.Value == "$srch_rating_five" ? "Five stars" : criterion.Value);
                Field(field,156,rowY+3,100,value,() => ShowFilterMenu98(146,rowY+23,140,
                    choices.Select(item => (item.Label,(Action)(() => SetCriterionValue98(row,item.Value))))),supported&&choices.Count>0,arrow:true);
            }
            Icon($"sv98-filter-remove:{row}","hud_sv93_delete_but_off.png|hud_sv93_delete_but_on.png",260,rowY,26,() => RemoveCriterion98(row));
        }
        Icon("sv98-filter-add","hud_sv93_add_but_off.png|hud_sv93_add_but_on.png",10,y+60+offset,26,() =>
        {
            _advancedCriteria98.Add(new(14,""));
            RefreshAdvancedFilter98();
        });
        Button("sv98-keyword-clear","Clear",120,y+80+offset,() => ResetAdvancedFilter98());
        Button("sv98-filter-save","Save",206,y+80+offset,() =>
        {
            _filterNaming98 = true;
            _filterReplacePrompt98 = false;
            _filterMenu98 = null;
            Text90("advanced-filter-name").Clear();
            _textFocus90 = "advanced-filter-name";
        });
        Heading("Bookmarks",y+120+offset,2);
        for (int i = 0; i < 10; i++)
        {
            int slot = (i+1)%10;
            bool populated = false;
            ReadAdvancedBookmark98(slot,ref populated);
            float x = 25+i*25, top = y+144+offset;
            string id = $"sv98-filter-bookmark:{slot}";
            _filterBookmarkHits98[id] = (slot,populated,x,top+20);
            // Build 98: texture 6328 = Surveyor/GUI/bookmark_but_off/on/down.tga (same pixels as railyard_bookmark_*);
            // the original buttons carry no digits.
            Icon(id,"railyard_bookmark_off.png|railyard_bookmark_on.png|railyard_bookmark_down.png",x,top,20,
                () => BookmarkFilterClick98(slot,populated,x,top+20),populated);
        }

        Heading("Pick list",y+170+offset,2); // Build 98: $srch_picklist_title
        Icon("sv98-filter-pick-menu",arrow,260,y+168+offset,24,() => ShowFilterMenu98(112,y+192+offset,174,
        [(_pickThumbs98?"View List":"View Thumbnails",() => _pickThumbs98 = !_pickThumbs98),
         ("Sort Ascending",() => SortFilterPicks98(true)),("Sort Descending",() => SortFilterPicks98(false))]));
        float pickY = y + 190 + offset;
        float pickTop = MathF.Max(paneTop,pickY), pickBottom = MathF.Min(paneTop+paneHeight,pickY+pickLines*pickLineHeight);
        if (pickBottom > pickTop)
        {
            Well97f10(visual,12,pickTop,274,pickBottom-pickTop);
            _filterDrop98 = (12*_filterDensity98,pickTop*_filterDensity98,274*_filterDensity98,(pickBottom-pickTop)*_filterDensity98);
            for (int i = 0; i < picks.Length; i++)
            {
                FilterPick98 item = picks[i];
                float px = _pickThumbs98 ? 14 + i%4*67 : 14;
                float py = pickY + (_pickThumbs98 ? i/4 : i)*pickLineHeight;
                float pw = _pickThumbs98 ? 67 : 270;
                if (!Visible(py,pickLineHeight)) continue;
                if (_pickThumbs98 && FilterPickThumbnail98(item) is { } thumbnail)
                    visual("image",px+10,py+1,46,40,thumbnail);
                visual("text",px+2,py+(_pickThumbs98?40:0),pw-4,18,null,item.Name);
                hit("sv98-filter-pick:"+item.Key,px,py,pw,pickLineHeight,() => SelectFilterPick98(item));
            }
        }
        // Build 98: DlgSearchPanelMobile's vscroll (290,0,16,186) is always shown, as on IMG_20261020_203401.
        if (maxScroll > 0)
            ScrollBar97f11(visual,hit,"advanced-filter",0,paneTop,306,paneTop+paneHeight,
                _filterScroll98,Math.Max(1,(int)(paneHeight/pickRowHeight)),Math.Max(1,(int)(paneHeight/pickRowHeight))+maxScroll,
                value => _filterScroll98 = value);
        else visual("scroll-rail",290,paneTop+4,16,paneHeight-8);
        visual("sv350-scroll-up",290,paneTop,16,16,null,"sv98-filter-up");
        visual("sv350-scroll-down",290,paneTop+paneHeight-16,16,16,null,"sv98-filter-down");
        hit("sv98-filter-up",290,paneTop,16,16,() => _filterScroll98=Math.Max(0,_filterScroll98-1),_filterScroll98>0);
        hit("sv98-filter-down",290,paneTop+paneHeight-16,16,16,
            () => _filterScroll98=Math.Min(maxScroll,_filterScroll98+1),_filterScroll98<maxScroll);
        LayoutFilterOverlay98(visual,hit,width,height,paneTop);
    }

    private void OpenFilterDate98(int row,float x,float y)
    {
        var date = DateOnly.TryParseExact(_advancedCriteria98[row].Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,
            DateTimeStyles.None,out var current) ? current : DateOnly.FromDateTime(DateTime.Today);
        _filterMonth98 = new(date.Year,date.Month,1);
        _filterMenu98 = new(x,y,166,[],row);
    }

    private void LayoutFilterOverlay98(Visual93 visual,Hit93 hit,float width,float height,float paneTop)
    {
        if (_filterNaming98)
        {
            float y = Math.Clamp(paneTop+62,paneTop,Math.Max(paneTop,height-86));
            hit("sv98-filter-name-modal",0,0,width,height,null);
            visual("panel",12,y,274,86);
            hit("sv98-filter-name-block",12,y,274,86,null);
            if (_filterReplacePrompt98)
                visual("text",20,y+9,254,34,null,"A filter already has this name. Replace it?");
            else
            {
                visual("text",20,y+4,254,18,null,"Enter a name for this filter");
                Well97f10(visual,20,y+25,256,20);
                visual("text",24,y+25,248,20,null,Text90("advanced-filter-name").DisplayText+(_textFocus90=="advanced-filter-name"?"|":""));
                hit("sv98-filter-name",20,y+25,256,20,() => _textFocus90="advanced-filter-name");
            }
            visual("textc",107,y+51,78,24,null,"Cancel");
            visual("textc",195,y+51,78,24,null,_filterReplacePrompt98?"Replace":"Save");
            hit("sv98-filter-name-cancel",107,y+51,78,24,() =>
            {
                if (_filterReplacePrompt98) { _filterReplacePrompt98=false; _textFocus90="advanced-filter-name"; }
                else _filterNaming98=false;
            });
            hit("sv98-filter-name-save",195,y+51,78,24,() => SaveCurrentFilter98(_filterReplacePrompt98));
            return;
        }
        if (_filterMenu98 is not { } menu) return;
        const float rowHeight = 20;
        int shown = Math.Min(menu.Options.Length,Math.Max(1,(int)((height-paneTop)/rowHeight)-2));
        _filterMenuScroll98 = Math.Clamp(_filterMenuScroll98,0,menu.Options.Length-shown);
        bool scrolling = menu.Options.Length > shown;
        float h = menu.DateRow >= 0 ? 172 : Math.Max(1,shown+(scrolling?2:0))*rowHeight;
        float x = Math.Clamp(menu.X,0,Math.Max(0,width-menu.Width));
        float y0 = Math.Clamp(menu.Y,paneTop,Math.Max(paneTop,height-h));
        visual("panel",x,y0,menu.Width,h);
        hit("sv98-filter-menu-block",x,y0,menu.Width,h,null);
        if (menu.DateRow >= 0)
        {
            visual("textc",x+20,y0,menu.Width-40,20,null,_filterMonth98.ToString("MMMM yyyy",CultureInfo.CurrentCulture));
            Option("month-prev","<",x,y0,20,() => _filterMonth98=_filterMonth98.AddMonths(-1));
            Option("month-next",">",x+menu.Width-20,y0,20,() => _filterMonth98=_filterMonth98.AddMonths(1));
            int weekday = (int)_filterMonth98.DayOfWeek;
            int days = DateTime.DaysInMonth(_filterMonth98.Year,_filterMonth98.Month);
            for (int i = 0; i < days; i++)
            {
                DateOnly date = _filterMonth98.AddDays(i);
                int cell = weekday + i;
                Option("date:"+i,date.Day.ToString(CultureInfo.InvariantCulture),x+4+cell%7*23,y0+24+cell/7*22,23,() =>
                {
                    SetCriterionValue98(menu.DateRow,date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
                    _filterMenu98 = null;
                });
            }
            return;
        }
        if (scrolling) Option("menu-up","▲",x,y0,menu.Width,() => _filterMenuScroll98=Math.Max(0,_filterMenuScroll98-shown));
        for (int i = 0; i < shown; i++)
        {
            var option = menu.Options[_filterMenuScroll98+i];
            Option("menu:"+i,option.Label,x+4,y0+(i+(scrolling?1:0))*rowHeight,menu.Width-8,() =>
            {
                _filterMenu98 = null;
                option.Select();
            });
        }
        if (scrolling) Option("menu-down","▼",x,y0+(shown+1)*rowHeight,menu.Width,
            () => _filterMenuScroll98=Math.Min(menu.Options.Length-shown,_filterMenuScroll98+shown));

        void Option(string id,string text,float ox,float oy,float ow,Action action)
        {
            visual("text",ox+3,oy,ow-6,rowHeight,null,text);
            hit("sv98-filter-"+id,ox,oy,ow,rowHeight,action);
        }
    }
}

public sealed partial class SurveyorPreferences93
{
    private string FilterLibraryPath98 => Path.Combine(Path.GetDirectoryName(_path)!,"surveyor-search-filter98.json");

    internal SurveyorEditorDesktop.FilterLibrary98 LoadFilterLibrary98()
    {
        string path = FilterLibraryPath98;
        NoLinks(path);
        if (!File.Exists(path)) return SurveyorEditorDesktop.EmptyFilterLibrary98();
        var library = JsonSerializer.Deserialize<SurveyorEditorDesktop.FilterLibrary98>(File.ReadAllBytes(path));
        if (library is null || library.Schema != SurveyorEditorDesktop.EmptyFilterLibrary98().Schema ||
            library.Filters is null || library.History is null || library.Picks is null ||
            library.Filters.Concat(library.History).Any(preset => preset?.Name is null || preset.Keyword is null ||
                preset.Criteria is null || preset.Criteria.Any(row => row.Value is null || !SurveyorEditorDesktop.KnownFilterCriterion98(row.Type))) ||
            library.Picks.Any(pick => pick?.Key is null || pick.Name is null))
            throw new InvalidDataException("Unknown Surveyor search filter preferences.");
        return library;
    }

    internal void SaveFilterLibrary98(SurveyorEditorDesktop.FilterLibrary98 library)
    {
        if (Environment.CurrentManagedThreadId != _thread) throw new InvalidOperationException("Preferences require their editor owner thread.");
        string path = FilterLibraryPath98;
        NoLinks(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        NoLinks(path);
        string stage = path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var stream = new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                JsonSerializer.Serialize(stream,library);
                stream.Flush(true);
            }
            File.Move(stage,path,true);
        }
        finally { if (File.Exists(stage)) File.Delete(stage); }
    }
}
#endif
