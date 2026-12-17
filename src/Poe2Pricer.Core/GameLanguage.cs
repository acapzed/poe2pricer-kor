namespace Poe2Pricer.Core;

// The game client language, independent of the application's window language.
public static class GameLanguage
{
    public const string English = "en";
    public const string German = "de";
    public const string Korean = "ko";
    public const string OverrideVariable = "POE2PRICER_GAME_LANGUAGE";

#if KOREAN_ONLY
    public const string Default = Korean;
    public static bool IsKoreanOnly => true;
    public static string? Recognized(string? code) => code?.Trim().ToLowerInvariant() is "ko" or "ko-kr" ? Korean : null;
    public static string Known(string? code) => Korean;
    public static bool SupportsDetailedPanels(string? code) => false;
    public static string OcrTag(string? code) => "ko-KR";
#else
    public const string Default = English;
    public static bool IsKoreanOnly => false;

    public static string? Recognized(string? code) => code?.Trim().ToLowerInvariant() switch
    {
        "en" or "en-us" => English,
        "de" or "de-de" => German,
        "ko" or "ko-kr" => Korean,
        _ => null,
    };

    public static string Known(string? code) => Recognized(code) ?? English;

    // Island rumours and waystone/tablet tooltip prices are disabled in the Korean client.
    // The application display language is independent; existing EN/DE panels keep working.
    public static bool SupportsDetailedPanels(string? code) => Known(code) != Korean;

    // German uses the existing English recognizer and matching data. Korean needs Hangul OCR.
    public static string OcrTag(string? code) => Known(code) == Korean ? "ko-KR" : "en-US";
#endif
}
