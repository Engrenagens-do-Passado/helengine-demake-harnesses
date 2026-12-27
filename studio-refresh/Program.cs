using System.Runtime.InteropServices;
using System.Security.Cryptography;

// A manual graphics refresh for the isolated studio only. Never opens a desktop display.
static class LabRefresh
{
    const string Display = ":196";
    const string WindowTitle = "24/7 Helen of Code Channel - Google Chrome";
    const string Xlib = "libX11.so.6";

    static async Task<int> Main(string[] args)
    {
        if (!OperatingSystem.IsLinux() || args.Length != 2 || args[0] is not ("--check" or "--refresh") ||
            args[1].Length != 64 || !args[1].All(char.IsAsciiHexDigit))
            return Fail("Usage on studio Linux: LabRefresh --check|--refresh expected-css-sha256");

        var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (string.IsNullOrEmpty(runtime) || Environment.GetEnvironmentVariable("DISPLAY") != Display ||
            Environment.GetEnvironmentVariable("XAUTHORITY") != Path.Join(runtime, "helen-code-screen", "xauth"))
            return Fail("Expected the dedicated Helen of Code screen");
        using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:8798/"), Timeout = TimeSpan.FromSeconds(4) };
        var css = await http.GetByteArrayAsync("studio.css");
        if (!Convert.ToHexString(SHA256.HashData(css)).Equals(args[1], StringComparison.OrdinalIgnoreCase))
            return Fail("The expected stylesheet is not served yet");
        var d = XOpenDisplay(Display);
        if (d == IntPtr.Zero) return Fail("Studio screen unavailable");
        try
        {
            XGetInputFocus(d, out var window, out _);
            var root = XDefaultRootWindow(d);
            if (XQueryPointer(d, root, out _, out var underCursor, out _, out _, out _, out _, out var mask) == 0 || mask != 0)
                return Fail("Screen unavailable or a key is held");
            if (window == 1) window = underCursor; // X11 PointerRoot without a window manager
            if (window == 0 || XGetGeometry(d, window, out _, out var left, out var top, out var w, out var h, out _, out _) == 0 ||
                left != 0 || top != 0 || w is < 1919 or > 1920 || h is < 1079 or > 1080)
                return Fail("Expected the focused 1080p studio window");
            // Modern Chrome sets UTF8_STRING. XFetchName only accepts old XA_STRING titles.
            nuint utf8 = XInternAtom(d, "UTF8_STRING", 1), prop = XInternAtom(d, "_NET_WM_NAME", 1);
            if (prop == 0 || utf8 == 0 ||
                XGetWindowProperty(d, window, prop, 0, 128, 0, utf8, out var type, out var format, out var length, out var more, out var title) != 0 ||
                title == IntPtr.Zero) return Fail("Cannot validate the focused studio window");
            try
            {
                if (type != utf8 || format != 8 || length != (nuint)WindowTitle.Length || more != 0 ||
                    Marshal.PtrToStringUTF8(title, (int)length) != WindowTitle) return Fail("Wrong focused window");
            }
            finally { XFree(title); }
            Console.WriteLine("Verified dedicated Chrome on :196 and the served CSS");
            if (args[0] == "--check") return 0;
            var f5 = XKeysymToKeycode(d, 0xffc2);
            if (f5 == 0) return Fail("No refresh key on screen");
            int down = XTestFakeKeyEvent(d, f5, 1, 0);
            int up = XTestFakeKeyEvent(d, f5, 0, 0);
            XSync(d, 0);
            if (down == 0 || up == 0) return Fail("Refresh failed");
            Console.WriteLine("Sent one F5 to the studio browser");
            return 0;
        }
        finally { XCloseDisplay(d); }
    }

    static int Fail(string reason) { Console.Error.WriteLine(reason); return 1; }
    [DllImport(Xlib)] static extern IntPtr XOpenDisplay(string display);
    [DllImport(Xlib)] static extern int XCloseDisplay(IntPtr display);
    [DllImport(Xlib)] static extern int XGetInputFocus(IntPtr display, out nuint window, out int revert);
    [DllImport(Xlib)] static extern nuint XDefaultRootWindow(IntPtr display);
    [DllImport(Xlib)] static extern int XQueryPointer(IntPtr display, nuint w, out nuint root, out nuint child, out int x, out int y, out int wx, out int wy, out uint mask);
    [DllImport(Xlib)] static extern int XGetGeometry(IntPtr display, nuint window, out nuint root, out int x, out int y, out uint width, out uint height, out uint border, out uint depth);
    [DllImport(Xlib)] static extern nuint XInternAtom(IntPtr display, string atom, int existing);
    [DllImport(Xlib)] static extern int XGetWindowProperty(IntPtr display, nuint window, nuint property, nint offset, nint length, int delete, nuint requestedType, out nuint actualType, out int format, out nuint returned, out nuint after, out IntPtr data);
    [DllImport(Xlib)] static extern int XFree(IntPtr address);
    [DllImport(Xlib)] static extern byte XKeysymToKeycode(IntPtr display, nuint symbol);
    [DllImport(Xlib)] static extern int XSync(IntPtr display, int discard);
    [DllImport("libXtst.so.6")] static extern int XTestFakeKeyEvent(IntPtr display, uint code, int down, nuint delay);
}