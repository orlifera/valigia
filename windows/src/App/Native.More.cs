using System;
using System.Runtime.InteropServices;

namespace Kit;

public static partial class Native
{
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool AttachConsole(uint pid);
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)] static extern IntPtr SendText(IntPtr h, uint message, IntPtr w, string l, uint flags, uint timeout, out IntPtr result);
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr a, IntPtr b);

    /// Tells Explorer and the open programs that settings have changed. Slow programs are not waited for.
    public static void SettingsChanged()
    {
        foreach (var part in new[] { "ImmersiveColorSet", "TraySettings", "Environment" }) SendText(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, part, 2 /* not the ones that hang */, 300, out _);
        SHChangeNotify(0x08000000 /* associations */, 0, IntPtr.Zero, IntPtr.Zero);
    }
}
