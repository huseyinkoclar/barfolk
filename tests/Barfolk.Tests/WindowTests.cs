using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Barfolk;

/// <summary>Drives the real window. The two classes below run in parallel, each on its own UI thread.</summary>
static class LiveWindow
{
    public static string Run(Func<PetWindow, Func<string>, Task> script)
    {
        var stream = new MemoryStream();
        Exception? error = null;
        string Log() => System.Text.Encoding.UTF8.GetString(stream.ToArray());
        var thread = new Thread(() =>
        {
            var window = new PetWindow(Path.Combine(AppContext.BaseDirectory, "assets"), new StreamWriter(stream) { AutoFlush = true });
            window.Show();
            window.Dispatcher.InvokeAsync(async () =>
            {
                try { await script(window, Log); }
                catch (Exception e) { error = e; }
                window.Dispatcher.InvokeShutdown();
            });
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(80)), "timed out:\n" + Log());
        Assert.True(error is null, error + "\n" + Log());
        return Log();
    }

    public static async Task Click(PetWindow window, int times)
    {
        for (var i = 0; i < times; i++)
        {
            foreach (var routed in new[] { UIElement.MouseLeftButtonDownEvent, UIElement.MouseLeftButtonUpEvent })
                window.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routed });
            await Task.Delay(120);
        }
    }

    public static async Task Until(Func<bool> done, string what, int seconds = 20)
    {
        for (var i = 0; i < seconds * 10; i++) { if (done()) return; await Task.Delay(100); }
        Assert.Fail("never happened: " + what);
    }
}

public class ClickWindowTests
{
    [Fact]
    public void One_two_and_three_clicks_then_the_tray_icon() => LiveWindow.Run(async (window, log) =>
    {
        int Said() => log().Split("say: ").Length - 1;
        await Task.Delay(300);
        var before = Said();
        foreach (var look in new[] { "wizard-hat", "horned-helmet" })
        {
            var portrait = window.Portrait;
            window.Become("odin", look);
            if (look == "horned-helmet") Assert.NotSame(portrait, window.Portrait);
            await Task.Delay(200);
        }
        foreach (var (language, quit) in new[] { ("en", "Quit"), ("tr", "Çık") })
        {
            window.SpeakIn(language);
            window.Menu.Show(-9000, -9000);
            Assert.Equal(quit, window.Menu.Items[^1].Text);
            window.Menu.Close();
        }
        await LiveWindow.Click(window, 1);
        await LiveWindow.Until(() => Said() == before + 1, "talk");
        await Task.Delay(600);
        await LiveWindow.Click(window, 2);
        await LiveWindow.Until(() => log().Contains(" Run "), "run");
        await Task.Delay(600);
        await LiveWindow.Click(window, 3);
        await LiveWindow.Until(() => log().Contains(" Gone ") && !window.IsVisible, "gone", 35);
        await Task.Delay(2500); // longer than one Watch, which must not bring him back
        Assert.False(window.IsVisible);
        window.Call();
        Assert.True(window.IsVisible);
        await LiveWindow.Until(() => log().Contains(" Land "), "landing");
    });
}

public class ShareWindowTests
{
    delegate nint WndProc(nint h, uint m, nint w, nint l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WndClass { public uint Style; public WndProc Proc; public int A, B; public nint Instance, Icon, Cursor, Brush; public string? Menu; public string Name; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WndClass c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern bool DestroyWindow(nint h);
    static readonly WndProc Proc = DefWindowProcW;

    [Fact]
    public void Greets_the_viewers_when_zoom_starts_sharing() => LiveWindow.Run(async (window, log) =>
    {
        window.Become("odin"); // whoever the settings on this computer say
        window.SpeakIn("tr");
        // A stand-in for Zoom's floating toolbar: same class name, 1x1 and off screen.
        var cls = new WndClass { Proc = Proc, Name = "ZPFloatToolbarClass" };
        RegisterClassW(ref cls);
        var toolbar = CreateWindowExW(0x08000080, cls.Name, "", 0x90000000, -30000, -30000, 1, 1, 0, 0, 0, 0);
        Assert.NotEqual(0, toolbar);
        await LiveWindow.Until(() => log().Contains("sharing: True"), "share noticed");
        var share = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "characters", "odin", "lines", "tr.json")))
            .RootElement.GetProperty("share").EnumerateArray().Select(l => l.GetString()!).ToList();
        await LiveWindow.Until(() => share.Any(log().Contains), "share joke");
        DestroyWindow(toolbar);
        await LiveWindow.Until(() => log().Contains("sharing: False"), "share end noticed");
    });
}
