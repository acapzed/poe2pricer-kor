namespace Poe2Pricer.Core;

// A rumour as the game writes it on the panel ("Somethin' fishy..."), and the island it hints at.
public sealed record RumourText(string Text, string Island);

// The rumour texts of the game, built into the program: nothing is fetched at run time (a
// download is one more thing that can be tampered with or fail). Taken from the game's table
// of endgame maps, which holds one "expedition clue" per island. When the game adds a rumour,
// its line is still named by the OCR and its picture
// remembered (RumourShapes); `poe2pricer rumour-texts` compares this list with the game's
// tables as published now.
public static class RumourTexts
{
    public static readonly IReadOnlyList<RumourText> All =
    [
        new("All that glitters...", "Castaway"),
        new("Almost paradise.", "Untainted Paradise"),
        new("A good fellow...", "Moment of Zen"),
        new("Reflective waters...", "The Fractured Lake"),
        new("Crazed Chieftain...", "The Jade Isles"),
        new("Somethin' fishy...", "Barren Atoll"),
        new("End of the circle...", "Sprawling Jungle"),
        new("The last to fall...", "Mournful Cliffside"),
        new("Stardrinker...", "Secluded Temple"),
        new("Origin of the fall...", "Obscure Island"),
        new("Nothin' to drink...", "Stagnant Basin"),
        new("Unknown ruins...", "Exhumed Ruins"),
        new("It's dry at least...", "Sloughed Gully"),
        new("Fallen stars...", "Moor of Fallen Skies"),
        new("Endless cliffs...", "Craggy Peninsula"),
        new("Warm but risky...", "Grazed Prairie"),
        new("Bleak and awful...", "Bleached Shoals"),
        new("Wild roaming free...", "Lush Isle"),
        new("Cold as ice...", "Frigid Bluffs"),
        new("Sulphite!", "Scorched Cay"),
    ];

    // The same texts as the German client writes them (the same table, the column of the
    // language), by the English text: the rumour table knows a rumour by that.
    public static readonly IReadOnlyDictionary<string, string> German = new Dictionary<string, string>
    {
        ["All that glitters..."] = "Alles, was glänzt ...",
        ["Almost paradise."] = "Fast wie im Paradies.",
        ["A good fellow..."] = "Ein guter Kerl ...",
        ["Reflective waters..."] = "Spiegelnde Gewässer ...",
        ["Crazed Chieftain..."] = "Verrückter Häuptling ...",
        ["Somethin' fishy..."] = "Da ist was faul ...",
        ["End of the circle..."] = "Das Ende des Kreises ...",
        ["The last to fall..."] = "Die Letzte, die gefallen ist ...",
        ["Stardrinker..."] = "Sternentrinker ...",
        ["Origin of the fall..."] = "Der Ursprung des Untergangs ...",
        ["Nothin' to drink..."] = "Nichts zu trinken ...",
        ["Unknown ruins..."] = "Unbekannte Ruinen ...",
        ["It's dry at least..."] = "Wenigstens ist es trocken ...",
        ["Fallen stars..."] = "Gefallene Sterne ...",
        ["Endless cliffs..."] = "Endlose Klippen ...",
        ["Warm but risky..."] = "Warm, aber riskant ...",
        ["Bleak and awful..."] = "Düster und schrecklich ...",
        ["Wild roaming free..."] = "Wild und frei ...",
        ["Cold as ice..."] = "So kalt wie Eis ...",
        ["Sulphite!"] = "Sulfit!",
    };

    // The islands as the German client names them (same data: the area each rumour's map
    // stands for), by the English text of the rumour.
    public static readonly IReadOnlyDictionary<string, string> GermanIslands = new Dictionary<string, string>
    {
        ["All that glitters..."] = "Schiffbruch",
        ["Almost paradise."] = "Unberührtes Paradies",
        ["A good fellow..."] = "Augenblick des Zen",
        ["Reflective waters..."] = "Der zerbrochene See",
        ["Crazed Chieftain..."] = "Die Jadeinseln",
        ["Somethin' fishy..."] = "Ödes Atoll",
        ["End of the circle..."] = "Weitläufiger Dschungel",
        ["The last to fall..."] = "Trostlose Steilküste",
        ["Stardrinker..."] = "Abgelegener Tempel",
        ["Origin of the fall..."] = "Geheimnisvolle Insel",
        ["Nothin' to drink..."] = "Stagnierendes Becken",
        ["Unknown ruins..."] = "Exhumierte Ruinen",
        ["It's dry at least..."] = "Abgetragene Schlucht",
        ["Fallen stars..."] = "Heide der Untergegangenen Himmel",
        ["Endless cliffs..."] = "Zerklüftete Halbinsel",
        ["Warm but risky..."] = "Abgegraste Prärie",
        ["Bleak and awful..."] = "Gebleichte Untiefen",
        ["Wild roaming free..."] = "Üppige Insel",
        ["Cold as ice..."] = "Kalte Klippen",
        ["Sulphite!"] = "Verbrannte Sandbank",
    };


    // Korean in-game strings from the same 20 map pages linked by both localized tables:
    // https://poe2db.tw/kr/Island_Rumours and https://poe2db.tw/us/Island_Rumours.
    // English game text remains the stable lookup side, not a machine-translated rating key.
    public static readonly IReadOnlyDictionary<string, RumourText> Korean = new Dictionary<string, RumourText>
    {
        ["All that glitters..."] = new("반짝인다고 다 좋은 것은 아니다...", "조난자"),
        ["Almost paradise."] = new("가히 낙원이라 부를 만한 곳.", "때묻지 않은 낙원"),
        ["A good fellow..."] = new("선량한 자...", "한 순간의 선"),
        ["Reflective waters..."] = new("반사하는 물...", "분열된 호수"),
        ["Crazed Chieftain..."] = new("미쳐버린 부족장...", "비취 군도"),
        ["Somethin' fishy..."] = new("무언가 수상하다...", "불모의 산호섬"),
        ["End of the circle..."] = new("순환의 끝...", "뻗어 가는 밀림"),
        ["The last to fall..."] = new("최후의 보루...", "음울한 낭떠러지"),
        ["Stardrinker..."] = new("별 흡수자...", "외딴 사원"),
        ["Origin of the fall..."] = new("몰락의 기원...", "후미진 섬"),
        ["Nothin' to drink..."] = new("흡수할 것이 없다...", "고인 분지"),
        ["Unknown ruins..."] = new("알려지지 않은 유적...", "파헤쳐진 폐허"),
        ["It's dry at least..."] = new("적어도 축축하지는 않다...", "진창이 된 고랑"),
        ["Fallen stars..."] = new("떨어진 별...", "무너진 하늘의 황야"),
        ["Endless cliffs..."] = new("끝없는 계곡...", "바위투성이 반도"),
        ["Warm but risky..."] = new("따뜻하지만 위험하다...", "풀이 뜯긴 프레리"),
        ["Bleak and awful..."] = new("음산하고 끔찍한 곳...", "표백된 모래톱"),
        ["Wild roaming free..."] = new("자유로이 활보하는 야생...", "우거진 섬"),
        ["Cold as ice..."] = new("얼음장처럼 추운 곳...", "차디찬 절벽"),
        ["Sulphite!"] = new("아황산염!", "그을린 암초"),
    };

    private static readonly ILookup<string, RumourText> KoreanIndex =
        All.ToLookup(t => KoreanKey(Korean[t.Text].Text));

    // Strip only an exact label and ignore spacing/punctuation. No partial, phonetic or
    // fuzzy match: a damaged clue must never pick a different island's rating.
    public static string KoreanKey(string text)
    {
        const string prefix = "섬의소문";
        string key = GameNames.KoreanKey(text);
        return key.StartsWith(prefix, StringComparison.Ordinal) ? key[prefix.Length..] : key;
    }

    public static RumourText? MatchKorean(string text)
    {
        var matches = KoreanIndex[KoreanKey(text)].Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    // Rumour and island as the client of this language names them, for the table the overlay
    // draws beside the panel (it follows the game's language, not the program window's);
    // null: as the rumour table has them (English).
    public static (string Rumour, string Island)? Shown(string language, string english) => GameLanguage.Known(language) switch
    {
        GameLanguage.German when German.TryGetValue(english, out var rumour) => (rumour, GermanIslands[english]),
        GameLanguage.Korean when Korean.TryGetValue(english, out var rumour) => (rumour.Text, rumour.Island),
        _ => null,
    };

    // The texts as the client of this language writes them, each with the English text it
    // stands for. A language without texts of its own: the English ones.
    public static IReadOnlyList<(string Shown, string English)> In(string language) =>
        All.Select(t => (Shown(language, t.Text)?.Rumour ?? t.Text, t.Text)).ToArray();
}
