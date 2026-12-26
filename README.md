# Barfolk

Tiny pixel-art folk who live on your Windows taskbar. They sit in their corner, go for a stroll now and then, comment on what you are doing, fly a patrol along the top of your screen, and have opinions about being clicked.

Barfolk is built to be forgotten about: **about 0.5% of a single CPU core on average, and about 70 MB of memory.**

## Pick your character

Right-click the character or its tray icon and open **Character**. The change is instant, and your choice is remembered.

### Odin

The Allfather, one eye on you and none on his own work. Turns into a raven to fly. Comes with a horned helmet or a wizard's hat, under **Look** in the same menu.

![Odin sitting down, walking, running and turning into a raven, and his wizard hat look](docs/odin.gif)

### Baby dragon

Green, round and clumsy. Thinks about cookies, and takes the blame when your computer runs hot. Flies on its own wings.

![The baby dragon sitting down, walking, running, taking off and curling up to sleep](docs/baby-dragon.gif)

### Ninja

Takes himself very seriously and believes you cannot see him. Leaves in a cloud of smoke, as a bat.

![The ninja sitting down, walking, running, vanishing in smoke as a bat and falling asleep](docs/ninja.gif)

> The characters and the menu speak English or Turkish, whichever Windows is set to; change it under **Language**. The jokes live in one JSON file per character and language, so [rewriting them](#make-them-yours) needs no code.

## What they do

| You | They |
|---|---|
| Click once | Say something, often about the app you have open |
| Click twice | Run to the far corner of the screen |
| Click three times | Say their last words, fly off, and stay away until you click the tray icon |
| Rub the mouse over them | Enjoy it |
| Drag and drop them | Complain, fall, land, and rest there until the next stroll |
| Right-click | Menu: talk, fly, sleep, change character or look, mute, start with Windows, quit |
| Leave for five minutes | Fall asleep, and greet you when you return |

Left alone, a character rests in the bottom right corner for about four minutes, mostly sitting, then wanders about for one. It comments every 10 to 20 minutes and flies a patrol every 5 to 12. It hides while a game, film or presentation is full screen.

## Light on your system

Staying out of the way is a design goal, not an afterthought.

| | CPU, one core | CPU, whole machine | Memory (private) |
|---|---|---|---|
| Resting in the corner | 0.16% | 0.01% | 69 MB |
| Out for a stroll | about 1.3% | 0.1% | 73 MB |
| **Average over a full cycle** | **0.48%** | **0.04%** | **69 to 73 MB** |

Measured on the release build over one 5.75-minute cycle of resting and strolling, on a desktop CPU with 6 cores and 12 threads and a 1920x1080 screen. Odin was the one measured. Flights were not part of that cycle; they are short, but drawn at a smooth frame rate and so cost more while they last.

How it stays that low:

- **No browser engine.** Barfolk is a small native C#/WPF app, not Electron.
- **It only draws when something changes.** Sitting and sleeping, which is most of their day, take 2 updates a second and standing takes 8. Only running, flying and being dragged get a smooth frame rate.
- **Hidden means stopped.** When a character has flown off, or a full-screen app is open, animation stops completely.
- **Small windows.** A character is a sprite-sized window, not an invisible sheet over your whole desktop, so clicks beside it reach your apps as usual.

## Private

- Barfolk makes no network requests.
- To pick a joke, it looks at the name of the app in front and, for browsers, checks the window title against a short keyword list (`YouTube`, `GitHub`...). Neither is saved or sent.
- It does not record keys, take screenshots, or read page contents. It only asks Windows how long ago the last input was, so your character knows when to nap.
- The only file it writes is `%APPDATA%\Barfolk\settings.json`, which remembers your character, its look, the language and whether it is muted.

## Install

Paste this into **cmd**. It needs no administrator rights and no .NET:

```bat
mkdir "%LOCALAPPDATA%\Programs\Barfolk" 2>nul & curl -fL https://github.com/huseyinkoclar/barfolk/releases/latest/download/Barfolk-win-x64.zip -o "%TEMP%\Barfolk.zip" && tar -xf "%TEMP%\Barfolk.zip" -C "%LOCALAPPDATA%\Programs\Barfolk" && start "" "%LOCALAPPDATA%\Programs\Barfolk\Barfolk.exe" --start-with-windows
```

`--start-with-windows` brings your character back after a restart. Leave it out if you would rather not; the same switch is in the menu.

- **Update:** quit from the menu, then run the command again.
- **Uninstall:** untick **Start with Windows** in the menu, quit, and delete `%LOCALAPPDATA%\Programs\Barfolk`.

Works on 64-bit Windows 10 and 11. Windows may hide the tray icon behind the `^` arrow; drag it onto the taskbar to keep it in reach. The app is not code-signed, so SmartScreen may ask before the first start.

## Make them yours

Each character is a folder in `assets/characters` next to `Barfolk.exe`. Edit, restart, done. Add a folder and it shows up in the menu.

- **Name:** `character.json` holds the name, what the menu calls the flight, and the looks if there is more than one. `character.en.json` is the same in English.

- **Jokes:** `lines/tr.json`, grouped by category. Put the English ones in `lines/en.json`; without it he tells the Turkish ones. `{min}` becomes the number of minutes you have been in the same app.
- **Which app counts as what:** `assets/apps.json`.
- **Looks:** Odin has one folder per look in `sprites/`, listed in his `character.json` with the name shown in the menu; the first is the default. Copy a folder, redraw it, add a line, and it can be picked. Anything a look leaves out comes from `sprites/` itself, like the raven.
- **Animations:** each one is a strip of square frames named `<animation>_<east|west>.png`, or a folder of numbered PNGs. A missing direction is mirrored from the other. Speed and looping are in `sprites.json`.

If your art comes from [PixelLab](https://www.pixellab.ai), `tools/import_pixellab.py` turns its ZIP exports into these strips; the table at the top says which animation becomes what. The exports behind the current art are in `art/`.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bat
dotnet run --project src/Barfolk
dotnet test tests/Barfolk.Tests
dotnet publish src/Barfolk -c Release -o publish/Barfolk
```

`Pet.cs` holds all behaviour and knows nothing about windows, so most of it is tested without a screen. `PetWindow.cs` draws the character and handles the mouse. The `WindowTests` open the real window for about 20 seconds.

## Art

The sprites were made with [PixelLab](https://www.pixellab.ai).

## License

[MIT](LICENSE) for the code.
