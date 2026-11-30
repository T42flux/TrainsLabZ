using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Build 98 (28 November 2026): Trainz Driver's loading page, decoded from Trainz Driver 1.0.4
/// (lib/armeabi-v7a/libtrainz_ang1gs.so and its OBB Data.ja).
/// <para>Page choice: the Driver activity's <c>GetFormFactor()</c> returns 2, which the library passes as
/// <c>-formfactor=%d</c> (0x35755c) and reads back into its form-factor global (0x36132c). The Driver page chooser
/// (0x393ad0) then always takes <c>loadingscreens/loading_driver_phone.html</c>, or
/// <c>loading_driver_save_phone.html</c> when the session's <c>session.save</c> is loaded (the same
/// global+0xc6c, +0xbe8, +8 chain the Simulator checks at 0x3899e0 with +0xbdc; the Simulator stores the loaded
/// <c>sessions/&lt;name&gt;/session.save</c> there at 0x43d9d4). Surveyor loads always take
/// <c>loading_surveyor.html</c> (0x3a9030), which has no phone variant.</para>
/// <para>HTML rules: <c>&lt;animation&gt;</c> (0x4c0f68: src, fps default 30, framecount default 1) and
/// <c>&lt;img&gt;</c> (0x4c1a94) take a percentage width of the space available; without a height attribute
/// height = srcheight x width / srcwidth. The table code is byte-identical to the Simulator's (0x4b29e8 -> 0x4c3ffc,
/// 0x4b4394 -> 0x4c59a8, 0x4adfe4 -> 0x4bf2d8); its row pass (Simulator 0x4b3b6c) makes each row the larger of its
/// content and its percentage of the table height, and cells start at their top-left corner.</para>
/// <para>Carried over from the Simulator loading decode (NativeLoadingLayout74), not decoded again here: the
/// 600-line logical canvas, the full-width table being 3 units narrower than the canvas, the 16-unit caption line
/// and the caption's column allocation and float formatter steps.</para>
/// <para>Port fit (user, 28 November 2026): the original's rows never shrink, so on a screen wider than about 1.93:1
/// the band runs off the bottom (it starts at 592 of 600 on 20:9). There the logo and train are sized from the widest
/// table at which the band still ends at the bottom of the page; the logo stays at the left edge, the train stays
/// centred and the band keeps the full width. Narrower screens get the original layout unchanged.</para></summary>
internal static class NativeDriverLoadingLayout98
{
    internal const float LogicalHeight = 600f, BandPadding = 16f, CaptionLine = 16f;
    private const float LogoWidth = .6f, LogoShape = 128f / 512f, TrainWidth = .5f, TrainShape = 192f / 384f;

    /// <summary>The full-width table (NativeLoadingLayout74.Footer: 1255 of 1258.33 units).</summary>
    internal static float TableWidth(float logicalWidth) => MathF.Max(0, MathF.Floor(logicalWidth) - 3);

    /// <summary>The width the logo and train percentages apply to: the table itself, or for the port's fit the widest
    /// table whose 5% row, logo, 10% row, train and band fill the 600 lines exactly (1155 units).</summary>
    internal static float SizeWidth(float table)
    {
        float fixedRows = LogicalHeight * .05f + LogicalHeight * .10f + CaptionLine + 2 * BandPadding;
        float limit = (LogicalHeight - fixedRows) / (LogoWidth * LogoShape + TrainWidth * TrainShape);
        return MathF.Min(table, limit);
    }

    /// <summary>Row 2 (height 15%): &lt;img src=logo_phone.tga width=60% srcwidth=512 srcheight=128&gt; after the 5% row.</summary>
    internal static (float X, float Y, float W, float H) Logo(float table)
    {
        float width = SizeWidth(table) * LogoWidth;
        float height = 128f * width / 512f;
        return (0, LogicalHeight * .05f, width, height);
    }

    /// <summary>Row 4 (height 30%) after the 10% gap row: a 25% | 50% | 25% table holding
    /// &lt;animation src=anim.tga width=100% srcwidth=384 srcheight=192 fps=12 framecount=9&gt;.</summary>
    internal static (float X, float Y, float W, float H) Animation(float table)
    {
        var logo = Logo(table);
        float top = logo.Y + MathF.Max(LogicalHeight * .15f, logo.H) + LogicalHeight * .10f;
        float width = SizeWidth(table) * TrainWidth;
        float height = 192f * width / 384f;
        return ((table - width) / 2, top, width, height);
    }

    /// <summary>Row 5 (height 40%): the band table (cellpadding 16, row bgcolor #00000040) at the top of its row.</summary>
    internal static (float X, float Y, float W, float H) Band(float table)
    {
        var animation = Animation(table);
        float top = animation.Y + MathF.Max(LogicalHeight * .30f, animation.H);
        return (0, top, table, CaptionLine + 2 * BandPadding);
    }

    /// <summary>NativeLoadingLayout74.CaptionLeft with the band's cellpadding as a parameter (32 there, 16 here):
    /// 49% | natural | 49% columns.</summary>
    internal static float CaptionLeft(float tableWidth, float textAdvance, float padding)
    {
        float side = tableWidth * .49f;
        side += 2 * padding; side += 2 * padding;
        float middle = textAdvance + 2 * padding + 1f, minimumMiddle = textAdvance + 2 * padding;
        float preferred = side + middle; preferred += side;
        float minimum = 2 * padding + minimumMiddle; minimum += 2 * padding;
        float available = MathF.Max(tableWidth, minimum);
        if (available < preferred)
        {
            float elastic = preferred - minimum;
            if (elastic > 0)
            {
                float excess = MathF.Min(preferred - available, elastic);
                float share = (side - 2 * padding) / elastic;
                float reduction = excess * share; reduction += .9f;
                side -= (int)reduction;
            }
        }
        return side + padding;
    }

    internal static (float X, float Y, float W, float H) Pixels((float X, float Y, float W, float H) rect, float d)
        => (rect.X * d, rect.Y * d, rect.W * d, rect.H * d);
}

public sealed partial class TrainzLabWindow
{
    private const string LoadingSurveyorBackground98 = "loading_surveyor_bg98.jpg";
    private readonly Dictionary<string, string> _loadingCaptions98 = new(StringComparer.Ordinal);

    /// <summary>The current load opens Surveyor (the original's loading_surveyor.html).</summary>
    private bool SurveyorLoading98 =>
#if TRAINZLAB_SURVEYOR_90S1
        _surveyorPending90 is not null || _browserSurveyorEntry98 is not null;
#else
        false;
#endif

    /// <summary>The band caption: $menu_loading_surveyor, $menu_loading_driver_save while a saved session is being
    /// restored (the port's session.save request), otherwise $menu_loading_driver.</summary>
    private string LoadingBandText98 => SurveyorLoading98
        ? LoadingCaption98("$menu_loading_surveyor", "Loading Surveyor...")
        : _browserPendingRestore is not null
            ? LoadingCaption98("$menu_loading_driver_save", "Restoring session...")
            : LoadingCaption98("$menu_loading_driver", "Loading Driver...");

    private string LoadingCaption98(string key, string fallback)
    {
        if (_loadingCaptions98.TryGetValue(key, out var text)) return text;
        text = fallback;
        try { text = NativeDriverMessageText.Load(_options.AssetsDir).InterfaceText98(key); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            System.Text.Json.JsonException) { }
        return _loadingCaptions98[key] = text.Length > 0 ? text : fallback;
    }

    /// <summary>Trainz Driver's loading_driver_phone.html / loading_driver_save_phone.html. The port keeps its own
    /// Trainz Simulator logo art (logo_generic.tga, also 512 x 128) where the Driver page names logo_phone.tga.</summary>
    private void DrawDriverLoadingPage98(float w, float h, float d)
    {
        var ui = _ui!;
        // <img src=bg_driver.jpg width=100% height=100%> in the first body.
        ui.Image(_loadingSourceBackground74!, 0, 0, w, h, Vector4.One);
        float table = NativeDriverLoadingLayout98.TableWidth(w / d);
        var logo = NativeDriverLoadingLayout98.Pixels(NativeDriverLoadingLayout98.Logo(table), d);
        _loadingSourceLogoDraw74 = logo;
        ui.Image(_loadingSourceLogo74!, logo.X, logo.Y, logo.W, logo.H, Vector4.One);
        var train = NativeDriverLoadingLayout98.Pixels(NativeDriverLoadingLayout98.Animation(table), d);
        if (_loadingSteam93[LoadingSteamAnimation93.Frame(_shellWall.Elapsed.TotalSeconds - _loadingSteamStarted93)] is { } frame)
            ui.Image(frame, train.X, train.Y, train.W, train.H, Vector4.One);
        var band = NativeDriverLoadingLayout98.Pixels(NativeDriverLoadingLayout98.Band(table), d);
        _loadingSourceFooterDraw74 = band;
        ui.Rect(band.X, band.Y, band.W, band.H, new(0, 0, 0, 64f / 255f));
        string caption = LoadingBandText;
        float captionWidth = ui.AndroidTextWidth(caption, d, NativeLoadingLayout74.CaptionFontFlags);
        float captionLeft = NativeDriverLoadingLayout98.CaptionLeft(band.W / d, captionWidth / d,
            NativeDriverLoadingLayout98.BandPadding) / (1f / 3f) * (d / 3f);
        ui.AndroidText(band.X + captionLeft, band.Y + NativeDriverLoadingLayout98.BandPadding * d, caption,
            Vector4.One, d, 1, 1, NativeLoadingLayout74.CaptionFontFlags);
    }
}
