using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TrainzLab.Assets;

/// <summary>
/// Claude, 2 Dec 2026: licence and description text marks a Classic asset as payware only where a sentence states
/// it. DLS freeware licences routinely name payware to forbid it ("Inclusion of any asset in any payware is strictly
/// prohibited"), and the original game never reads licence text, so a sentence with a prohibition, negation,
/// permission or freeware cue is not a claim. The Windows host uses the same rule (import_local_kuid98).
/// The instance <see cref="IsMatch"/> replaces the readers' former RestrictedText regex at their existing calls.
/// </summary>
internal sealed class ClassicRightsText98
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex Term = new(@"\bpayware\b|\bpaid content\b|\brequires purchase\b", Options);
    private static readonly Regex Cue = new(
        @"\b(?:not|no|never|without|nor|unless|cannot|can't|don't|doesn't|isn't|aren't|mustn't|prohibit\w*|forbid\w*|" +
        @"forbidden|strictly|permission|permitted|allowed|freeware|any payware|referenc\w*)\b", Options);
    private static readonly Regex Sentence = new(@"(?<=[.!?;])\s+|[\r\n]+", RegexOptions.CultureInvariant);

    internal static bool IsFlag(string field) => field is
        "payware" or "is-payware" or "is-payware-content" or "payware-status" or "privileges" or "drm";

    internal static bool IsUnrestrictedFlag(string field, object? value)
    {
        // The Classic DLS configs declare these three permissions as 0 or 1.
        if (field == "privileges" && value is Dictionary<string, object> permissions)
            return permissions.Count > 0 && permissions.All(entry =>
                entry.Key is ("permit-edit" or "permit-commit" or "permit-listing") &&
                entry.Value is (0 or 1 or "0" or "1"));

        return value is 0 || value is string flag &&
            (flag is "" or "0" || flag.Equals("false", System.StringComparison.OrdinalIgnoreCase));
    }

    internal bool IsMatch(string text) => ClaimsRestricted(text);

    internal static bool ClaimsRestricted(string text) =>
        Sentence.Split(text).Any(sentence => Term.IsMatch(sentence) && !Cue.IsMatch(sentence));
}
