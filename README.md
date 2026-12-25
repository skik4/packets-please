# Packets, Please

A simple Windows front end for getting past the blocking of YouTube and Discord, based on [zapret](https://github.com/bol-van/zapret2). It runs the ready-made [zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube) build by Flowseal, version 2.0 and newer: the program downloads it, starts it, finds a working strategy and keeps it up to date.

![The program window: a checkpoint booth with the bypass turned on](docs/window.png)

One file, `PacketsPlease.exe`, less than a megabyte. Windows 10 and 11, 64-bit. Nothing else to install. The interface is in Russian.

## How to use

1. Download `PacketsPlease.exe` from the [releases](https://github.com/skik4/packets-please/releases) page and run it. Windows will ask for administrator rights: the WinDivert driver cannot be loaded without them.
2. The program copies itself to `Program Files\PacketsPlease`, adds a Start menu shortcut and opens its window.
3. Press «Пропустить» (let through). The first time it downloads the core and searches for a strategy; after that the bypass turns on at once.

The file is not signed, so SmartScreen may warn about an unknown publisher.

| Button | What it does |
| --- | --- |
| Пропустить (let through) | Turns the bypass on. Searches for a strategy if none is known for this network yet |
| Отказать (refuse) | Turns the bypass off. During a check or a search it says «Прервать» (stop) and does the same |
| Подобрать стратегию (find a strategy) | Checks strategies one by one until the first that works |
| Попробовать другую (try another) | The check is happy, but the video stutters or Discord has no sound: takes the next strategy |
| Мои домены (my domains) | Your own sites that should be let through as well |
| Настройки (settings) | Autostart, auto-repair, closing to the tray, game filter, YouTube mode, updates, log, removal, a page about the program |

The close button hides the window to the tray and the bypass keeps working. Clear «Закрывать в трей» in the settings and the close button will turn the bypass off and exit the program instead. The tray menu always has an exit item.

## What the program does by itself

- Remembers which strategy worked in which network.
- Checks the sites after turning on, after a network change, after sleep and every 10 minutes. Like a browser, the check tries several servers and QUIC before it calls a site closed, and only three failures in a row count as broken.
- Searches for a new strategy if nothing opens any more. This can be turned off. It does not interfere during full-screen games.
- Offers to stop another bypass tool if one is already running.

## When the bypass is running

The bypass is a separate process, `winws2.exe`, and it runs only while the booth is open. Turning the bypass off, exiting the program or killing it ends that process. The WinDivert driver is unloaded too, unless another program is using it or it was loaded from another folder.

## What it cannot check

Discord voice and real video speed. That is what «Попробовать другую» is for.

## Where things are

```
C:\Program Files\PacketsPlease\
  PacketsPlease.exe
  core\2.0.0\          the Flowseal build, each version in its own folder
  data\settings.json   settings
  data\log.txt         log
```

Remove the program from its settings or from the Windows list of apps. The core, settings, shortcut and autostart go with it.

## Updates

The program asks GitHub a minute after it starts, then every three hours and after sleep. When something new is out, a telegram with an update button appears in the booth; nothing is installed without a click.

- **The core** comes from Flowseal's releases. If things get worse with a new one, the previous one comes back.
- **The program itself** comes from the releases of this repository. The file is checked against its size, GitHub's checksum and the version number. If the new version does not start, the previous one comes back.

### Releasing a new version

1. Raise `<Version>` in `src\PacketsPlease\PacketsPlease.csproj`.
2. Build: `.\build.cmd`.
3. Create a GitHub release tagged `v` plus the same version, for example `v0.2.0`, and attach `dist\PacketsPlease.exe`.

The tag must match the version inside the file and "pre-release" must be off, otherwise the program will not offer the release.

## Building and testing

You need the .NET SDK 8 or newer.

```powershell
.\build.cmd
```

The synthetic tests change nothing in the system:

```powershell
dotnet run --project tests\PacketsPlease.Tests -c Release
```

The real tests run in an administrator console. They download the core, start every strategy against fake blocking, make sure that the WinDivert driver is unloaded, install the program and remove it. The fake blocking sees only the connections of the test itself, so everything works with a VPN turned on:

```powershell
dotnet run --project tests\PacketsPlease.Tests -c Release -- real report=report.txt
```

A separate test with the real mouse moves the cursor by itself for a couple of seconds, so it runs only by name:

```powershell
dotnet run --project tests\PacketsPlease.Tests -c Release -- only=MouseTests
```

The pictures of the scene in `src\PacketsPlease\Scene\Art.*.cs` come from the prototype of the window. `SceneTests` compares them with it dot by dot.

## Credits

This is an independent hobby project. It is not affiliated with Flowseal or with the game Papers, Please and its author: the whole scene is inspired by the game, but everything is drawn from scratch.

The bypass itself is made by [zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube) and [zapret2](https://github.com/bol-van/zapret2), packet capture by [WinDivert](https://github.com/basil00/WinDivert). The font is Handjet. The licenses are in [THIRD-PARTY.txt](THIRD-PARTY.txt).

## License

The code of the program is under the [MIT](LICENSE) license. The font, WinDivert and the Flowseal build have their own licenses, listed in [THIRD-PARTY.txt](THIRD-PARTY.txt).
