#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record SurveyorOrderQueue98(string Suffix, RuleText98[] Commands, Action<int> Insert,
        Action<int, int?> Move, bool Repeat, NativeDriverOrderScroll Motion);

    private sealed record SurveyorOrderBar98(SurveyorOrderQueue98 Queue, Vector4 Box, float Scale)
    {
        public float ViewLeft => Box.X + 32 * Scale;
        public float ViewWidth => MathF.Max(0, Box.Z - 64 * Scale);
        public float ViewRight => ViewLeft + ViewWidth;
        public float Center => Box.Y + Box.W * .5f;
        public float ContentWidth => 72 + Queue.Commands.Length * 64f;
        public float Maximum => MathF.Max(0, ContentWidth - ViewWidth / Scale);
        public float Origin => ViewLeft - Math.Clamp(Queue.Motion.Offset, 0, Maximum) * Scale;
        public float ThumbLeft => ViewLeft + Math.Clamp(Queue.Motion.Offset, 0, Maximum) / ContentWidth * ViewWidth;
        public float ThumbWidth => MathF.Min(ViewWidth, ViewWidth * (ViewWidth / Scale) / ContentWidth);
    }

    private sealed record SurveyorOrderSlot98(SurveyorOrderQueue98 Queue, int Index, Vector4 Box, string? Picture);
    private sealed class SurveyorOrderDrag98(SvDialog96 dialog, SurveyorOrderSlot98 source, Vector2 start)
    {
        public readonly SvDialog96 Dialog = dialog;
        public readonly SurveyorOrderSlot98 Source = source;
        public readonly Vector2 Start = start;
        public Vector2 Point = start;
        public bool Moving;
    }

    private sealed class SurveyorOrderScroll98(SvDialog96 dialog, string control, NativeDriverOrderScroll motion,
        int kind, int prior)
    {
        public readonly SvDialog96 Dialog = dialog;
        public readonly string Control = control;
        public readonly NativeDriverOrderScroll Motion = motion;
        public readonly int Kind = kind;
        public int Prior = prior;
    }

    private const string SurveyorOrderControl98 = "editor-host:sv96dlg:";
    private readonly Dictionary<NativeDriverOrderScroll, SurveyorOrderBar98> _surveyorOrderBars98 = new();
    private readonly Dictionary<string, SurveyorOrderSlot98> _surveyorOrderSlots98 = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (SurveyorOrderBar98 Bar, Vector4 Box, int Kind)> _surveyorOrderScrollHits98 = new(StringComparer.Ordinal);
    private SurveyorOrderDrag98? _surveyorOrderDrag98;
    private SurveyorOrderScroll98? _surveyorOrderScroll98;

    private void LayoutSurveyorOrderBar98(SvDialog96 dialog, SurveyorOrderQueue98 queue, Vector4 bounds,
        Action<string, Vector4, Action> hit)
    {
        var bar = new SurveyorOrderBar98(queue, bounds, dialog.K);
        _surveyorOrderBars98.Add(queue.Motion, bar);
        if (bar.ViewWidth <= 0) return;
        float scale = bar.Scale;

        void Scroll(string name, Vector4 box, int kind)
        {
            string id = "order-" + name + queue.Suffix;
            _surveyorOrderScrollHits98.Add(SurveyorOrderControl98 + id, (bar, box, kind));
            hit(id, box, () => { });
        }

        Scroll("left", new(bounds.X, bounds.Y, 32 * scale, bounds.W), 1);
        Scroll("right", new(bar.ViewRight, bounds.Y, 32 * scale, bounds.W), 2);
        Scroll("track", new(bar.ViewLeft, bar.Center + 24 * scale, bar.ViewWidth,
            bounds.Y + bounds.W - bar.Center - 24 * scale), 7);

        void Insertion(string id, int index, float left, float width, float halfHeight)
        {
            float x = MathF.Max(left, bar.ViewLeft), right = MathF.Min(left + width, bar.ViewRight);
            if (right > x)
                hit("property:" + id, new(x, bar.Center - halfHeight * scale, right - x, 2 * halfHeight * scale),
                    () => queue.Insert(index));
        }

        float origin = bar.Origin;
        for (int i = 0; i < queue.Commands.Length; i++)
        {
            var part = queue.Commands[i];
            float cell = origin + i * 64 * scale;
            Insertion("command-insert" + queue.Suffix + "/" + i, i, cell, 16 * scale, 16);
            float left = cell + 16 * scale;
            float x = MathF.Max(left, bar.ViewLeft), right = MathF.Min(left + 48 * scale, bar.ViewRight);
            if (right <= x) continue;
            string id = "property:" + part.Field!.Key;
            var box = new Vector4(left, bar.Center - 24 * scale, 48 * scale, 48 * scale);
            _surveyorOrderSlots98.Add(SurveyorOrderControl98 + id, new(queue, i, box, part.Picture));
            hit(id, new(x, box.Y, right - x, box.W), dialog.Commands[part.Field.Key]);
        }
        Insertion("command-add" + queue.Suffix, queue.Commands.Length, origin + queue.Commands.Length * 64 * scale,
            72 * scale, 24);
    }

    private void CaptureSurveyorOrder98(string? control, Vector2 point)
    {
        _surveyorOrderDrag98 = null;
        _surveyorOrderScroll98 = null;
        if (control is null || _svDialog96 is not { } dialog) return;
        if (_surveyorOrderSlots98.TryGetValue(control, out var slot))
        {
            _surveyorOrderDrag98 = new(dialog, slot, point);
            return;
        }
        if (!_surveyorOrderScrollHits98.TryGetValue(control, out var scroll)) return;
        var bar = scroll.Bar;
        var motion = bar.Queue.Motion;
        int kind = scroll.Kind;
        if (kind == 7)
        {
            if (point.X < bar.ThumbLeft) kind = 5;
            else if (point.X > bar.ThumbLeft + bar.ThumbWidth) kind = 6;
        }
        _surveyorOrderScroll98 = new(dialog, control, motion, kind, (int)(point.X / bar.Scale));
        if (kind <= 2) motion.Press(kind);
        else if (kind != 7) motion.PressPage98(kind, bar.ViewWidth / bar.Scale);
    }

    private (bool InBar, int? Index, Vector2 Marker) SurveyorOrderTarget98(SurveyorOrderDrag98 drag, Vector2 point)
    {
        if (!_surveyorOrderBars98.TryGetValue(drag.Source.Queue.Motion, out var bar)) return (false, null, default);
        bool inside = InsideSurveyorArrow97f11(point, bar.Box);
        if (!inside || point.X < bar.ViewLeft || point.X >= bar.ViewRight) return (inside, null, default);
        var hit = SourceQueueHit78((point.X - bar.Origin) / bar.Scale, (point.Y - bar.Center) / bar.Scale,
            bar.Queue.Commands.Length);
        return hit.Kind == 4 ? (true, hit.Index, new(bar.Origin + (8 + hit.Index * 64) * bar.Scale, bar.Center))
            : (true, null, default);
    }

    private bool TrackSurveyorOrder98(Vector2 point, bool released, bool sampled)
    {
        if (_surveyorOrderScroll98 is { } scroll)
        {
            if (released || !ReferenceEquals(scroll.Dialog, _svDialog96))
                _surveyorOrderScroll98 = null;
            else if (sampled && scroll.Kind == 7 && _surveyorOrderBars98.TryGetValue(scroll.Motion, out var bar) && bar.ViewWidth > 0)
            {
                scroll.Prior = scroll.Motion.DragThumb98(point.X / bar.Scale, scroll.Prior,
                    bar.ContentWidth, bar.ViewWidth / bar.Scale);
                scroll.Motion.Bound(bar.Maximum);
            }
            return true;
        }
        if (_surveyorOrderDrag98 is not { } drag) return false;
        if (released || !ReferenceEquals(drag.Dialog, _svDialog96)) _surveyorOrderDrag98 = null;
        if (!ReferenceEquals(drag.Dialog, _svDialog96)) return true;
        if (!sampled) return drag.Moving;
        drag.Point = point;
        var box = drag.Source.Box;
        var nearest = new Vector2(Math.Clamp(point.X, box.X, box.X + box.Z), Math.Clamp(point.Y, box.Y, box.Y + box.W));
        drag.Moving |= (point - nearest).Length * _ui!.Scale > PointerRouter.JunctionTapSlopPixels;
        if (!drag.Moving) return false;
        if (released && _surveyorOrderBars98.TryGetValue(drag.Source.Queue.Motion, out var current) &&
            ReferenceEquals(current.Queue, drag.Source.Queue))
        {
            var target = SurveyorOrderTarget98(drag, point);
            if (!target.InBar || target.Index.HasValue) current.Queue.Move(drag.Source.Index, target.Index);
        }
        return true;
    }

    private void UpdateSurveyorOrderMotion98(float seconds)
    {
        if (_shellState != ShellStateKind.Surveyor || _svDialog96 is null) return;
        if (_pointerRouter.Down && _surveyorOrderScroll98 is { Kind: 1 or 2 } scroll &&
            ReferenceEquals(scroll.Dialog, _svDialog96) &&
            _surveyorOrderScrollHits98.TryGetValue(scroll.Control, out var arrow) &&
            InsideSurveyorArrow97f11(UiPointer, arrow.Box)) scroll.Motion.Press(scroll.Kind);
        foreach (var bar in _surveyorOrderBars98.Values)
        {
            bar.Queue.Motion.Advance(seconds);
            bar.Queue.Motion.Bound(bar.Maximum);
        }
    }

    private void DrawSurveyorOrderBar98(SvDialog96 dialog, SurveyorOrderQueue98 queue, Vector4 bounds)
    {
        var bar = new SurveyorOrderBar98(queue, bounds, dialog.K);
        float k = bar.Scale, bottom = bounds.Y + bounds.W;
        var ui = _ui!;
        if (Art("hud_ai_icons.png") is { } icons)
        {
            ui.ImageRegion(icons, bounds.X, bounds.Y, 32*k, bounds.W, 0, 50, 32, 76, Vector4.One);
            ui.ImageRegion(icons, bar.ViewRight, bounds.Y, 32*k, bounds.W, 32, 50, 32, 76, Vector4.One);
            if (bar.ViewWidth > 0)
            {
                var black = new Vector4(0, 0, 0, .43359375f);
                ui.Rect(bar.ViewLeft, bounds.Y + 2*k, bar.ViewWidth, bounds.W - 4*k, black);
                ui.Rect(bar.ThumbLeft, bottom - 14*k, bar.ThumbWidth, 8*k, black);
                ui.BeginClip(bar.ViewLeft, bounds.Y, bar.ViewWidth, bounds.W);
                try
                {
                    float origin = bar.Origin;
                    for (int i = 0; i < queue.Commands.Length; i++)
                    {
                        float x = origin + (16 + i*64) * k;
                        if (x >= bar.ViewRight || x + 48*k <= bar.ViewLeft) continue;
                        var command = queue.Commands[i];
                        if (command.Picture is { } picture)
                            DriverImage(picture, x, bar.Center - 24*k, 48*k, 48*k);
                        else
                            ui.AndroidText(x, bar.Center, command.Text, Vector4.One, .75f*k);
                    }
                    float end = origin + queue.Commands.Length * 64*k;
                    ui.ImageRegion(icons, end + 16*k, bar.Center - 8*k, 16*k, 16*k, 34, 2, 14, 16, Vector4.One);
                    if (queue.Repeat)
                        DriverImage("hud_ai_repeat_commands.png", end + 56*k, bar.Center - 8*k, 16*k, 16*k);
                }
                finally { ui.EndClip(); }
            }
        }
    }

    private void DrawSurveyorOrderDrag98()
    {
        if (_surveyorOrderDrag98 is not { Moving: true } drag || !ReferenceEquals(drag.Dialog, _svDialog96)) return;
        float scale = drag.Dialog.K;
        Vector2 point = drag.Point;
        var target = SurveyorOrderTarget98(drag, point);
        if (target.Index.HasValue && Art("hud_ai_icons.png") is { } atlas)
            _ui!.ImageRegion(atlas, target.Marker.X - 8*scale, target.Marker.Y - 8*scale,
                16*scale, 16*scale, 2, 2, 16, 16, Vector4.One);
        if (drag.Source.Picture is { } picture)
            DriverImage(picture, drag.Source.Box.X + point.X - drag.Start.X, drag.Source.Box.Y + point.Y - drag.Start.Y,
                48*scale, 48*scale, new(1, 1, 1, .5f));
    }
}
#endif
