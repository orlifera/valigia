namespace Valigia.Core;

/// A setting of Windows that may travel: one named value in the registry, for this user only. Only these are read or written.
public sealed record Preference(string Key, string Name, string Title, IReadOnlyList<(int Value, string Words)>? Choices = null, int From = 0, int To = 1, bool Text = false)
{
    public string Id => $"pref:{Key}:{Name}";
    public bool Accepts(int v) => Choices is { } c ? c.Any(x => x.Value == v) : v >= From && v <= To;
    public string Words(int v) => Choices?.Where(x => x.Value == v).Select(x => x.Words).FirstOrDefault() ?? v.ToString();

    const string Current = @"Software\Microsoft\Windows\CurrentVersion\", Theme = Current + @"Themes\Personalize", Explorer = Current + "Explorer", Advanced = Explorer + @"\Advanced", Keyboard = @"Control Panel\Keyboard";
    static readonly (int, string)[] OnOff = [(1, "On"), (0, "Off")], Look = [(0, "Dark"), (1, "Light")];
    public static readonly IReadOnlyList<Preference> All =
    [
        new(Theme, "AppsUseLightTheme", "Colour of apps", Look), new(Theme, "SystemUsesLightTheme", "Colour of the taskbar", Look), new(Theme, "EnableTransparency", "Transparency", OnOff), new(Theme, "ColorPrevalence", "Accent colour on the taskbar", OnOff),
        new(Advanced, "TaskbarAl", "Taskbar buttons", [(0, "Left"), (1, "Centre")]), new(Advanced, "ShowTaskViewButton", "Task View button", OnOff), new(Current + "Search", "SearchboxTaskbarMode", "Search on the taskbar", [(0, "Hidden"), (1, "Icon"), (2, "Box"), (3, "Icon and label")]),
        new(Advanced, "TaskbarGlomLevel", "Combine taskbar buttons", [(0, "Always"), (1, "When full"), (2, "Never")]), new(Advanced, "ShowSecondsInSystemClock", "Seconds in the clock", OnOff), new(Advanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", "End task on the taskbar", OnOff),
        new(Advanced, "HideFileExt", "File extensions", [(0, "Shown"), (1, "Hidden")]), new(Advanced, "Hidden", "Hidden files", [(1, "Shown"), (2, "Hidden")]), new(Advanced, "UseCompactMode", "Compact view in Explorer", OnOff), new(Advanced, "LaunchTo", "Explorer opens", [(1, "This PC"), (2, "Home"), (3, "Downloads")]),
        new(Advanced, "NavPaneExpandToCurrentFolder", "Follow the open folder in the sidebar", OnOff), new(Explorer, "ShowRecent", "Recent files in Explorer", OnOff), new(Explorer, "ShowFrequent", "Frequent folders in Explorer", OnOff),
        new(Advanced, "SnapAssist", "Suggest windows to snap", OnOff), new(Advanced, "MultiTaskingAltTabFilter", "Browser tabs in Alt+Tab", [(0, "All"), (1, "Latest five"), (2, "Latest three"), (3, "None")]),
        new(Keyboard, "KeyboardSpeed", "Key repeat speed", To: 31, Text: true), new(Keyboard, "KeyboardDelay", "Delay until repeat", To: 3, Text: true), new(Keyboard, "PrintScreenKeyForSnippingEnabled", "Print Screen opens Snipping Tool", OnOff),
        new(@"Control Panel\Mouse", "MouseSensitivity", "Pointer speed", From: 1, To: 20, Text: true), new(@"Control Panel\Mouse", "SwapMouseButtons", "Main mouse button", [(0, "Left"), (1, "Right")], Text: true), new(@"Control Panel\Desktop", "WheelScrollLines", "Lines per notch of the wheel", From: 1, To: 100, Text: true),
    ];
}
/// Where the settings live. Value is null when there is none; Odd when there is one that Valigia doesn't understand and leaves alone.
public interface ISettings { (int? Value, bool Odd) Get(Preference p); void Set(Preference p, int? v); }
