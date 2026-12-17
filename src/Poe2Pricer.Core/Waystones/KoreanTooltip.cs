using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Poe2Pricer.Core.Tablets;
using Poe2Pricer.Core.Waystones;

namespace Poe2Pricer.Core;

// Korean OCR is intentionally stricter than the historic EN/DE matcher. A line or a number
// not grounded in the bilingual stat dictionary must not create a misleading exact price.
public static partial class KoreanTooltip
{
    // Written order matters: Korean has the tier after the number.
    public static readonly string[] WaystoneLabels =
    [
        "경로석 (#등급)", "부활 가능 횟수: #", "아이템 희귀도: +#%", "무리 규모: +#%",
        "몬스터 희귀도: +#%", "몬스터 효율: +#%", "경로석 떨어질 확률: +#%", "타락",
        "지도 장치에서 사용할 수 있습니다.",
    ];

    public static readonly string[] TabletLabels =
    [
        "서판", "서판: 아이템 레벨 #", "잔여 사용 횟수 #회", "개인 지도 장치에서 사용할 수 있습니다.",
    ];

    private static readonly string[][] KoreanSummary =
    [
        ["부활가능횟수","부활가능","부활횟수","부활가능한횟수"],
        ["아이템희귀도"],
        ["무리규모","몬스터무리규모"],
        ["몬스터희귀도"],
        ["몬스터효율","몬스터유효성"],
        ["경로석떨어질확률","경로석드롭확률","경로석드랍확률","경로석획득확률","경로석발견확률"],
    ];

    private static readonly HashSet<string> Heading =
        ["접두어", "접미어", "고정", "고정속성", "명시속성", "인챈트", "일반", "마법", "희귀"];

    private static string Compact(string s) =>
        new(s.Normalize(NormalizationForm.FormKC).Replace('−', '-').Where(c => !char.IsWhiteSpace(c)).ToArray());

    [GeneratedRegex(@"경로석[\(\[]?([1-9]|1[0-6])등급[\)\]]?")]
    private static partial Regex WaystoneTitle();

    [GeneratedRegex(@"^(?:접두어|접미어|고정속성|명시속성)[:\-]")]
    private static partial Regex Affix();

    [GeneratedRegex(@"(?:T|등급)[1-9]\d?$", RegexOptions.IgnoreCase)]
    private static partial Regex TierNote();

    [GeneratedRegex(@"\(([+-]?\d+)[-–—~]([+-]?\d+)\)")]
    private static partial Regex AltSpan();

    [GeneratedRegex(@"^([^:0-9+%-]+):?\+?([0-9]{1,3})%?$")]
    private static partial Regex Summary();

    [GeneratedRegex(@"^(?:잔여사용횟수:?([0-9]{1,2})회|사용횟수:?([0-9]{1,2})회남음|([0-9]{1,2})회사용가능)$")]
    private static partial Regex Uses();

    [GeneratedRegex(@"^(?:서판[:：]?)?아이템레벨:?([0-9]{1,3})$")]
    private static partial Regex Level();

    private static bool Unidentified(string line) => line is "미확인" or "미확인아이템" or "감정되지않음" or "미감정";

    private static bool IsFooter(string line, bool tablet) =>
        (tablet ? line.StartsWith("개인지도장치", StringComparison.Ordinal)
            : line.StartsWith("지도장치", StringComparison.Ordinal)
                || line.StartsWith("지도에진입하려면", StringComparison.Ordinal))
            && line.Contains("사용")
        || (!tablet && line.StartsWith("경로석은한번만사용", StringComparison.Ordinal));

    public static bool IsWaystoneTitle(string line) => WaystoneTitle().IsMatch(Compact(line));

    public static TabletKind? TabletTitle(string line)
    {
        string key = Compact(line);
        var all = TabletMods.Kinds.Where(k => k.Ko is { } s && key.Contains(Compact(s), StringComparison.Ordinal)).Take(2).ToArray();
        return all.Length == 1 ? all[0] : null;
    }

    private static (int Index, string Line)? FindTitle(IReadOnlyList<string> lines, Func<string, bool> title)
    {
        for (int i = 0; i < Math.Min(4, lines.Count); i++)
            if (title(lines[i]))
                return (i, lines[i]);
        for (int i = 0; i + 1 < Math.Min(4, lines.Count); i++)
            if (title(lines[i] + " " + lines[i + 1]))
                return (i + 1, lines[i] + " " + lines[i + 1]);
        return null;
    }

    // Deal with wrapped options by trying the observed rows as well as two adjacent rows.
    // Never take a partial match (e.g. several elemental damage lines share the same prefix).
    private static (T Mod, int? Value)? KnownMod<T>(string line, IEnumerable<T> pool, Func<T, (string? Ko, string? Alias, int? Min, int? Max)> spec)
    {
        string text = Affix().Replace(TierNote().Replace(Compact(line), ""), "");
        Match span = AltSpan().Match(text);
        if (span.Success)
            text = text.Remove(span.Index, span.Length);
        (T, int?)? found = null;
        foreach (var mod in pool)
        {
            var (local, alias, min, max) = spec(mod);
            if (local is null)
                continue;
            int? number = null;
            bool accepted = false;
            foreach (string template in new[] { local, alias }.OfType<string>())
            {
                string pattern = Compact(template);
                if (!pattern.Contains('#'))
                {
                    accepted = !span.Success && pattern == text;
                }
                else
                {
                    // Keep the required minus in the text. For a positive value an OCR "+"
                    // is optional, so "bonus #%” and "bonus +#%” read the same.
                    string digits = pattern.Contains("-#", StringComparison.Ordinal) ? "([0-9]{1,3})" : @"\+?([0-9]{1,3})";
                    string regex = "^" + string.Join(digits, pattern.Split('#').Select(Regex.Escape)) + "$";
                    Match m = Regex.Match(text, regex, RegexOptions.CultureInvariant);
                    if (m.Success && int.TryParse(m.Groups[1].Value, out int n)
                        && n >= Math.Max(1, min ?? 1) && (max is null || n <= max)
                        && (!span.Success || InSpan(n, span)))
                    {
                        accepted = true;
                        number = n;
                    }
                }
                if (accepted)
                    break;
            }
            if (!accepted)
                continue;
            if (found is not null)
                return null;
            found = (mod, number);
        }
        return found;
    }

    private static bool InSpan(int n, Match span)
    {
        int a = Math.Abs(int.Parse(span.Groups[1].Value, CultureInfo.InvariantCulture));
        int b = Math.Abs(int.Parse(span.Groups[2].Value, CultureInfo.InvariantCulture));
        return n >= Math.Min(a, b) && n <= Math.Max(a, b);
    }

    public static WaystoneReading? Waystone(IReadOnlyList<string> lines)
    {
        if (FindTitle(lines, IsWaystoneTitle) is not { } title)
            return null;
        string compact = Compact(title.Line);
        Match matched = WaystoneTitle().Match(compact);
        int tier = int.Parse(matched.Groups[1].Value, CultureInfo.InvariantCulture);
        bool baseOnly = compact == matched.Value;
        string name = baseOnly ? title.Index > 0 && title.Line == lines[title.Index] ? lines[title.Index - 1].Trim() : "" : title.Line.Trim();
        int?[] values = new int?[6];
        var mods = new List<WaystoneModReading>();
        var unread = new List<string>();
        bool ended = false, corrupted = false, unidentified = false;
        for (int i = title.Index + 1; i < lines.Count; i++)
        {
            string line = lines[i];
            string s = Compact(line);
            if (IsFooter(s, tablet: false) || i + 1 < lines.Count && IsFooter(s + Compact(lines[i + 1]), tablet: false))
            {
                ended = true;
                break;
            }
            if (s.Length == 0 || Heading.Contains(s))
                continue;
            if (Unidentified(s))
            {
                unidentified = true;
                continue;
            }
            if (s is "타락" or "타락함")
            {
                corrupted = true;
                continue;
            }
            Match row = Summary().Match(s);
            if (row.Success)
            {
                string label = row.Groups[1].Value;
                int n = int.Parse(row.Groups[2].Value, CultureInfo.InvariantCulture);
                if (label == "몬스터레벨")
                    continue;
                int id = Array.FindIndex(KoreanSummary, variants => variants.Contains(label));
                if (id >= 0)
                {
                    if (n >= (id == 0 ? 0 : 1) && n <= (id == 0 ? WaystoneTooltip.RevivesLimit : WaystoneTooltip.SummaryLimit)
                        && (values[id] is null || values[id] == n))
                        values[id] = n;
                    else
                        unread.Add(line);
                    continue;
                }
            }
            static (string?, string?, int?, int?) Spec(WaystoneMod m) => (m.Ko, m.KoSignedAlias, m.Min, m.Max);
            var read = KnownMod(line, WaystoneMods.All, Spec);
            if (read is null && i + 1 < lines.Count && KnownMod(line + " " + lines[i + 1], WaystoneMods.All, Spec) is { } joined)
            {
                line += " " + lines[++i];
                read = joined;
            }
            if (read is { } mod && mods.All(m => m.Mod != mod.Mod))
                mods.Add(new(mod.Mod, mod.Value, line, 0));
            else
                unread.Add(line);
        }
        if (!IsComplete(ended, unread, unidentified) || values.All(v => v is null) || mods.Count == 0 && name.Length != 0)
            return null;
        return new(name, tier, values[0], values[1], values[2], values[3], values[4], values[5], mods, corrupted, unread, ended, unidentified);
    }

    public static TabletReading? Tablet(IReadOnlyList<string> lines)
    {
        if (FindTitle(lines, s => TabletTitle(s) is not null) is not { } title || TabletTitle(title.Line) is not { } kind)
            return null;
        bool baseOnly = Compact(title.Line) == Compact(kind.Ko!);
        string name = baseOnly ? title.Index > 0 && title.Line == lines[title.Index] ? lines[title.Index - 1].Trim() : kind.Ko! : title.Line.Trim();
        int? uses = null, level = null;
        var mods = new List<TabletModReading>();
        var unread = new List<string>();
        bool ended = false, unidentified = false, implicitSeen = false;
        var pool = TabletMods.For(kind);
        string implicitText = kind.ImplicitKo is { Length: > 0 } ko ? Compact(ko[0]) : "";
        for (int i = title.Index + 1; i < lines.Count; i++)
        {
            string line = lines[i];
            string s = Compact(line);
            if (IsFooter(s, tablet: true) || i + 1 < lines.Count && IsFooter(s + Compact(lines[i + 1]), tablet: true))
            {
                ended = true;
                break;
            }
            if (s.Length == 0 || s is "서판" or "타락" || Heading.Contains(s))
                continue;
            if (Unidentified(s))
            {
                unidentified = true;
                continue;
            }
            if (Level().Match(s) is { Success: true } il)
            {
                level = int.Parse(il.Groups[1].Value, CultureInfo.InvariantCulture);
                continue;
            }
            if (implicitText.Length > 0 && s.StartsWith(implicitText, StringComparison.Ordinal))
            {
                implicitSeen = true;
                s = s[implicitText.Length..].TrimStart(',', ':');
                if (s.Length == 0)
                    continue;
            }
            if (Uses().Match(s) is { Success: true } remaining)
            {
                int n = int.Parse(remaining.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value, CultureInfo.InvariantCulture);
                if (n is >= 1 and <= 10 && (uses is null || uses == n))
                    uses = n;
                else
                    unread.Add(line);
                continue;
            }
            static (string?, string?, int?, int?) Spec(TabletMod m) => (m.Ko, m.KoSignedAlias, m.Min, m.Max);
            var read = KnownMod(line, pool, Spec);
            if (read is null && i + 1 < lines.Count && KnownMod(line + " " + lines[i + 1], pool, Spec) is { } joined)
            {
                line += " " + lines[++i];
                read = joined;
            }
            if (read is { } mod && mods.All(m => m.Mod != mod.Mod))
                mods.Add(new(mod.Mod, mod.Value, line, 0));
            else
                unread.Add(line);
        }
        if (!IsComplete(ended, unread, unidentified) || !implicitSeen || uses is null || mods.Count == 0 && name != kind.Ko)
            return null;
        return new(name, kind, uses, level, mods, unread, ended, unidentified);
    }

    private static bool IsComplete(bool ended, IReadOnlyList<string> unread, bool unidentified) =>
        ended && unread.Count == 0 && !unidentified;
}
