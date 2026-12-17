using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Market;
using Point = System.Windows.Point;
using WpfRect = System.Windows.Rect;
using Tune = Poe2Pricer.Core.Tuning.Rumours;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 2)
            throw new ArgumentException("Usage: KoreanRumourSmoke <repo data path> <isolated output>");
        Console.OutputEncoding = Encoding.UTF8;
        var data = Path.GetFullPath(args[0]);
        var output = Path.GetFullPath(args[1]);
        var ui = Path.Combine(data, "ui");
        Directory.CreateDirectory(output);

        static void Check(bool ok, string detail)
        {
            if (!ok)
                throw new InvalidOperationException(detail);
            Console.WriteLine("PASS " + detail);
        }

        var all = RumourTexts.All;
        Check(all.Count == 20 && RumourTexts.Korean.Count == 20 &&
            RumourTexts.Korean.Values.Select(x => RumourTexts.KoreanKey(x.Text)).Distinct().Count() == 20,
            "20 distinct Korean clues");
        foreach (var row in all)
        {
            var local = RumourTexts.Korean[row.Text];
            string scattered = string.Join(" ", local.Text.Select(c => c.ToString()));
            Check(RumourTexts.MatchKorean(local.Text) == row &&
                RumourTexts.MatchKorean("섬의 소문: " + scattered.Normalize(NormalizationForm.FormD)) == row &&
                RumourTexts.Shown("ko-KR", row.Text) == (local.Text, local.Island),
                "exact bilingual clue and island: " + row.Island);
        }
        Check(RumourTexts.MatchKorean("가히 낙원이라 부를 만한") is null &&
            RumourTexts.MatchKorean("가히 낙원이라 부를 만한 곳! 2") is null &&
            RumourTexts.MatchKorean("섬의 소문") is null,
            "no partial, invented or bare-header matches");
        Check(RumourTexts.In("en")[0] == (all[0].Text, all[0].Text) &&
            RumourTexts.In("de")[0] == (RumourTexts.German[all[0].Text], all[0].Text),
            "English and German source text unchanged");

        var rank = new[] { "A", "C", "B", "S+", "S", "D" };
        var known = MakeBook(output, "known", all.Select((c, i) => (c.Text, c.Island, rank[i % rank.Length])));
        foreach (var (clue, i) in all.Select((c, j) => (c, j)))
            Check(known.MatchKnown(clue)?.Rating == rank[i % rank.Length], "same English community row: " + clue.Island);

        var aliases = MakeBook(output, "aliases", [
            ("Something Fishy", "Bleached Shoals", "B+"),
            ("Bleak and Awful", "Barren Atoll", "D"),
            ("Reflective Waters", "Lake of Kalandra", "A"),
            ("Crazed Chieftain", "Jade Isles (non-exp Boss)", "S+"),
            ("Last To Fall", "Mournful Cliffside", "B"),
            ("Nothing to drink", "Stagnant Basin", "A"),
            ("Fallen Stars", "Moor", "S+"),
            ("It's Warm", "Grazed Praire", "D"),
            ("Wild Roaming Free", "Lush Island", "B"),
        ]);
        RumourText Clue(string korean) => RumourTexts.MatchKorean(korean) ?? throw new InvalidOperationException("missing Korean clue " + korean);
        Check(aliases.MatchKnown(Clue("무언가 수상하다"))?.Rating == "D" &&
            aliases.MatchKnown(Clue("음산하고 끔찍한 곳"))?.Rating == "B+",
            "existing community-source Barren/Bleached correction survives Korean lookup");
        Check(all.Count(c => aliases.MatchKnown(c) is not null) == 9,
            "verified English alias or source map retained; missing rows do not match");
        var wrong = MakeBook(output, "wrong", [("All that glitters", "Lush Isle", "S+")]);
        var duplicate = MakeBook(output, "duplicate", [("All that glitters", "Castaway", "C"), ("All that glitters...", "Castaway", "S+")]);
        Check(wrong.MatchKnown(all[0]) is null && duplicate.MatchKnown(all[0]) is null, "wrong-island and conflicting community rows rejected");
        Check(RumourBook.IdentifyKnown(aliases.Entries.Single(r => r.Map == "Lake of Kalandra")) == Clue("반사하는 물")
            && RumourBook.IdentifyKnown(wrong.Entries.Single()) is null,
            "previously seen English aliases can be localized without guessing a map");

        var shapes = RumourShapes.InMemory();
        var english = RumourShapes.ReadDrawn(Path.Combine(data, "rumours", "en-lines.json")).First(r => r.Text == all[0].Text);
        var german = RumourLineArt.Draw([RumourTexts.German[all[0].Text]], RumourHand.CaveatBold).Single()!;
        shapes.SetDrawn([(all[0].Text, english.Shape)]);
        shapes.SetDrawn(GameLanguage.German, [(all[0].Text, german)]);
        using var pipeline = new Pipeline(Path.Combine(data, "catalog"), ui, rumourShapes: shapes);
        var windows = GameWindows.Standard(pipeline);
        var context = new LookContext(known, new Settings(), Console.WriteLine, Observe: true);
        Picture Read(Mat src, string language, double popup = GameConfig.StandardPopup)
        {
            using var stored = GameCapture.Stored(src, language: language, popup: popup);
            var open = windows.LookAsync(stored, context, w => w is RumourGameWindow).GetAwaiter().GetResult();
            Check(open is not null, $"production artwork anchor / window dispatch ({language}, {popup})");
            var next = open!.Glance(stored.Image, null, context) as Glance.Relabel
                ?? throw new InvalidOperationException("repeated fixture did not enter rest");
            return next.Next.LabelAsync(stored, Task.FromResult(new PriceBook("fixture")), context).GetAwaiter().GetResult();
        }

        foreach (var (language, shape) in new[] { (GameLanguage.English, english.Shape), (GameLanguage.German, german) })
        {
            using var fixture = Fixture(ui, [(shape, 10)], []);
            var seen = Read(fixture, language).Rumours!.Value.Lines;
            Check(seen is [{ Entry.Rating: "A" }] &&
                (language != GameLanguage.German || seen[0].Island == RumourTexts.GermanIslands[all[0].Text]),
                "production shape/overlay regression: " + language);
        }

        if (!TitleReader.Available("ko-KR"))
        {
            Console.WriteLine("SKIP Korean WinRT OCR language pack missing");
            return 2;
        }
        using var korean = Fixture(ui, [], [
            ("반짝인다고 다 좋은", 0, 25),
            ("것은 아니다...", 30, 25),
            ("아황산염!", 69, 30),
            ("이것은 없는 소문", 109, 26),
        ]);
        CtSave(korean, Path.Combine(output, "korean-island-rumours-fixture.png"));
        var rumourWindow = windows.All.OfType<RumourGameWindow>().Single();
        using var koreanGame = GameCapture.Stored(korean, language: "ko-KR");
        Check(!rumourWindow.IsThere(koreanGame) && windows.LookAsync(koreanGame, context, w => w == rumourWindow).GetAwaiter().GetResult() is null,
            "Korean rumour overlay and auto/manual/diagnostic window dispatch disabled");
        RumourLine[] ReadPausedParser(Mat src, double popup = GameConfig.StandardPopup)
        {
            // The prior parser remains available for development, but no game overlay calls it.
            using var stored = GameCapture.Stored(src, language: GameLanguage.Korean, popup: popup);
            var p = pipeline.Rumours.Locate(stored.Image, popup: popup) ?? throw new InvalidOperationException("missing test fixture anchor");
            return pipeline.Rumours.ReadAsync(stored.Image, p, known, popup, stored.Language).GetAwaiter().GetResult();
        }
        var lines = ReadPausedParser(korean);
        Console.WriteLine("OCR " + string.Join(" | ", lines.Select(l => $"{l.CenterY:0}:{l.Text} ({l.Entry?.Name ?? "?"})")));
        Check(lines.Length == 3 && lines[0] is { Island: "조난자", Entry.Name: "All that glitters...", Entry.Rating: "A" }
            && lines[1] is { Island: "그을린 암초", Entry.Name: "Sulphite!" } && lines[2].Entry is null,
            "preserved Korean WinRT parser only: wrapped clue, same-English tier, unknown row");

        // Keep the game frame at the reference height; scale the popup as the game does.
        const double popup = 0.8;
        using var small = new Mat();
        Cv2.Resize(korean, small, new OpenCvSharp.Size(), popup, popup, InterpolationFlags.Area);
        using var scaled = new Mat(korean.Size(), MatType.CV_8UC3, Scalar.All(0));
        using (var part = new Mat(scaled, new OpenCvSharp.Rect(50, 60, small.Width, small.Height)))
            small.CopyTo(part);
        var resized = ReadPausedParser(scaled, popup);
        Check(resized.Length == 3 && resized[0].Island == "조난자" && resized[1].Island == "그을린 암초"
            && resized[2].Entry is null && Math.Abs(resized[0].CenterY - (60 + popup * lines[0].CenterY)) <= 5,
            "smaller popup still maps grades back to the actual screen rows");
        return 0;
    }

    private static RumourBook MakeBook(string output, string name, IEnumerable<(string Clue, string Island, string Rank)> rows)
    {
        string dir = Path.Combine(output, name);
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir, "rumours-sheet.csv"),
            new[] { "Rumor,Map Type,Mods,Rating" }.Concat(rows.Select(r => string.Join(",", new[] { r.Clue, r.Island, "fixture", r.Rank }))));
        return RumourBook.LoadCached(dir);
    }

    private static Mat Fixture(string ui, (LineShape Shape, int Y)[] masks, (string Text, int Y, double Size)[] text)
    {
        const int width = 2560, height = GameView.ReferenceHeight, x = 900, y = 200;
        const int bodyX = x + 62 - Tune.RowsLeft, bodyY = y + 4 + Tune.RowsDown;
        const int bodyWidth = Tune.TitleWidth + 2 * Tune.RowsLeft;
        var parchment = new SolidColorBrush(Color.FromRgb(236, 229, 198));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new WpfRect(0, 0, width, height));
            void Anchor(string file, int left)
            {
                var bmp = new BitmapImage(new Uri(Path.Combine(ui, file)));
                dc.DrawImage(bmp, new WpfRect(left, y, bmp.PixelWidth, bmp.PixelHeight));
            }
            Anchor("rumour-frame-left.png", x);
            Anchor("rumour-frame-right.png", x + Tune.FrameBetween);
            dc.DrawRectangle(parchment, null, new WpfRect(bodyX, bodyY, bodyWidth, Tune.RowsHeight));
            foreach (var (shape, at) in masks)
                for (int row = 0; row < shape.Height; row++)
                    for (int col = 0; col < shape.Width; col++)
                        if (shape.Ink[row * shape.Width + col])
                            dc.DrawRectangle(Brushes.Black, null, new WpfRect(bodyX + 86 + col, bodyY + at + row, 1, 1));
            foreach (var (s, at, size) in text)
                dc.DrawText(new FormattedText(s, CultureInfo.GetCultureInfo("ko-KR"), FlowDirection.LeftToRight,
                    new Typeface("Malgun Gothic"), size, Brushes.Black, 1), new Point(bodyX + 86, bodyY + at));
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        using var buffer = new MemoryStream();
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap)); png.Save(buffer);
        return Cv2.ImDecode(buffer.ToArray(), ImreadModes.Color);
    }

    private static void CtSave(Mat mat, string path) => Cv2.ImWrite(path, mat);
}
