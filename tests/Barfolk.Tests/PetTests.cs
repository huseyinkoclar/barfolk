using Barfolk;

public class PetTests
{
    static readonly Area Main = new(0, 0, 1920, 1032), Side = new(-1920, 0, 0, 1032);
    readonly List<string> _said = [];

    Pet Make(int seed = 1, params Area[] areas)
    {
        var pet = new Pet(areas.Length == 0 ? [Main] : areas, 128, new Random(seed));
        pet.Speak += _said.Add;
        return pet;
    }

    static void Run(Pet pet, double seconds, Action? each = null)
    {
        for (var t = 0.0; t < seconds; t += 0.016) { pet.Tick(0.016); each?.Invoke(); }
    }

    static void Click(Pet pet, int times)
    {
        for (var i = 0; i < times; i++) { pet.Click(); pet.Tick(0.016); pet.Tick(0.15); }
        Run(pet, 0.45);
    }

    [Fact]
    public void One_click_talks()
    {
        var pet = Make();
        Click(pet, 1);
        Assert.Equal(["poke"], _said);
        Assert.Equal(PetState.Idle, pet.State);
        Run(pet, 1);
        Click(pet, 1);
        Assert.Equal(["poke", "poke"], _said);
    }

    [Fact]
    public void Two_clicks_send_him_to_the_far_corner_and_back()
    {
        var pet = Make();
        Click(pet, 2);
        Assert.Equal(PetState.Run, pet.State);
        for (var t = 0.0; pet.State == PetState.Run; t += 0.016) { pet.Tick(0.016); Assert.True(t < 10); }
        Assert.Equal(64, pet.X);
        Click(pet, 2);
        for (var t = 0.0; pet.State == PetState.Run; t += 0.016) { pet.Tick(0.016); Assert.True(t < 10); }
        Assert.Equal(1920 - 64, pet.X);
        Assert.Equal(["run", "run"], _said);
    }

    [Fact]
    public void Chased_off_he_stays_away_until_called()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var pet = Make(seed, Main, Side);
            for (var i = 0; i < 3; i++) pet.Click();
            Run(pet, 30);
            Assert.Equal(PetState.Gone, pet.State);
            Assert.Equal(0, pet.Y); // feet at the top edge, so all of him is above the screen
            Run(pet, 3600);
            Assert.False(pet.StartFlight());
            Assert.Equal(PetState.Gone, pet.State);

            pet.Return();
            for (var t = 0.0; pet.Airborne; t += 0.016) { pet.Tick(0.016); Assert.True(t < 30, "never landed"); }
            Assert.Equal(1032, pet.Y);
            Assert.InRange(pet.X, 1920 - pet.Size * 3, 1920);
            Assert.Equal("return", _said[^1]);
        }
    }

    [Fact]
    public void Called_back_while_still_flying_off_he_turns_around()
    {
        var pet = Make();
        for (var i = 0; i < 3; i++) pet.Click();
        Run(pet, 1.5);
        Assert.Equal(PetState.Fly, pet.State);
        pet.Return();
        Run(pet, 30);
        Assert.False(pet.Airborne);
        Assert.Contains("return", _said);
    }

    [Fact]
    public void Flight_reaches_the_top_stays_on_screen_and_lands_on_the_taskbar()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var pet = Make(seed, Main, Side);
            var highest = double.MaxValue;
            Assert.True(pet.StartFlight());
            for (var t = 0.0; pet.Airborne; t += 0.016)
            {
                pet.Tick(0.016);
                highest = Math.Min(highest, pet.Y);
                Assert.InRange(pet.X, -1920, 1920);
                Assert.InRange(pet.Y, pet.Size, 1032);
                Assert.True(t < 60, "never landed");
            }
            Assert.True(highest < 300, $"only got up to y={highest}");
            Assert.Equal(1032, pet.Y);
            Assert.Equal("report", _said[^1]);
        }
    }

    [Fact]
    public void Dropped_in_mid_air_he_falls_to_the_taskbar()
    {
        var pet = Make();
        Assert.True(pet.Grab());
        pet.DragTo(500, 300);
        Assert.Equal((500, 300), (pet.X, pet.Y));
        pet.Drop();
        Run(pet, 1);
        Assert.Equal(1032, pet.Y);
        Assert.Equal(["drop"], _said);
    }

    [Fact]
    public void Petting_works_but_cannot_grab_or_pet_him_as_a_raven()
    {
        var pet = Make();
        pet.Stroke();
        Assert.Equal(PetState.Happy, pet.State);
        pet.StartFlight();
        Assert.False(pet.Grab());
        pet.Stroke();
        Assert.Equal(PetState.TakeOff, pet.State);
    }

    [Fact]
    public void Sleeps_while_you_are_away_and_greets_you_back()
    {
        var pet = Make();
        pet.SetAway(true);
        Run(pet, 1200);
        Assert.Equal(PetState.Sleep, pet.State);
        pet.SetAway(false);
        Assert.Equal(["welcome"], _said);
    }

    [Fact]
    public void Clicked_awake_while_away_he_goes_back_to_sleep()
    {
        var pet = Make();
        pet.SetAway(true);
        Click(pet, 1);
        Assert.Equal(["wake"], _said);
        Run(pet, 10);
        Assert.Equal(PetState.Sleep, pet.State);
    }

    [Fact]
    public void Left_alone_for_hours_he_stays_on_solid_ground()
    {
        var pet = Make(3, Main, Side);
        var seen = new HashSet<PetState>();
        Run(pet, 7200, () =>
        {
            seen.Add(pet.State);
            if (!pet.Airborne) Assert.Equal(1032, pet.Y);
        });
        Assert.Superset(new HashSet<PetState> { PetState.Idle, PetState.Walk, PetState.Sit, PetState.Fly }, seen);
    }

    [Fact]
    public void He_spends_about_four_minutes_out_of_five_in_the_right_corner()
    {
        var pet = Make(5, Main, Side);
        double corner = 0, sitting = 0, ground = 0;
        Run(pet, 36000, () =>
        {
            if (pet.Airborne) return;
            ground++;
            if (pet.X < 1920 - pet.Size) return;
            corner++;
            if (pet.State == PetState.Sit) sitting++;
        });
        Assert.InRange(corner / ground, 0.7, 0.88);
        Assert.InRange(sitting / corner, 0.7, 0.95);
    }

    /// <summary>Sit him down, by waiting for it.</summary>
    static void UntilSeated(Pet pet)
    {
        for (var t = 0.0; pet.State != PetState.Sit; t += 0.016) { pet.Tick(0.016); Assert.True(t < 60); }
        Run(pet, 2);
        Assert.Equal(PetState.Sit, pet.State);
    }

    [Fact]
    public void He_never_jumps_up_from_the_ground()
    {
        for (var seed = 0; seed < 5; seed++)
        {
            var pet = Make(seed);
            var last = pet.State;
            var rises = 0;
            Run(pet, 7200, () =>
            {
                if (last == PetState.Sit && pet.State != PetState.Sit) { Assert.Equal(PetState.Rise, pet.State); rises++; }
                last = pet.State;
            });
            Assert.True(rises > 20);
        }
    }

    [Theory]
    [InlineData(1, PetState.Idle, "poke")]
    [InlineData(2, PetState.Run, "run")]
    [InlineData(3, PetState.TakeOff, "flee")]
    public void Clicked_while_sitting_he_gets_up_first(int clicks, PetState then, string line)
    {
        var pet = Make();
        UntilSeated(pet);
        for (var i = 0; i < clicks; i++) pet.Click();
        Run(pet, 0.45);
        Assert.Equal(PetState.Rise, pet.State);
        Assert.Equal("sit", pet.Animation);
        Assert.Equal([line], _said);
        var progress = pet.Progress;
        pet.Tick(0.1);
        Assert.True(pet.Progress < progress, "must play backwards");
        if (clicks == 3) pet.Click(); // must not cancel the take-off
        while (pet.State == PetState.Rise) pet.Tick(0.016);
        Assert.Equal(then, pet.State);
        if (clicks < 3) return;
        Run(pet, 30);
        Assert.Equal(PetState.Gone, pet.State);
    }

    [Fact]
    public void Woken_up_he_gets_up_from_lying_and_from_halfway_down_he_turns_back()
    {
        var pet = Make();
        pet.SetAway(true);
        Run(pet, 5);
        pet.SetAway(false);
        Assert.Equal((PetState.Rise, "sleep"), (pet.State, pet.Animation));
        Run(pet, 0.9);
        Assert.Equal(PetState.Idle, pet.State);

        pet.Nap();
        Run(pet, 0.5);
        pet.SetAway(true);
        pet.SetAway(false);
        Assert.InRange(pet.Progress!.Value, 0.35, 0.55); // not from the very bottom
    }

    [Fact]
    public void He_finishes_his_last_words_before_he_becomes_a_raven()
    {
        var pet = Make();
        UntilSeated(pet);
        pet.Speak += _ => { Assert.False(pet.InFlight); pet.Talk(5); }; // what the window does
        for (var i = 0; i < 3; i++) pet.Click();
        pet.Click(); // impatience does not hurry or stop him
        Run(pet, 4.8, () => Assert.False(pet.InFlight));
        Assert.Equal((PetState.Idle, "talk"), (pet.State, pet.Animation));
        Assert.Equal(["flee"], _said);
        Run(pet, 0.3);
        Assert.Equal(PetState.TakeOff, pet.State);
        Run(pet, 30);
        Assert.Equal(PetState.Gone, pet.State);
        Assert.Equal(["flee"], _said);
        pet.Return();
        Run(pet, 30);
        Assert.Equal(["flee", "return"], _said);
    }

    [Fact]
    public void Clicked_as_a_raven_he_answers_after_landing()
    {
        var pet = Make();
        pet.Speak += _ => Assert.False(pet.InFlight);
        pet.StartFlight();
        Run(pet, 2);
        pet.Click();
        Assert.Empty(_said);
        while (pet.InFlight) pet.Tick(0.016);
        Assert.Equal(["midair"], _said);
    }

    [Fact]
    public void Put_somewhere_he_stays_there_until_his_next_stroll()
    {
        var pet = Make();
        pet.Grab();
        pet.DragTo(500, 300);
        pet.Drop();
        Run(pet, 200, () => { if (pet.Airborne) return; Assert.Equal(500, pet.X); });
        Run(pet, 400);
        Assert.NotEqual(500, pet.X);
    }

    [Fact]
    public void Unplugging_his_monitor_moves_him_to_the_remaining_one()
    {
        var pet = Make(1, Side, Main);
        Assert.True(pet.X < 0);
        pet.SetAreas([Main]);
        Assert.InRange(pet.X, 0, 1920);
    }
}

public class ContentTests
{
    static readonly string Assets = Path.Combine(AppContext.BaseDirectory, "assets");

    [Theory]
    [InlineData("Code", "main.cs", "code")]
    [InlineData("chrome", "Kedi videosu - YouTube - Google Chrome", "video")]
    [InlineData("chrome", "Haberler", "browser")]
    [InlineData("notepad", "YouTube fikirleri.txt", "random")]
    public void Recognises_what_is_in_front(string process, string title, string expected) =>
        Assert.Equal(expected, Activity.Load(Path.Combine(Assets, "apps.json")).Categorize(process, title));

    [Theory, MemberData(nameof(Characters))]
    public void Every_category_has_lines(string id)
    {
        var rules = System.Text.Json.JsonSerializer.Deserialize<AppRules>(File.ReadAllText(Path.Combine(Assets, "apps.json")))!;
        string[] own = ["hello", "welcome", "random", "report", "long", "share", "night", "poke", "run", "flee", "return", "wake", "stroke", "drop", "midair", "browser"];
        Assert.All(["tr", "en"], (string language) =>
        {
            var lines = Lines.Load(Character.All(Assets, language).Single(c => c.Id == id).Lines);
            Assert.All(own.Concat(rules.Sites.Keys).Concat(rules.Apps.Keys).Where(c => c != "meeting"), c => Assert.NotNull(lines.Pick(c)));
        });
    }

    public static TheoryData<string> Characters => [.. Character.All(Assets).Select(c => c.Id)];

    [Theory, MemberData(nameof(Characters))]
    public void Every_look_has_its_own_art_for_every_animation(string id)
    {
        var character = Character.All(Assets).Single(c => c.Id == id);
        string[] all = ["walk", "run", "talk", "sit", "sleep", "surprised", "angry", "happy", "held", "transform", "fly", "glide"];
        Assert.All(character.Looks?.Keys.ToArray() ?? [""], look =>
        {
            var sprites = new Sprites(character.Sprites, look);
            Assert.InRange(sprites.BodyHeight, 40, 80);
            var idle = sprites.Get("idle", true);
            Assert.All(all, name => Assert.NotSame(idle, sprites.Get(name, true))); // a missing one falls back to idle
        });
    }

    [Fact]
    public void An_unknown_look_falls_back_to_the_default()
    {
        var odin = Character.All(Assets)[0];
        Assert.Equal("odin", odin.Id);
        Assert.Equal("horned-helmet", odin.LookOr(null));
        Assert.Equal("horned-helmet", odin.LookOr("crown"));
        Assert.Equal("wizard-hat", odin.LookOr("wizard-hat"));
    }

    [Theory, MemberData(nameof(Characters))]
    public void Every_character_has_the_same_looks_in_both_languages(string id)
    {
        var turkish = Character.All(Assets).Single(c => c.Id == id);
        var english = Character.All(Assets, "en").Single(c => c.Id == id);
        Assert.NotEqual(turkish.Fly, english.Fly);
        Assert.Equal(turkish.Looks?.Keys, english.Looks?.Keys);
    }

    [Fact]
    public void A_language_nobody_wrote_falls_back_to_Turkish()
    {
        var odin = Character.All(Assets, "xx")[0];
        Assert.Equal("Kuzgun ol, uç", odin.Fly);
        Assert.EndsWith("tr.json", odin.Lines);
    }

    [Fact]
    public void Lines_do_not_repeat_until_all_are_used()
    {
        var lines = new Lines(new() { ["a"] = ["1", "2", "3"] });
        Assert.Equal(3, Enumerable.Range(0, 3).Select(_ => lines.Pick("a")).Distinct().Count());
    }
}
