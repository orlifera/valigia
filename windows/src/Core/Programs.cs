using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Valigia.Core;

/// What Valigia asks of winget, and what it makes of the answers.
public static partial class Programs
{
    /// Names are handed to another program, so anything but a plain one is dropped.
    public static bool IsId(string? s) => s is { Length: < 150 } && Id().IsMatch(s);
    public static bool IsExtension(string? s) => s is { Length: < 150 } && Extension().IsMatch(s);
    public static bool IsStoreName(string? s) => s is { Length: < 150 } && Store().IsMatch(s);
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9+_-]*(\.[A-Za-z0-9+_-]+){1,8}\z")] private static partial Regex Id();
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9_-]*\.[A-Za-z0-9][A-Za-z0-9._-]*\z")] private static partial Regex Extension();
    [GeneratedRegex(@"^[A-Za-z0-9.-]+_[a-z0-9]{13}\z")] private static partial Regex Store();

    public static string[] Export(string file) => ["export", "--output", file, "--source", "winget", "--accept-source-agreements", "--disable-interactivity"];
    public static string[] Install(string id) => ["install", "--id", id, "--exact", "--source", "winget", "--silent", "--no-upgrade", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity"];

    /// The names in a file from `winget export`.
    public static IReadOnlyList<string> Read(string? json)
    {
        try
        {
            return [.. ((JsonNode.Parse(json ?? "") as JsonObject)?["Sources"] as JsonArray ?? []).OfType<JsonObject>().SelectMany(s => s["Packages"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(p => p["PackageIdentifier"] is JsonValue v && v.TryGetValue(out string? s) ? s : null).OfType<string>().Where(s => !Windows.Any(w => s.StartsWith(w, StringComparison.OrdinalIgnoreCase)) && s != "Microsoft.Edge").Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (JsonException) { return []; }
    }
    /// Every PC with Windows 11 has these, and keeps them up to date by itself.
    static readonly string[] Windows = ["Microsoft.AppInstaller", "Microsoft.EdgeWebView2Runtime", "Microsoft.UI.Xaml.", "Microsoft.VCLibs."];
    /// `winget export` prints a line for each program it doesn't know, in the language of Windows, with the name at the end.
    public static IReadOnlyList<string> Unknown(string output, IEnumerable<string> installed)
    {
        var lines = output.Split('\n').Select(l => l.Trim()).ToList(); return [.. installed.Where(n => n != "Microsoft Edge" && lines.Any(l => l.EndsWith(": " + n, StringComparison.Ordinal) || l.EndsWith("：" + n, StringComparison.Ordinal) || l.EndsWith(":" + n, StringComparison.Ordinal)))];
    }
    /// The names in VS Code's own list of extensions.
    public static IReadOnlyList<string> Extensions(string? json)
    {
        try
        {
            return [.. (JsonNode.Parse(json ?? "") as JsonArray ?? []).OfType<JsonObject>().Select(x => x["identifier"] is JsonObject i && i["id"] is JsonValue v && v.TryGetValue(out string? s) ? s : null)
                .Where(IsExtension).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (JsonException) { return []; }
    }
    /// A file that `winget import` takes, so that a suitcase is of use without Valigia. Valigia itself never reads it back.
    public static string File(IEnumerable<string> ids) => new JsonObject
    {
        ["$schema"] = "https://aka.ms/winget-packages.schema.2.0.json", ["CreationDate"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fff-00:00", System.Globalization.CultureInfo.InvariantCulture),
        ["Sources"] = new JsonArray(new JsonObject
        {
            ["Packages"] = new JsonArray([.. ids.Where(IsId).Select(i => new JsonObject { ["PackageIdentifier"] = i })]),
            ["SourceDetails"] = new JsonObject { ["Argument"] = "https://cdn.winget.microsoft.com/cache", ["Identifier"] = "Microsoft.Winget.Source_8wekyb3d8bbwe", ["Name"] = "winget", ["Type"] = "Microsoft.PreIndexed.Package" },
        }),
        ["WinGetVersion"] = "1.6.0",
    }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";

    /// Null when the program is there now. Otherwise the reason it isn't, in a few words.
    public static string? Trouble(int code) => unchecked((uint)code) switch
    {
        0 or 0x8A150061 or 0x8A15010D or 0x8A15010E or 0x8A15002B or 0x8A150109 => null,
        0x8A150014 => "winget doesn’t have it any more", 0x8A150010 or 0x8A150113 => "There is no version for this PC", 0x8A150011 => "The download was not what winget expected", 0x8A150008 => "It could not be downloaded",
        0x8A150019 => "It needs an administrator", 0x8A150056 => "It can’t be installed as administrator", 0x8A15000F or 0x8A150107 => "There is no connection", 0x8A150101 or 0x8A150103 or 0x8A150111 => "It is in use: close it and try again",
        0x8A150102 => "Another installation is running", 0x8A150105 => "The disk is full", 0x8A15010A or 0x8A15010B => "Restart the PC, then try again", 0x8A15010C => "It was cancelled", 0x8A15001B or 0x8A15001C or 0x8A15010F => "It is blocked by your organisation",
        _ => $"winget stopped with code 0x{code:X8}",
    };
}
