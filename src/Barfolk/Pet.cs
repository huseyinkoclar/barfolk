namespace Barfolk;

public enum PetState { Idle, Walk, Run, Sit, Sleep, Rise, Surprised, Angry, Happy, Held, Fall, ToRaven, Fly, ToOdin, Gone }

/// <summary>Usable part of a monitor in physical pixels; Bottom is the top edge of the taskbar.</summary>
public readonly record struct Area(double Left, double Top, double Right, double Bottom);

/// <summary>
/// Odin's behaviour, with no UI in it. X/Y is the point between his feet in physical pixels.
/// The window calls Tick and the mouse methods, then draws Animation at X/Y.
/// </summary>
public sealed class Pet
{
    const double FlySpeed = 430, Gravity = 2600;
    const double TransformTime = 1.1, SitDownTime = 1.1, RiseTime = 0.8;
    const double RestTime = 240, StrollTime = 45; // four minutes in his corner, then about one out walking, way back included
    const double ClickGap = 0.4; // clicks closer together than this belong together

    readonly Random _rnd;
    double _stateLeft, _clock, _clickWait, _fallSpeed, _targetX, _nextFlight, _talkLeft, _shiftLeft = RestTime;
    int _clicks;
    bool _away, _leaving, _strolling, _takeOff; // _takeOff: about to fly, but finishing his sentence first
    string? _landingLine;
    PetState _risingFrom;
    (PetState State, double Seconds) _afterRise;
    double? _spot; // where you put him; he rests there instead of in his corner until his next stroll
    List<(double X, double Y)> _path = [];
    int _pathIndex;

    public Pet(IReadOnlyList<Area> areas, double size, Random? random = null)
    {
        _rnd = random ?? new Random();
        Areas = areas;
        Size = size;
        var home = areas[0];
        X = Corner;
        Y = home.Bottom;
        ScheduleFlight();
        Enter(PetState.Idle, 2);
    }

    /// <summary>Raised with a line category ("poke", "drop", ...) when something makes him speak.</summary>
    public event Action<string>? Speak;

    public IReadOnlyList<Area> Areas { get; private set; }
    public double Size { get; set; }
    public PetState State { get; private set; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public bool FacingRight { get; private set; }
    public double StateTime { get; private set; }
    public bool Descending { get; private set; }

    /// <summary>A raven, or about to be one: also while he is still getting up to take off.</summary>
    public bool Airborne => State is PetState.ToRaven or PetState.Fly or PetState.ToOdin or PetState.Gone
        || State == PetState.Rise && _afterRise.State == PetState.ToRaven;

    /// <summary>In raven shape or changing: moving too fast for anyone to read a bubble.</summary>
    public bool IsRaven => Airborne && State != PetState.Rise;

    /// <summary>He flew off, or is flying off, and only Return brings him back.</summary>
    public bool Left => _leaving;
    /// <summary>Waiting to see whether another click follows.</summary>
    public bool CountingClicks => _clicks > 0;
    /// <summary>His spot: bottom right of the main screen, next to the tray icons.</summary>
    double Corner => Areas[0].Right - Size * 0.75;
    bool Resting => State is PetState.Idle or PetState.Walk or PetState.Sit;

    public string Animation => State switch
    {
        PetState.Walk => "walk",
        PetState.Run => "run",
        PetState.Sit => "sit",
        PetState.Sleep => "sleep",
        PetState.Rise => _risingFrom == PetState.Sleep ? "sleep" : "sit", // backwards, see Progress
        PetState.Surprised => "surprised",
        PetState.Angry => "angry",
        PetState.Happy => "happy",
        PetState.Held or PetState.Fall => "held",
        PetState.ToRaven or PetState.ToOdin => "transform",
        PetState.Fly => Descending ? "glide" : "fly",
        _ => _talkLeft > 0 ? "talk" : "idle",
    };

    /// <summary>
    /// How far into the animation he is (0..1) in the states that play it exactly once, otherwise null.
    /// Getting up and turning back into Odin play it backwards.
    /// </summary>
    public double? Progress => State switch
    {
        PetState.ToRaven => Math.Min(1, StateTime / TransformTime),
        PetState.ToOdin => 1 - Math.Min(1, StateTime / TransformTime),
        PetState.Rise => 1 - Math.Min(1, StateTime / RiseTime),
        _ => null,
    };

    public void SetAreas(IReadOnlyList<Area> areas)
    {
        if (areas.Count == 0 || areas.SequenceEqual(Areas)) return;
        Areas = areas;
        if (State is PetState.Held or PetState.Fall || Airborne) return;
        // The taskbar or monitor under him moved: put him back on solid ground.
        var a = AreaAt(X);
        X = Math.Clamp(X, a.Left + Size / 2, a.Right - Size / 2);
        Y = a.Bottom;
        _spot = null;
        Enter(PetState.Idle, 2);
    }

    /// <summary>Stand still with a moving mouth while a bubble is up.</summary>
    public void Talk(double seconds)
    {
        _talkLeft = seconds;
        if (State == PetState.Walk) Enter(PetState.Idle, seconds + 0.5);
        else if (State == PetState.Rise && _afterRise.State is PetState.Idle or PetState.Walk) _afterRise = (PetState.Idle, seconds + 0.5);
        else if (State is PetState.Idle or PetState.Sit) _stateLeft = Math.Max(_stateLeft, seconds + 0.5);
    }

    /// <summary>The user left or returned to the computer.</summary>
    public void SetAway(bool away)
    {
        if (away == _away) return;
        _away = away;
        if (away && Resting) Enter(PetState.Sleep, double.MaxValue);
        if (!away && State == PetState.Sleep) { Enter(PetState.Idle, 4); Speak?.Invoke("welcome"); }
    }

    public void Nap()
    {
        if (Resting && !_takeOff) Enter(PetState.Sleep, 600);
    }

    /// <summary>One click makes him talk, two make him run to the far corner, three chase him off.</summary>
    public void Click()
    {
        if (State == PetState.Fly && _landingLine is not null) _landingLine = "raven"; // he answers once he has landed
        if (Airborne || _takeOff || State is PetState.Held or PetState.Fall) return;
        _clicks++;
        _clickWait = ClickGap;
        if (_clicks == 3) AnswerClicks(); // no need to wait for a fourth
    }

    void AnswerClicks()
    {
        var clicks = _clicks;
        _clicks = 0;
        if (clicks == 3)
        {
            // Last words first; Tick lets him go once the bubble is gone.
            ScheduleFlight();
            _leaving = _takeOff = true;
            Enter(PetState.Idle, double.MaxValue);
            Speak?.Invoke("flee");
        }
        else if (clicks == 2)
        {
            var a = AreaAt(X);
            FacingRight = X < (a.Left + a.Right) / 2;
            _targetX = FacingRight ? a.Right - Size / 2 : a.Left + Size / 2;
            Enter(PetState.Run, double.MaxValue);
            Speak?.Invoke("run");
        }
        else if (State == PetState.Sleep)
        {
            Enter(PetState.Angry, 2.5);
            Speak?.Invoke("wake");
        }
        else
        {
            Enter(PetState.Idle, 2);
            Speak?.Invoke("poke");
        }
    }

    /// <summary>The mouse was rubbed back and forth over him.</summary>
    public void Stroke()
    {
        if (_takeOff || !Resting && State != PetState.Surprised) return;
        Enter(PetState.Happy, 3);
        Speak?.Invoke("stroke");
    }

    public bool Grab()
    {
        if (Airborne) return false;
        _clicks = 0;
        _takeOff = _leaving = false;
        Enter(PetState.Held, double.MaxValue);
        return true;
    }

    public void DragTo(double x, double y)
    {
        if (State != PetState.Held) return;
        if (Math.Abs(x - X) > 2) FacingRight = x > X;
        (X, Y) = (x, y);
    }

    public void Drop()
    {
        if (State != PetState.Held) return;
        _fallSpeed = 0;
        Enter(PetState.Fall, double.MaxValue);
    }

    /// <summary>Turn into a raven, sweep the top of the screen, land somewhere and say a line. Without a line he quietly flies home.</summary>
    public bool StartFlight(string? landingLine = "report")
    {
        if (Airborne || _takeOff || State is PetState.Held or PetState.Fall) return false;
        _landingLine = landingLine;
        _leaving = false;
        ScheduleFlight();
        _takeOff = _talkLeft > 0;
        if (_takeOff) Enter(PetState.Idle, double.MaxValue);
        else Enter(PetState.ToRaven, TransformTime);
        return true;
    }

    /// <summary>Call him back after he flew off: he swoops in and lands near the tray icon.</summary>
    public void Return()
    {
        if (!_leaving) return;
        _leaving = false;
        _landingLine = "return";
        if (_takeOff || State is PetState.ToRaven or PetState.Rise) return; // not off the ground yet, so this becomes a normal flight
        var home = Areas[0];
        if (State == PetState.Gone) (X, Y) = (home.Left + (home.Right - home.Left) * 0.3, home.Top);
        var points = new List<(double X, double Y)> { (X, Y) };
        Sweep(points, home, 1);
        points.Add((home.Right - Size * 2.5, home.Bottom));
        TakePath(points);
    }

    public void Tick(double dt)
    {
        _clock += dt;
        _shiftLeft -= dt;
        StateTime += dt;
        _stateLeft -= dt;
        _talkLeft -= dt;
        if (_clicks > 0 && (_clickWait -= dt) <= 0) AnswerClicks();
        else if (_takeOff && _talkLeft <= 0) { _takeOff = false; Enter(PetState.ToRaven, TransformTime); }

        switch (State)
        {
            // An old man's pace. It goes with the Fps of walk: change one without the other and his feet slide.
            case PetState.Walk: Walk(Size * 0.32 * dt); break;
            case PetState.Run: Walk(Size * 6 * dt); break;
            case PetState.Fall: Fall(dt); break;
            case PetState.Fly: Fly(dt); break;
            case PetState.Held or PetState.Gone: break;
            case PetState.Rise:
                if (_stateLeft <= 0) Begin(_afterRise.State, _afterRise.Seconds);
                break;
            case PetState.ToRaven when _stateLeft <= 0:
                TakePath(PlanFlight());
                break;
            case PetState.ToOdin when _stateLeft <= 0:
                Enter(PetState.Idle, 3);
                if (_landingLine is { } line) Speak?.Invoke(line);
                _landingLine = null;
                break;
            default:
                if (_stateLeft <= 0) Decide();
                break;
        }
    }

    void Decide()
    {
        if (_away) { Enter(PetState.Sleep, double.MaxValue); return; }
        if (_clock >= _nextFlight && StartFlight()) return;

        if (_shiftLeft <= 0)
        {
            _strolling = !_strolling;
            _spot = null;
            _shiftLeft = _strolling ? StrollTime : RestTime;
        }
        var (left, right) = Ground();
        var home = _spot ?? Corner;
        if (_strolling)
        {
            if (_rnd.NextDouble() < 0.7) WalkTo(Math.Clamp(X + (_rnd.NextDouble() - 0.5) * 900, left, right));
            else Enter(PetState.Idle, 2 + _rnd.NextDouble() * 3);
        }
        else if (Math.Abs(X - home) > 1)
        {
            _shiftLeft = RestTime; // the four minutes count from when he is back
            if (home >= left && home <= right) WalkTo(home);
            else StartFlight(null); // his corner is on a screen he cannot walk to
        }
        else
        {
            FacingRight = X < (left + right) / 2; // towards the open side
            // Mostly sitting, which also costs less than anything else he does while awake.
            if (State == PetState.Sit) Enter(PetState.Idle, 8 + _rnd.NextDouble() * 12);
            else Enter(PetState.Sit, 50 + _rnd.NextDouble() * 40);
        }
    }

    void StayHere()
    {
        _spot = X;
        _strolling = false;
        _shiftLeft = RestTime;
    }

    void WalkTo(double x)
    {
        _targetX = x;
        FacingRight = x > X;
        Enter(PetState.Walk, double.MaxValue);
    }

    void Walk(double step)
    {
        if (Math.Abs(_targetX - X) <= step)
        {
            X = _targetX;
            if (State == PetState.Run) StayHere();
            Enter(PetState.Idle, 2 + _rnd.NextDouble() * 4);
        }
        else X += Math.Sign(_targetX - X) * step;
    }

    void Fall(double dt)
    {
        var a = AreaAt(X);
        _fallSpeed += Gravity * dt;
        Y += _fallSpeed * dt;
        if (Y < a.Bottom) return;
        Y = a.Bottom;
        X = Math.Clamp(X, a.Left + Size / 2, a.Right - Size / 2);
        StayHere();
        Enter(PetState.Surprised, 1.2);
        Speak?.Invoke("drop");
    }

    void Fly(double dt)
    {
        var left = FlySpeed * dt;
        while (_pathIndex < _path.Count)
        {
            var (tx, ty) = _path[_pathIndex];
            double dx = tx - X, dy = ty - Y, dist = Math.Sqrt(dx * dx + dy * dy);
            if (Math.Abs(dx) > 0.5) FacingRight = dx > 0;
            if (dist > 0.01) Descending = dy / dist > 0.25;
            if (dist > left) { X += dx / dist * left; Y += dy / dist * left; return; }
            (X, Y) = (tx, ty);
            left -= dist;
            _pathIndex++;
        }
        if (_leaving) Enter(PetState.Gone, double.MaxValue);
        else Enter(PetState.ToOdin, TransformTime);
    }

    /// <summary>Up to the top, a few sweeps across it, then down to the taskbar or off the screen.</summary>
    List<(double X, double Y)> PlanFlight()
    {
        var from = AreaAt(X);
        var home = _landingLine is null;
        var to = home ? Areas[0] : Areas[_rnd.Next(Areas.Count)];
        var points = new List<(double X, double Y)> { (X, Y) };

        if (_leaving)
        {
            Sweep(points, from, 1);
            points.Add((from.Left + (from.Right - from.Left) * (0.3 + 0.4 * _rnd.NextDouble()), from.Top)); // feet at the top edge: out of sight
            return points;
        }
        Sweep(points, from, 2 + _rnd.Next(2));
        if (to != from) Sweep(points, to, 1);
        points.Add((home ? Corner : to.Left + Size + _rnd.NextDouble() * (to.Right - to.Left - 2 * Size), to.Bottom));
        return points;
    }

    void Sweep(List<(double X, double Y)> points, Area a, int count)
    {
        var right = _rnd.Next(2) == 0;
        for (var i = 0; i < count; i++, right = !right)
        {
            var along = right ? 0.72 + _rnd.NextDouble() * 0.2 : 0.08 + _rnd.NextDouble() * 0.2;
            points.Add((a.Left + (a.Right - a.Left) * along,
                        a.Top + Size * 1.15 + _rnd.NextDouble() * (a.Bottom - a.Top) * 0.12));
        }
    }

    /// <summary>Start flying a smooth (Catmull-Rom) curve through the points, kept inside the screens.</summary>
    void TakePath(List<(double X, double Y)> points)
    {
        var offScreen = _leaving || Y < AreaAt(X).Top + Size; // only then may he cross the top edge
        var path = new List<(double X, double Y)>();
        for (var i = 0; i < points.Count - 1; i++)
        {
            var (p0, p1, p2, p3) = (points[Math.Max(i - 1, 0)], points[i], points[i + 1], points[Math.Min(i + 2, points.Count - 1)]);
            for (var s = 1; s <= 24; s++)
            {
                var t = s / 24.0;
                double Curve(double a, double b, double c, double d) =>
                    0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
                var x = Curve(p0.X, p1.X, p2.X, p3.X);
                var area = AreaAt(x);
                x = Math.Clamp(x, Areas.Min(a => a.Left) + Size / 2, Areas.Max(a => a.Right) - Size / 2);
                path.Add((x, Math.Clamp(Curve(p0.Y, p1.Y, p2.Y, p3.Y), area.Top + (offScreen ? 0 : Size), area.Bottom)));
            }
        }
        path[^1] = points[^1];
        _path = path;
        _pathIndex = 0;
        Enter(PetState.Fly, double.MaxValue);
    }

    /// <summary>How far he can walk: his monitor plus neighbours whose taskbar is at the same height.</summary>
    (double Left, double Right) Ground()
    {
        var here = AreaAt(X);
        double left = here.Left, right = here.Right;
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var a in Areas.Where(a => Math.Abs(a.Bottom - here.Bottom) < 1))
            {
                if (Math.Abs(a.Right - left) < 1) { left = a.Left; grew = true; }
                if (Math.Abs(a.Left - right) < 1) { right = a.Right; grew = true; }
            }
        }
        return (left + Size / 2, right - Size / 2);
    }

    Area AreaAt(double x) => Areas.MinBy(a => x < a.Left ? a.Left - x : x >= a.Right ? x - a.Right + 1 : 0);

    void ScheduleFlight() => _nextFlight = _clock + 300 + _rnd.NextDouble() * 420; // every 5-12 minutes

    /// <summary>Change what he does. From the ground he gets up first, unless he is picked up.</summary>
    void Enter(PetState state, double seconds)
    {
        var down = State is PetState.Sit or PetState.Sleep;
        if (state == PetState.Held || !down && State != PetState.Rise) Begin(state, seconds);
        else if (state is PetState.Sit or PetState.Sleep)
        {
            var seated = State == PetState.Sit && StateTime >= SitDownTime;
            Begin(state, seconds);
            if (seated) StateTime = SitDownTime * 0.75; // already down, so he only has to nod off
        }
        else
        {
            _afterRise = (state, seconds);
            if (!down) return; // already getting up
            _risingFrom = State;
            var height = 1 - Math.Min(1, StateTime / SitDownTime); // caught halfway down, he gets up from there
            Begin(PetState.Rise, RiseTime * (1 - height));
            StateTime = RiseTime * height;
        }
    }

    void Begin(PetState state, double seconds)
    {
        State = state;
        StateTime = 0;
        _stateLeft = seconds;
    }
}
