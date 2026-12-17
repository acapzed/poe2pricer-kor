using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using Poe2Pricer.Core;
using Poe2Pricer.Core.Market;
using Poe2Pricer.Core.Tablets;
using Poe2Pricer.Core.Waystones;
using WpfRect = System.Windows.Rect;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var data = Path.GetFullPath(args[0]);
        string ui = Path.Combine(data, "ui");
        var output = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(output);
        Environment.SetEnvironmentVariable("POE2PRICER_FOLDER", output);
        using var pipeline = new Pipeline(Path.Combine(data, "catalog"), ui);
        var fake = new CountingPrices();
        var all = GameWindows.Standard(pipeline, fake);
        var tooltip = all.All.OfType<TooltipGameWindow>().Single();
        var stash = all.All.OfType<StashGameWindow>().Single();
        var book = Task.FromResult(new PriceBook("fixture"));
        var context = new LookContext(RumourBook.LoadCached(output), new Settings { LiveTradePrice = true }, Console.WriteLine);
        Check(!GameLanguage.SupportsDetailedPanels(" KO-kr ") && GameLanguage.SupportsDetailedPanels("en-US")
            && GameLanguage.SupportsDetailedPanels("de-DE"), "game language aliases and EN/DE gate");
        // Changing the tool UI is not changing the game client language.
        Texts.Language = GameLanguage.Korean;
        Check(GameLanguage.SupportsDetailedPanels(GameLanguage.English), "Korean app UI does not disable English game panels");
        bool latinOcr = TitleReader.Available("en-US");
        if (!latinOcr)
            Console.WriteLine("SKIP Latin pixel OCR: en-US package unavailable; injecting readings parsed from fixture text.");

        using var ws = MakeFrame(ui, false, ["Abandoned Gambit", "Waystone (Tier 15)", "Revives Available: 2", "Can be used in a Map Device"]);
        using var ts = MakeFrame(ui, false, ["Riss-Tafel", "", "10 Nutzungen übrig", "Kann in einem Kartenapparat verwendet werden"]);
        using var hosted = MakeFrame(ui, true, ["Abandoned Gambit", "Waystone (Tier 15)", "Revives Available: 2", "Can be used in a Map Device"]);
        using var wsEn = GameCapture.Stored(ws, language: "en");
        using var tsDe = GameCapture.Stored(ts, language: "de");
        using var stashEn = GameCapture.Stored(hosted, language: "en");
        Check(tooltip.IsThere(wsEn) && tooltip.IsThere(tsDe) && stash.IsThere(stashEn), "matched positive artwork anchors");
        var en = latinOcr ? all.LookAsync(wsEn, context, w => w == tooltip).GetAwaiter().GetResult()
            : ParsedTooltip(tooltip, pipeline, wsEn, hosted: false, tablet: false);
        var de = latinOcr ? all.LookAsync(tsDe, context, w => w == tooltip).GetAwaiter().GetResult()
            : ParsedTooltip(tooltip, pipeline, tsDe, hosted: false, tablet: true);
        var held = latinOcr ? all.LookAsync(stashEn, context, w => w == stash).GetAwaiter().GetResult()
            : ParsedHost(stash, pipeline, stashEn, ParsedTooltip(tooltip, pipeline, stashEn, hosted: true, tablet: false));
        Check(en is not null && de is not null && held is not null && TooltipGameWindow.Exact(held) is not null, "normal EN/DE opening and hosted Alt+D");
        var live = en!.LabelAsync(wsEn, book, context).GetAwaiter().GetResult();
        Check(live.Labels.Length > 0 && fake.Next() == "waystone", "English live waystone invokes fake trade only");
        var quiet = context with { Settings = new Settings { LiveTradePrice = false } };
        var exact = TooltipGameWindow.Exact(de!);
        Check(exact is not null && exact.LabelAsync(tsDe, book, quiet).GetAwaiter().GetResult().Labels.Length > 0 && fake.Next() == "tablet",
            "German tablet Alt+D asks fake trade even with live off");

        foreach (var (raw, allowed) in new[] { (ws, false), (ts, false), (hosted, true) })
        {
            using var ko = GameCapture.Stored(raw, language: "ko-KR");
            Check(!tooltip.IsThere(ko) && all.LookAsync(ko, context, w => w == tooltip).GetAwaiter().GetResult() is null
                && all.LookAsync(ko, context with { Observe = true }, w => w == tooltip).GetAwaiter().GetResult() is null,
                "Korean auto, manual and diagnostic/CLI tooltip entry off");
            if (allowed)
            {
                var ordinary = all.LookAsync(ko, context, w => w == stash).GetAwaiter().GetResult();
                var description = ordinary?.LabelAsync(ko, book, context).GetAwaiter().GetResult().Description;
                Check(ordinary is not null && TooltipGameWindow.Exact(ordinary) is null &&
                    description?.GetType().GetProperty("Tooltip") is { } property && property.GetValue(description) is null,
                    "Korean regular stash still opens and has no hosted tooltip or Alt+D");
                Check(held!.Glance(ko, book.Result, context) is Glance.Relabel &&
                    TooltipGameWindow.Exact(held.FollowAsync(ko, context).GetAwaiter().GetResult()!) is null,
                    "switching game to Korean drops an already open hosted tooltip");
            }
        }
        using var koSwitch = GameCapture.Stored(ws, language: "ko");
        Check(live.Next.Glance(koSwitch, book.Result, context) is Glance.Gone &&
            live.Next.FollowAsync(koSwitch, context).GetAwaiter().GetResult() is null &&
            TooltipGameWindow.Exact(live.Next)!.LabelAsync(koSwitch, book, context).GetAwaiter().GetResult().Labels.Length == 0,
            "language switch clears existing tooltip, blocks follow and pending Alt+D");
        Check(fake.Count == 2, "no fake trade calls beyond the two EN/DE positives");
        return 0;
    }

    // If Windows lacks optional Latin OCR, keep the actual anchors and use the real
    // EN/DE string parsers and open-window implementations; substitute only for OCR.
    private static object Build(Type type, params object?[] args) =>
        type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(c => c.GetParameters().Length == args.Length).Invoke(args);

    private static IOpenWindow ParsedTooltip(TooltipGameWindow kind, Pipeline pipeline, GameCapture.Frame frame, bool hosted, bool tablet)
    {
        var w = tablet ? null : WaystoneTooltip.Parse(["Abandoned Gambit", "Waystone (Tier 15)", "Revives Available: 2", "Can be used in a Map Device"]);
        var t = tablet ? TabletTooltip.Parse(["Riss-Tafel", "10 Nutzungen übrig"]) : null;
        Check(w?.Understood == true || t?.Understood == true, "real EN/DE text parser produces an understood reading");
        var reading = Build(typeof(TooltipGameWindow).GetNestedType("Reading", BindingFlags.NonPublic)!, w, t);
        var box = pipeline.WaystoneTooltips(frame.Image, frame.Popup).First();
        return (IOpenWindow)Build(typeof(TooltipGameWindow).GetNestedType("Open", BindingFlags.NonPublic)!,
            kind, box, reading, frame.Popup, null, null, false, default(DateTimeOffset), null, false,
            hosted ? null : pipeline.Inventory.Locate(frame.Image), hosted, frame.Language);
    }

    private static IOpenWindow ParsedHost(StashGameWindow kind, Pipeline pipeline, GameCapture.Frame frame, IOpenWindow tooltip)
    {
        var tab = pipeline.Stash.Locate(frame.Image)!;
        return (IOpenWindow)Build(typeof(StashGameWindow).GetNestedType("Open", BindingFlags.NonPublic)!,
            kind, tab, pipeline.Stash.Read(frame.Image, tab), tooltip);
    }

    private static void Check(bool value, string description)
    {
        if (!value) throw new InvalidOperationException(description);
        Console.WriteLine("PASS " + description);
    }

    private static Mat MakeFrame(string ui, bool stash, string[] rows)
    {
        const int width = 2560, height = GameView.ReferenceHeight, x = 940, y = 210, w = 740;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new WpfRect(0, 0, width, height));
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Length == 0) continue;
                var f = new FormattedText(rows[i], CultureInfo.GetCultureInfo("en-US"), FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 29, Brushes.White, 1);
                dc.DrawText(f, new System.Windows.Point(x + 82, y + i * 34));
            }
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        using var buffer = new MemoryStream();
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        png.Save(buffer);
        var mat = Cv2.ImDecode(buffer.ToArray(), ImreadModes.Color);

        void Piece(string file, int px, int py, double scale = 1, bool right = false)
        {
            using var src = Cv2.ImRead(Path.Combine(ui, file));
            using var shape = new Mat();
            Cv2.Resize(src, shape, new OpenCvSharp.Size((int)Math.Round(src.Width * scale), (int)Math.Round(src.Height * scale)), 0, 0, InterpolationFlags.Area);
            using var dst = new Mat(mat, new OpenCvSharp.Rect(right ? px - shape.Width : px, py, shape.Width, shape.Height));
            shape.CopyTo(dst);
        }

        Piece("tooltip-header-rare-left.png", x, y, Tuning.Occluders.HeaderScale);
        Piece("tooltip-header-rare-right.png", x + w, y, Tuning.Occluders.HeaderScale, right: true);
        foreach (var p in Tuning.Inventory.Pieces.Where(p => p.Only is null))
            Piece("inventory-" + p.Name + ".png", 1580 + (int)Math.Round(p.X * .9), 100 + (int)Math.Round(p.Y * .9), .9);
        if (stash) Piece("stash-orbs.png", 40, 240);
        return mat;
    }

    private sealed class CountingPrices : ITradePrices
    {
        private readonly System.Collections.Concurrent.BlockingCollection<string> calls = new();
        private int count;
        public int Count => Volatile.Read(ref count);
        public string Next() => calls.TryTake(out var item, 2500) ? item : "no call";
        private Task<TradeAnswer> Price(string kind)
        {
            Interlocked.Increment(ref count);
            calls.Add(kind);
            return Task.FromResult(new TradeAnswer(new TradePrice(1m, 1, DateTimeOffset.UtcNow, "fixture")));
        }
        public Task<TradeAnswer> ForAsync(WaystoneReading reading, WaystoneProfile? profile, int tolerance, string league, CancellationToken token = default) => Price("waystone");
        public Task<TradeAnswer> ForAsync(TabletReading reading, TabletProfile? profile, int tolerance, string league, CancellationToken token = default) => Price("tablet");
    }
}
