using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Tablets;
using Poe2Pricer.Core.Waystones;

internal static class Program
{
    private static int checks;
    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
        checks++;
    }

    private static readonly string[] Ws =
    [
        "경로석 (15등급)", "몬스터 레벨: 79", "부활 가능 횟수: 2", "무리 규모: +20%",
        "몬스터의 생명력 20% 증폭", "플레이어의 재사용 대기시간 회복 속도 20% 감폭",
        "지도 장치에서 사용할 수 있습니다.",
    ];

    private static readonly string[] Ts =
    [
        "균열 서판", "지도에 저세상 균열 1개 추가", "잔여 사용 횟수 9회",
        "지도 내 경험치 획득 15% 증가",
        "개인 지도 장치에서 사용할 수 있습니다.",
    ];

    [STAThread]
    private static int Main(string[] args)
    {
        Check(WaystoneMods.All.Count(m => m.Ko is not null) == 34, "34 waystone option templates");
        Check(TabletMods.All.Count(m => m.Ko is not null) == 85, "85 tablet option templates");
        Check(WaystoneTooltip.Parse(["Waystone (Tier 15)", "Revives Available: 2", "Can be used in a Map Device"])?.Tier == 15, "English waystone");
        Check(WaystoneTooltip.Parse(["Wegstein (Level 15)", "Wiederbelebungen verfügbar: 2", "Kann in einem Kartenapparat verwendet werden"])?.Revives == 2, "German waystone");
        Check(TabletTooltip.Parse(["Breach Tablet", "10 uses remaining"])?.Kind.Name == "Breach Tablet", "English tablet");
        Check(TabletTooltip.Parse(["Riss-Tafel", "10 Nutzungen übrig"])?.Kind.Name == "Breach Tablet", "German tablet");
        CheckSearch();
        ValidateWaystone(KoreanTooltip.Waystone(Ws));
        ValidateTablet(KoreanTooltip.Tablet(Ts));
        Check(KoreanTooltip.Waystone(Ws.Select(l => l.Replace("20% 증폭", "20(10—30)% 증폭")).ToArray()) is not null, "valid Alt roll range");
        Check(KoreanTooltip.Waystone(Ws.Select(l => l.Replace("20% 증폭", "20(25—30)% 증폭")).ToArray()) is null, "value outside Alt range is not priced");
        Check(KoreanTooltip.Waystone(Ws.Select(l => l.Replace("20% 감폭", "20% 증폭")).ToArray()) is null, "opposite modifier sign is rejected");
        Check(KoreanTooltip.Waystone(Ws.Select(l => l.Replace("20% 감폭", "-20% 증폭")).ToArray()) is not null, "signed trade alias maps the same effect");
        Check(KoreanTooltip.Waystone(Ws.Select(l => l.Replace("20% 증폭", "220% 증폭")).ToArray()) is null, "implausible value is not priced");
        Check(KoreanTooltip.Waystone(Ws.SelectMany(l => l.Contains("생명력") ? new[] { "몬스터의 생명력", "20% 증폭" } : new[] { l }).ToArray()) is not null, "wrapped modifier, exact identification");
        Check(KoreanTooltip.Tablet(Ts.Select(l => l.Replace("지도 내 경험치 획득", "알 수 없는 옵션")).ToArray()) is null, "unread option forbids pricing");
        Check(KoreanTooltip.Waystone(Ws.SkipLast(1).ToArray()) is null, "cropped tooltip without footer forbids pricing");
        Check(KoreanTooltip.Tablet(Ts.Select(l => l.Replace("9회", "99회")).ToArray()) is null, "invalid tablet uses are rejected");

        var output = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(output);
        if (!TitleReader.Available("ko-KR"))
        {
            Console.WriteLine("SKIP Windows Korean OCR not available");
            return 2;
        }
        ValidateWaystone(KoreanTooltip.Waystone(OcrFixture(Ws, Path.Combine(output, "waystone-ko.png"))));
        ValidateTablet(KoreanTooltip.Tablet(OcrFixture(Ts, Path.Combine(output, "tablet-ko.png"))));
        Console.WriteLine($"SUCCESS {checks} checks");
        return 0;
    }

    private static void CheckSearch()
    {
        string ws = SearchRegex.Build(new WaystoneProfile { TierMin = 15, TierMax = 16, RevivesMin = 2 }, "ko");
        Check(ws.Contains("경로석") && ws.Contains("등급") && !ws.Contains("waystone", StringComparison.OrdinalIgnoreCase), "Korean waystone search");
        string ts = TabletSearch.Build(new TabletProfile { Kind = "Breach Tablet", UsesMin = 4 }, "ko");
        Check(ts.Contains("균열 서판") && ts.Contains("잔여") && !ts.Contains("Tablet", StringComparison.OrdinalIgnoreCase), "Korean tablet search");
    }

    private static void ValidateWaystone(WaystoneReading? reading)
    {
        Check(reading is { Tier: 15, Revives: 2, PackSize: 20, Mods.Count: 2 }, "Korean waystone tier, revives, pack size and both options");
        JsonObject query = TradeQuery.ForReading(reading!, null, 0);
        string text = query.ToJsonString();
        Check(text.Contains("stat_95249895") && text.Contains("\"min\":20"), "waystone trade ID and numeric minimum");
        Check(text.Contains("stat_941368244") && text.Contains("\"max\":-20"), "negative trade stat sends negative maximum");
        Check(text.Contains("\"map_revives\":{\"min\":2}"), "waystone revives in query");
    }

    private static void ValidateTablet(TabletReading? reading)
    {
        Check(reading is { Uses: 9, Mods.Count: 1 } && reading.Kind.Name == "Breach Tablet", "Korean tablet base, implicit and use count");
        string text = TabletTradeQuery.ForReading(reading!, null, 0).ToJsonString();
        Check(text.Contains("Breach Tablet") && text.Contains("pseudo_number_of_uses_remaining") && text.Contains("\"min\":9"), "tablet canonical base and uses query");
        Check(text.Contains("stat_57434274") && text.Contains("\"min\":15"), "tablet trade ID and numeric value");
    }

    private static string[] OcrFixture(string[] rows, string path)
    {
        const int w = 1152, h = 726;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new System.Windows.Rect(0, 0, w, h));
            for (int i = 0; i < rows.Length; i++)
            {
                var text = new FormattedText(rows[i], CultureInfo.GetCultureInfo("ko-KR"),
                    FlowDirection.LeftToRight, new Typeface("Malgun Gothic"), 33, Brushes.White, 1);
                dc.DrawText(text, new System.Windows.Point(45, 28 + i * 82));
            }
        }
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        using (var output = File.Create(path))
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            png.Save(output);
        }
        using var mat = Cv2.ImRead(path);
        var read = new TitleReader().ReadLinesAsync(mat, new OpenCvSharp.Rect(0, 0, w, h), language: "ko").GetAwaiter().GetResult();
        Console.WriteLine("OCR: " + string.Join(" | ", read.Select(l => l.Text)));
        return read.Select(l => l.Text).ToArray();
    }
}
