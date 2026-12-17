using System.IO;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Market;
using Point = System.Windows.Point;

internal static class Program
{
    private static readonly string DivineKo = "\uC2E0\uC131\uD55C \uC624\uBE0C";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length != 2)
            throw new ArgumentException("Usage: KoreanSmoke <repo data path> <test output path>");
        var data = Path.GetFullPath(args[0]);
        var output = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(output);

        void Check(bool ok, string detail)
        {
            if (!ok)
                throw new InvalidOperationException(detail);
            Console.WriteLine("PASS " + detail);
        }

        Check(GameConfig.LanguageOf(["[LANGUAGE]", "language=ko-KR"]) == "ko", "Korean config alias");
#if KOREAN_ONLY
        Check(GameConfig.LanguageOf(["[LANGUAGE]", "language=de"]) == "ko", "German client setting cannot change Korean mode");
        Check(GameConfig.LanguageOf([]) == "ko", "missing config still uses Korean");
        foreach (string? code in new string?[] { null, "en", "en-US", "de", "de-DE", "ru", "ko" })
        {
            Check(GameLanguage.Known(code) == "ko" && GameLanguage.OcrTag(code) == "ko-KR" &&
                !GameLanguage.SupportsDetailedPanels(code), $"forced Korean mode and OCR, panels blocked: {code ?? "(default)"}");
            var config = new GameConfig(Path.Combine(output, "no-configuration.ini"), code);
            Check(config.Language == "ko", $"forced game configuration: {code ?? "(default)"}");
        }
        Texts.Language = "de";
        Check(Texts.Default == "ko" && Texts.Language == "ko" && Texts.Languages.SequenceEqual(["ko"]) && Texts.In("en", "TabSettings") == "설정",
            "forced Korean UI neutral resource and no language picker options");
        Check(new Settings { Language = "en", LanguageSelected = true }.UiLanguage("de") == "ko", "legacy saved English UI ignored");
        Check(typeof(GameNames).Assembly.GetManifestResourceNames().Contains("Poe2Pricer.Core.Languages.Strings.resources")
            && !typeof(GameNames).Assembly.GetManifestResourceNames().Contains("Names.de.json")
            && !typeof(GameNames).Assembly.GetManifestResourceNames().Contains("Caveat-Bold.ttf"),
            "neutral UI file present; no German game dictionary or rumour font");
        using (var stream = typeof(GameNames).Assembly.GetManifestResourceStream("Poe2Pricer.Core.Languages.Strings.resources")!)
        using (var resources = new System.Resources.ResourceReader(stream))
        {
            var entries = resources.Cast<System.Collections.DictionaryEntry>().ToArray();
            Check(entries.Length == 294 && entries.All(e => e.Value is string t && t.Length > 0), $"all {entries.Length} Korean UI resource keys loaded without fallback");
        }
#else
        Check(GameConfig.LanguageOf(["[LANGUAGE]", "language=de"]) == "de", "German config unchanged");
        Check(GameConfig.LanguageOf([]) == "en", "missing config defaults to English");
#endif
        Check(new GameConfig(Path.Combine(output, "does-not-exist.ini"), "ko").Language == "ko", "Korean explicit override without changing game settings");

        var names = GameNames.Of(GameLanguage.Korean);
        Check(names.Count > 1000 && names["Divine Orb"] == DivineKo, "bundled Korean dictionary, Divine Orb");
        var book = new PriceBook("fixture");
        book.AddExchange(JsonNode.Parse("""
            {
              "core":{"primary":"divine","rates":{"divine":1,"exalted":40}},
              "items":[{"id":"divine","name":"Divine Orb"},{"id":"chaos","name":"Chaos Orb"},{"id":"flux12","name":"Thaumaturgic Flux (Level 12)"}],
              "lines":[{"id":"divine","primaryValue":1},{"id":"chaos","primaryValue":0.125},{"id":"flux12","primaryValue":0.375}]
            }
            """)!, "Currency");
#if KOREAN_ONLY
        Check(book.Find("Divine Orb") is not null && book.Find("Chaos Orb") is not null, "unchanged canonical English IDs still resolve internally");
        Check(book.Match("Divine Orb", "en") is null && book.Match(DivineKo, "de")?.Name == "Divine Orb", "native English matching cannot be re-enabled");
#else
        Check(book.Match("Divine Orb")?.Name == "Divine Orb", "English regression");
        Check(book.Match("Chaos Orb")?.Name == "Chaos Orb", "English second price regression");
#endif
        Check(book.Match(DivineKo.Replace(" ", "  "), "ko")?.Name == "Divine Orb", "Korean canonical exact match ignores OCR spacing");
        // Use the production parser for language parity regardless of installed OCR packs.
        var parseReward = typeof(RemnantReader).GetMethod("ParseReward", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("shared RemnantReader parser not found");
        (int Count, string Name)? Parse(string input) =>
            ((int, string)?)parseReward.Invoke(null, [input]);
#if KOREAN_ONLY
        string[] languages = [GameLanguage.Korean];
#else
        string[] languages = [GameLanguage.English, GameLanguage.German, GameLanguage.Korean];
#endif
        foreach (string language in languages)
        {
            var divine = GameNames.In(language, "Divine Orb");
            var canonical = (Name: "Divine Orb", Price: book.Find("Divine Orb"));
            Check(book.Match(divine, language) == canonical, $"{language}: exact localized name uses shared price matching");
            Check(book.Match(divine[..^1], language) == canonical, $"{language}: one-character OCR difference uses shared fuzzy price matching");
            Check(Parse("3x " + divine) == (3, divine), $"{language}: valid prefix preserves quantity");
            Check(Parse("lx " + divine) == (1, divine), $"{language}: known digit lookalike decoded");
            var malformed = "3)( " + divine;
            Check(Parse(malformed) == (1, malformed) && book.Match(malformed, language) == canonical,
                $"{language}: inherited malformed-prefix fallback can price one item");
            Check(Parse("3x" + divine) == (1, "3x" + divine), $"{language}: no special path for a missing separator space");
            var flux12 = GameNames.In(language, "Thaumaturgic Flux (Level 12)");
            var flux13 = GameNames.In(language, "Thaumaturgic Flux (Level 13)");
            Check(book.Match(flux12, language)?.Name == "Thaumaturgic Flux (Level 12)" && book.Match(flux13, language) is null,
                $"{language}: a distinct level is never priced as its neighbour");
        }
        Check(book.Match("미발견", "ko") is null, "unrelated Korean text gets no price");
        CatalogItem Item(string name, string? ko) => new(name, name, ko, "currency", "", 1, 1, "", "", 10);
        var sample = Item("Divine Orb", "Divine Orb");
        Check(TitleReader.Match([DivineKo], [sample], "ko")?.Item == sample, "canonical title wins over catalogue placeholder");
        Check(TitleReader.Match([DivineKo], [sample, Item("Other", DivineKo)], "ko") is null, "ambiguous tooltip title is not guessed");
#if KOREAN_ONLY
        Check(TitleReader.Match(["Divine Orb"], [sample], "en") is null && TitleReader.Match([DivineKo], [sample], "de")?.Item == sample,
            "tooltip language cannot revert to English or German");
#else
        Check(TitleReader.Match(["Divine Orb"], [sample], "en")?.Item == sample, "English tooltip regression");
#endif

        string ui = Path.Combine(data, "ui");
        var ocr = new TitleReader();
        using var rewards = new RemnantReader(ui, ocr);
        var korean = MakeRemnantFixture(ui, "2x " + DivineKo);
        var file = Path.Combine(output, "korean-remnant-fixture.png");
        using (var stream = File.Create(file))
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(korean));
            enc.Save(stream);
        }
        using var image = Cv2.ImRead(file);
        using var shot = GameCapture.Stored(image, language: "ko");
        var list = rewards.Locate(shot.Image);
        Check(list is not null, "synthetic fixture hits the production Expedition anchor");
        if (!TitleReader.Available("ko-KR"))
        {
            Console.WriteLine("SKIP Windows Korean OCR not installed");
            return 2;
        }

        var seen = rewards.ReadAsync(shot.Image, list!, shot.Language).GetAwaiter().GetResult();
        // Print raw reading on failures, without interpreting unrelated text as a reward.
        Console.WriteLine("OCR " + string.Join(", ", seen.Select(r => $"{r.Count}x {r.Text}")));
        var found = seen.SingleOrDefault(r => r.Count == 2 && book.Match(r.Text, "ko")?.Name == "Divine Orb");
        Check(found is not null, "Windows Korean OCR plus production quantity parser and price resolver");
        var labels = Labels.ForRows(seen, list!, book, 0, language: "ko");
        Check(labels.Any(l => l.Text == "2.00 div"), "production Expedition price label includes the 2x multiplier");

#if KOREAN_ONLY
        var forcedKo = rewards.ReadAsync(shot.Image, list!, "en").GetAwaiter().GetResult();
        Check(forcedKo.Any(r => r.Count == 2 && book.Match(r.Text, "de")?.Name == "Divine Orb"),
            "explicit English OCR argument still runs real Korean WinRT recognition");
        using var forcedFrame = GameCapture.Stored(image, language: "de");
        Check(forcedFrame.Language == "ko", "stored game capture is normalized to Korean");
        using var pipe = new Pipeline(Path.Combine(data, "catalog"), ui);
        var activeReaders = GameWindows.Standard(pipe).All.Select(w => w.GetType().Name).ToArray();
        Check(activeReaders.SequenceEqual(["FavoursGameWindow", "StashGameWindow", "RemnantGameWindow"]),
            "both live and diagnostic registry exclude Island Rumours and trade tooltip readers");
        Check(typeof(GameNames).Assembly.GetType("Poe2Pricer.Core.RumourGameWindow") is null,
            "Island Rumours reader not compiled into the Korean-only runtime");
#else
        if (TitleReader.Available("en-US"))
        {
            // Mapping above always runs; only pixel OCR is optional on a Korean Windows host.
            var english = MakeRemnantFixture(ui, "2x Divine Orb");
            using var buffer = new MemoryStream();
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(english));
            enc.Save(buffer);
            using var enImage = Cv2.ImDecode(buffer.ToArray(), ImreadModes.Color);
            var enRows = rewards.ReadAsync(enImage, rewards.Locate(enImage)!, "en").GetAwaiter().GetResult();
            Check(enRows.Any(r => r.Count == 2 && book.Match(r.Text, "en")?.Name == "Divine Orb"), "English OCR regression fixture");
        }
        else
            Console.WriteLine("SKIP English pixel OCR (no en-US OCR installed); English mapping and tooltip regressions passed.");
#endif
        return 0;
    }

    private static BitmapSource MakeRemnantFixture(string ui, string row)
    {
        const int width = 2560;
        const int height = GameView.ReferenceHeight;
        var anchor = new BitmapImage(new Uri(Path.Combine(ui, "runeshape-page.png")));
        var layout = Tuning.Remnants.Layouts.Single(l => l.Mode == UiMode.KeyboardMouse);
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(Brushes.Black, null, new System.Windows.Rect(0, 0, width, height));
            drawing.DrawImage(anchor, new System.Windows.Rect(layout.X, layout.Y, anchor.PixelWidth, anchor.PixelHeight));
            var line = new FormattedText(row, CultureInfo.GetCultureInfo("ko-KR"), FlowDirection.LeftToRight,
                new Typeface("Malgun Gothic"), 31, Brushes.White, 1);
            drawing.DrawText(line, new Point(layout.List.Right - 24 - line.Width, layout.List.Y + 35));
        }
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        return image;
    }
}
