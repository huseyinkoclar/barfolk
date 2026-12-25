# Barfolk

Tiny pixel-art folk who live on your Windows taskbar. The first to move in is **Odin**; more characters are planned.

Odin sits in his corner, goes for a stroll now and then, comments on what you are doing, turns into a raven to patrol the top of your screen, and has opinions about being clicked.

![Odin sitting down, walking, running and turning into a raven, and his wizard hat look](docs/odin.gif)

Barfolk is built to be forgotten about: **about 0.5% of a single CPU core on average, and about 70 MB of memory.**

> Odin speaks Turkish for now, and so does the menu. His lines live in one JSON file, so [translating them](#make-him-yours) needs no code.

## What Odin does

| You | Odin |
|---|---|
| Click once | Says something, often about the app you have open |
| Click twice | Runs to the far corner of the screen |
| Click three times | Says his last words, turns into a raven, flies off, and stays away until you click his tray icon |
| Rub the mouse over him | Enjoys it, and denies it |
| Drag and drop him | Complains, falls, lands, and rests there until his next stroll |
| Right-click | Menu: talk, fly, sleep, change his look, mute, start with Windows, quit |
| Leave for five minutes | Falls asleep, and greets you when you return |
| Share your screen on Zoom | Addresses the audience |

Left alone, he rests in the bottom right corner for about four minutes, mostly sitting, then wanders about for one. He comments every 10 to 20 minutes and flies a raven patrol every 5 to 12. He comes in two looks, a horned helmet and a wizard's hat. In a meeting where you are not sharing he keeps quiet, and he hides while a game, film or presentation is full screen.

## Light on your system

Staying out of the way is a design goal, not an afterthought.

| | CPU, one core | CPU, whole machine | Memory (private) |
|---|---|---|---|
| Resting in his corner | 0.16% | 0.01% | 69 MB |
| Out for a stroll | about 1.3% | 0.1% | 73 MB |
| **Average over a full cycle** | **0.48%** | **0.04%** | **69 to 73 MB** |

Measured on the release build over one 5.75-minute cycle of resting and strolling, on a Ryzen 5 3600 (6 cores, 12 threads) with a 1920x1080 screen. Raven flights were not part of that cycle; they are short, but drawn at a smooth frame rate and so cost more while they last.

How it stays that low:

- **No browser engine.** Barfolk is a small native C#/WPF app, not Electron.
- **It only draws when something changes.** Sitting and sleeping, which is most of his day, take 2 updates a second and standing takes 8. Only running, flying and being dragged get a smooth frame rate.
- **Hidden means stopped.** When he has flown off, or a full-screen app is open, animation stops completely.
- **Small windows.** Odin is a sprite-sized window, not an invisible sheet over your whole desktop, so clicks beside him reach your apps as usual.

## Private

- Barfolk makes no network requests.
- To pick a joke, it looks at the name of the app in front and, for browsers, checks the window title against a short keyword list (`YouTube`, `GitHub`...). Neither is saved or sent.
- It does not record keys, take screenshots, or read page contents. It only asks Windows how long ago the last input was, so Odin knows when to nap.
- The only file it writes is `%APPDATA%\Barfolk\settings.json`, which remembers his look and whether he is muted.

## Install

Paste this into **cmd**. It needs no administrator rights and no .NET:

```bat
mkdir "%LOCALAPPDATA%\Programs\Barfolk" 2>nul & curl -fL https://github.com/huseyinkoclar/barfolk/releases/latest/download/Barfolk-win-x64.zip -o "%TEMP%\Barfolk.zip" && tar -xf "%TEMP%\Barfolk.zip" -C "%LOCALAPPDATA%\Programs\Barfolk" && start "" "%LOCALAPPDATA%\Programs\Barfolk\Barfolk.exe" --start-with-windows
```

`--start-with-windows` makes him come back after a restart. Leave it out if you would rather not; the same switch is in his menu.

- **Update:** quit from his menu, then run the command again.
- **Uninstall:** untick *Windows ile başlat* in his menu, quit, and delete `%LOCALAPPDATA%\Programs\Barfolk`.

Works on 64-bit Windows 10 and 11. Windows may hide the tray icon behind the `^` arrow; drag it onto the taskbar to keep it in reach. The app is not code-signed, so SmartScreen may ask before the first start.

## Make him yours

Everything about Odin is in `assets/characters/odin` next to `Barfolk.exe`. Edit, restart, done.

- **Jokes:** `lines/tr.json`, grouped by category. `{min}` becomes the number of minutes you have been in the same app.
- **Which app counts as what:** `assets/apps.json`.
- **Looks:** each folder in `sprites/` is one look, listed in `looks.json` with its name in the menu; the first is the default. Copy a folder, redraw it, add a line, and it can be picked. The raven is shared by all looks.
- **Animations:** each one is a strip of square frames named `<animation>_<east|west>.png`, or a folder of numbered PNGs. A missing direction is mirrored from the other. Speed and looping are in `sprites.json`.

If your art comes from [PixelLab](https://www.pixellab.ai), `tools/import_pixellab.py` turns its ZIP exports into these strips. The exports behind the current art are in `art/`.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bat
dotnet run --project src/Barfolk
dotnet test tests/Barfolk.Tests
dotnet publish src/Barfolk -c Release -o publish/Barfolk
```

`Pet.cs` holds all behaviour and knows nothing about windows, so most of it is tested without a screen. `PetWindow.cs` draws him and handles the mouse. The `WindowTests` open the real window for about 20 seconds.

## Known limits

- Zoom has no official way to tell that you are sharing. Barfolk looks for its floating toolbar, which has only been tested with a stand-in window so far, and a Zoom update could break it. Viewers see him only when you share the whole screen, not a single window.
- Windows only.

## Art

The sprites were made with [PixelLab](https://www.pixellab.ai).

## License

[MIT](LICENSE) for the code.
