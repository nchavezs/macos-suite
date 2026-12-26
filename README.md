<div align="center">

<img src="docs/previews/icon.png" width="112" alt="Glasello icon">

# Glasello

A macOS look for Windows 10 and 11: menu bar, Dock, Launchpad, Genie animation and island notifications.

**[Download](https://github.com/nchavezs/macos-suite/releases/latest/download/Glasello-Instalar.exe)** · [What's new](https://github.com/nchavezs/macos-suite/releases/latest) · [Español](README.es.md)

![Desktop with the menu bar and the Dock](docs/previews/desktop.jpg)

</div>

## What it does

- **Menu bar.** The time, a calendar, Wi‑Fi, volume, a control center and your programs' tray icons.
- **Dock.** Grows under the pointer, shows window previews and can hide by itself.
- **Launchpad.** All your apps in a grid, with search and categories, instead of the Start menu.
- **Genie.** Windows come out of their icon and go back to it.
- **Notifications.** They come out at the top, in an island.

Each part can be turned on or off on its own. The look can be Liquid Glass, blur, semi-transparent or solid, in light or dark.

| | |
|---|---|
| ![Dock](docs/previews/dock.jpg) | ![Genie](docs/previews/genie.webp) |
| ![Launchpad](docs/previews/launchpad.jpg) | ![Control center](docs/previews/control-center.jpg) |
| ![Calendar](docs/previews/calendar.jpg) | ![Settings](docs/previews/settings.png) |

## Install

1. Download [Glasello-Instalar.exe](https://github.com/nchavezs/macos-suite/releases/latest/download/Glasello-Instalar.exe) and open it. It asks for administrator permission.
2. The installer isn't signed with a paid certificate, so Windows may say "Windows protected your PC": *More info → Run anyway*.
3. The settings are in the first menu of the bar and in Start.

You need 64-bit Windows 11, or Windows 10 1809 or later. ARM isn't supported. You don't need Windhawk; if you have it, both work together.

On Windows 10, Liquid Glass doesn't bend what is behind it, and it has been tested less than on Windows 11.

**Update:** *Settings → About → Check now*. It only looks when you ask, and only installs what carries this project's signature.
**Uninstall:** *Windows Settings → Apps → Glasello*. Windows goes back to its usual look.

Something wrong? [Open an issue](https://github.com/nchavezs/macos-suite/issues) with your Windows version and what you were doing.

## Build

`python programa/compilar.py`. You need Python 3, [Windhawk](https://windhawk.net) for its compiler, Visual Studio Build Tools with C++ and the .NET SDK.

| Folder | What's there |
|---|---|
| `mods/` | The menu bar, Dock, Launchpad, Genie and notifications, in C++ |
| `programa/ajustes/` | The settings window, in C# |
| `programa/instalador/` | The installer, in C# |
| `programa/servicio/`, `programa/motor/` | The service, and the changes to the Windhawk engine |

The project used to be called macOS Suite, and some files and folders keep that name so that updates work.

## Credits

Made by [nchavezs](https://github.com/nchavezs). If you like it, [buy me a coffee](https://buymeacoffee.com/nchavezs).

Free software, under [GPL-3.0](LICENSE). It uses the engine of [Windhawk](https://github.com/ramensoftware/windhawk), by Michael Maltsev, with other file names; the changes are in `programa/motor/compilar_motor.py`. The authors each part is based on are named at the top of `mods/macos-style-dock.wh.cpp`. Not a product of Windhawk, Microsoft or Apple.
