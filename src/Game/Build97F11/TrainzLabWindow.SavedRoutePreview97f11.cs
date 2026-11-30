namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private UiImage? _userRoutePreview97f11;
    private string? _userRoutePreviewSource97f11;

    private UiImage? ReadUserRoutePreview97f11(ShellRoute? route)
    {
#if TRAINZLAB_SURVEYOR_90S1
        string? source = route?.EditedThumbnail97f11;
        if (source == _userRoutePreviewSource97f11) return _userRoutePreview97f11;

        _userRoutePreview97f11?.Dispose();
        _userRoutePreview97f11 = null;
        _userRoutePreviewSource97f11 = source;
        if (source is null || source.Length != 230406 || !source.StartsWith("rgba1:", StringComparison.Ordinal))
            return null;
        byte[] pixels = new byte[RouteThumbWidth97f11 * RouteThumbHeight97f11 * 4];
        if (!Convert.TryFromBase64Chars(source.AsSpan(6), pixels, out int count) || count != pixels.Length)
            return null;
        return _userRoutePreview97f11 = UploadRouteThumbnail97f11(pixels, "user-route:thumbnail");
#else
        return null;
#endif
    }
}
