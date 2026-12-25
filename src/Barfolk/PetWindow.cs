using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Barfolk;

/// <summary>Draws the pet, feeds it mouse input, and decides when he comments on what you are doing.</summary>
public sealed class PetWindow : Window
{
    const string Character = "odin"; // the only one so far: a folder in assets/characters
    static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(5), LongStay = TimeSpan.FromMinutes(45);

    readonly string _spriteFolder;
    readonly List<KeyValuePair<string, string>> _looks;
    Sprites _sprites = null!; // set by Wear
    string _look = "";
    readonly Lines _lines;
    readonly Activity _activity;
    readonly Settings _settings = Settings.Load();
    readonly Bubble _bubble = new();
    readonly Image _image = new() { Stretch = Stretch.Fill, Cursor = Cursors.Hand };
    readonly DispatcherTimer _frames = new(DispatcherPriority.Render);
    readonly DispatcherTimer _watch = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
    readonly Stopwatch _clock = Stopwatch.StartNew();
    readonly Random _rnd = new();
    readonly Pet _pet;
    readonly StreamWriter? _log;

    nint _hwnd;
    double _dpi = 1;
    int _scale = 1;
    double _canvas; // side of the square frame on screen, in physical pixels
    TimeSpan _lastTick, _bubbleUntil, _nextComment, _categorySince;
    string _category = "random";
    bool _longStayNoted, _sharing;
    PetState _loggedState = (PetState)(-1);

    // mouse
    Native.Point _press;
    bool _pressed, _dragging;
    double _grabX, _grabY, _lastMouseX;
    int _strokeDirection;
    readonly Queue<TimeSpan> _strokes = new();

    public PetWindow(string assets, StreamWriter? log)
    {
        _log = log;
        var character = Path.Combine(assets, "characters", Character);
        _spriteFolder = Path.Combine(character, "sprites");
        _looks = Sprites.Looks(_spriteFolder);
        Wear(_looks.Any(l => l.Key == _settings.Look) ? _settings.Look! : _looks[0].Key);
        _lines = Lines.Load(Path.Combine(character, "lines", "tr.json"));
        _activity = Activity.Load(Path.Combine(assets, "apps.json"));
        _pet = new Pet(Screens(), _sprites.BodyHeight * _scale);
        _pet.Speak += OnPetSpeaks;

        Title = "Barfolk";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Left = Top = -10000;
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.NearestNeighbor);
        Content = _image;

        SourceInitialized += (_, _) =>
        {
            Native.MakeOverlay(_hwnd = new WindowInteropHelper(this).Handle);
            ApplyDpi(VisualTreeHelper.GetDpi(this).DpiScaleX);
        };
        DpiChanged += (_, e) => ApplyDpi(e.NewDpi.DpiScaleX);
        Loaded += (_, _) => Start();
        FillMenu(); // an empty menu would never open
        Menu.Opening += (_, _) => FillMenu();
        _frames.Tick += (_, _) => Frame();
        _watch.Tick += (_, _) => Watch();
    }

    void Start()
    {
        ScheduleComment();
        _watch.Start();
        Resume();
        Say(_lines.Pick("hello"));
    }

    // ---- drawing ----

    public event Action? LookChanged;

    /// <summary>Him as he stands, for the tray icon.</summary>
    public BitmapSource Portrait => _sprites.Get("idle", false).Frames[0];

    public void Wear(string look)
    {
        _sprites = new Sprites(_spriteFolder, look);
        _look = look;
        if (_pet is null) return; // still starting
        ApplyDpi(_dpi);
        if (IsVisible) Frame();
        LookChanged?.Invoke();
    }

    void ApplyDpi(double dpi)
    {
        _dpi = dpi;
        _scale = Math.Max(1, (int)Math.Round(dpi)); // whole pixels only, so the pixel art stays crisp
        _pet.Size = _sprites.BodyHeight * _scale;
        _canvas = _sprites.FrameSize * _scale;
        Width = Height = _image.Width = _image.Height = _canvas / dpi;
    }

    void Resume()
    {
        _lastTick = _clock.Elapsed;
        Frame();
        _frames.Start();
    }

    void Frame()
    {
        var now = _clock.Elapsed;
        _pet.Tick(Math.Min(0.75, (now - _lastTick).TotalSeconds));
        _lastTick = now;
        if (_loggedState != _pet.State) Log($"{_loggedState = _pet.State} x={_pet.X:0} y={_pet.Y:0}");
        if (_pet.State == PetState.Gone) { Vanish(); return; }

        var strip = _sprites.Get(_pet.Animation, _pet.FacingRight);
        var frame = _pet.Progress is { } p
            ? Math.Min(strip.Frames.Length - 1, (int)(p * strip.Frames.Length))
            : strip.FrameAt(_pet.StateTime);
        if (_image.Source != strip.Frames[frame]) _image.Source = strip.Frames[frame];

        var padding = (_pet.IsRaven ? _sprites.Padding : strip.Padding) * _scale;
        Native.Move(_hwnd, _pet.X - _canvas / 2, _pet.Y - _canvas + padding);

        if (_bubble.IsVisible)
        {
            if (now >= _bubbleUntil || _pet.IsRaven) _bubble.Hide();
            else _bubble.Follow(_pet.X, _pet.Y - _pet.Size, _pet.Y, ScreenAt(_pet.X), _dpi);
        }

        // Standing still needs only a few updates a second; only fast movement gets a smooth rate.
        _frames.Interval = TimeSpan.FromMilliseconds(_pet.State switch
        {
            PetState.Fly or PetState.Run or PetState.Fall or PetState.Held => 16,
            PetState.Walk => 40,
            _ when _pet.CountingClicks => 50,
            PetState.ToRaven or PetState.ToOdin or PetState.Rise => 50,
            PetState.Sleep or PetState.Sit => _pet.StateTime < 1.6 ? 50 : 500, // sitting down, then not moving
            _ => 125,
        });
    }

    /// <summary>Nothing is drawn or animated while he is off the screen.</summary>
    void Vanish()
    {
        _frames.Stop();
        _bubble.Hide();
        Hide();
    }

    /// <summary>Tray icon clicked: bring him back, or let him say something if he is already here.</summary>
    public void Call()
    {
        if (!_pet.Left) { Comment(); return; }
        _pet.Return();
        if (IsVisible) return;
        Show();
        Resume();
    }

    // ---- talking ----

    void Say(string? text)
    {
        if (text is null || !IsVisible || _pet.IsRaven) return;
        Log("say: " + text);
        var seconds = 2.5 + text.Length * 0.06;
        _bubbleUntil = _clock.Elapsed + TimeSpan.FromSeconds(seconds);
        _pet.Talk(seconds);
        _bubble.Say(text);
        Native.KeepOnTop(_hwnd);
    }

    void OnPetSpeaks(string category)
    {
        // Reactions to your own clicks still show when muted; everything he starts himself does not.
        var unprompted = category is "report" or "long" or "welcome";
        if (unprompted && (_settings.Muted || _category == "meeting")) return;
        // A click or a landing is as good a moment as any to comment on what you are doing.
        if (category is "report" or "poke" && _rnd.Next(2) == 0) category = _category;
        Say((_lines.Pick(category) ?? _lines.Pick("random"))?.Replace("{min}", ((int)(_clock.Elapsed - _categorySince).TotalMinutes).ToString()));
    }

    void Comment()
    {
        var hour = DateTime.Now.Hour;
        var category = _rnd.Next(100) switch
        {
            _ when _sharing => "share",
            < 25 => "random",
            < 45 when hour < 5 => "night",
            _ => _category,
        };
        Say(_lines.Pick(category));
    }

    void ScheduleComment() => _nextComment = _clock.Elapsed + TimeSpan.FromMinutes(10 + _rnd.NextDouble() * 10);

    /// <summary>Every two seconds: what is in front, is the user here, is something full screen?</summary>
    void Watch()
    {
        var sharing = Native.SharingOnZoom();
        // Zoom's own overlay counts as full screen while sharing, so then look at the window in front instead.
        if (Native.FullScreenActive() && (!sharing || Forms.Screen.AllScreens.Any(s => Native.ForegroundFills(s.Bounds))))
        {
            if (!IsVisible) return;
            Log("hidden: full screen");
            Vanish();
            return;
        }
        if (_pet.State == PetState.Gone) return;
        if (!IsVisible) { Log("back"); Show(); Resume(); }

        Native.KeepOnTop(_hwnd);
        _pet.SetAreas(Screens());

        if (sharing != _sharing)
        {
            _sharing = sharing;
            _categorySince = _clock.Elapsed;
            Log("sharing: " + sharing);
            // Others can see him now: greet them, and stop commenting on which app is open.
            if (sharing) { _category = "share"; _nextComment = _clock.Elapsed + TimeSpan.FromSeconds(6); }
        }

        // Presenting often means talking for minutes without touching the mouse, so that is not being away.
        var away = !sharing && Native.IdleTime() > AwayAfter;
        _pet.SetAway(away);
        if (away) { ScheduleComment(); return; }

        var (process, title) = Native.Foreground();
        if (!sharing && process != "" && process != "Barfolk")
        {
            var category = _activity.Categorize(process, title);
            if (category != _category)
            {
                _category = category;
                _categorySince = _clock.Elapsed;
                _longStayNoted = false;
                Log("category: " + category);
            }
        }

        if (!sharing && !_longStayNoted && _clock.Elapsed - _categorySince > LongStay)
            _longStayNoted = _pet.StartFlight("long");

        if (_clock.Elapsed < _nextComment) return;
        ScheduleComment();
        if (!_settings.Muted && _category != "meeting" && !_pet.Airborne && _pet.State != PetState.Sleep) Comment();
    }

    // ---- mouse ----

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Native.GetCursorPos(out _press);
        (_grabX, _grabY) = (_pet.X - _press.X, _pet.Y - _press.Y);
        _pressed = CaptureMouse();
        _dragging = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Native.GetCursorPos(out var p);
        if (!_pressed) { TrackStroke(p.X); return; }
        if (!_dragging && Math.Abs(p.X - _press.X) + Math.Abs(p.Y - _press.Y) > 8)
        {
            _dragging = _pet.Grab();
            if (_dragging) _bubble.Hide();
        }
        if (_dragging) { _pet.DragTo(p.X + _grabX, p.Y + _grabY); Frame(); }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!_pressed) return;
        var dragged = _dragging;
        _pressed = false; // before releasing, so OnLostMouseCapture doesn't also drop him
        ReleaseMouseCapture();
        if (dragged) _pet.Drop(); else _pet.Click();
        Frame();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (!_pressed) return;
        _pressed = false;
        _pet.Drop();
        Frame();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        Native.SetForegroundWindow(_hwnd); // otherwise the menu would not close when you click elsewhere
        Menu.Show(Forms.Cursor.Position);
    }

    /// <summary>Rubbing left and right over him four times within 1.5 seconds counts as petting.</summary>
    void TrackStroke(double x)
    {
        var delta = x - _lastMouseX;
        if (Math.Abs(delta) < 3) return;
        _lastMouseX = x;
        if (Math.Sign(delta) == _strokeDirection) return;
        _strokeDirection = Math.Sign(delta);
        _strokes.Enqueue(_clock.Elapsed);
        while (_strokes.Peek() < _clock.Elapsed - TimeSpan.FromSeconds(1.5)) _strokes.Dequeue();
        if (_strokes.Count < 4) return;
        _strokes.Clear();
        _pet.Stroke();
        Frame();
    }

    /// <summary>Shared by the right click on Odin and the tray icon; rebuilt each time it opens.</summary>
    public Forms.ContextMenuStrip Menu { get; } = new();

    void FillMenu()
    {
        var menu = Menu;
        menu.Items.Clear();
        void Add(string text, Action action, bool check = false) =>
            menu.Items.Add(new Forms.ToolStripMenuItem(text, null, (_, _) => action()) { Checked = check });

        if (_pet.Left) Add("Geri çağır", Call);
        else
        {
            Add("Bir şey söyle", Comment);
            Add("Kuzgun ol, uç", () => { _pet.StartFlight(); Frame(); });
            Add("Uyu", () => { _pet.Nap(); Frame(); });
        }
        menu.Items.Add(new Forms.ToolStripSeparator());
        if (_looks.Count > 1)
        {
            var looks = new Forms.ToolStripMenuItem("Görünüm");
            foreach (var (look, name) in _looks)
                looks.DropDownItems.Add(new Forms.ToolStripMenuItem(name, null, (_, _) =>
                {
                    Wear(look);
                    _settings.Look = look;
                    _settings.Save();
                }) { Checked = look == _look });
            menu.Items.Add(looks);
        }
        Add("Sus", () => { _settings.Muted = !_settings.Muted; _settings.Save(); }, _settings.Muted);
        Add("Windows ile başlat", () => Settings.StartsWithWindows = !Settings.StartsWithWindows, Settings.StartsWithWindows);
        menu.Items.Add(new Forms.ToolStripSeparator());
        Add("Çık", () => Application.Current.Shutdown());
    }

    // ---- screens ----

    static List<Area> Screens() => Forms.Screen.AllScreens.OrderByDescending(s => s.Primary)
        .Select(s => new Area(s.WorkingArea.Left, s.WorkingArea.Top, s.WorkingArea.Right, s.WorkingArea.Bottom)).ToList();

    Area ScreenAt(double x) => _pet.Areas.FirstOrDefault(a => x >= a.Left && x < a.Right, _pet.Areas[0]);

    void Log(string text) => _log?.WriteLine($"{_clock.Elapsed.TotalSeconds,7:0.00} {text}");
}
