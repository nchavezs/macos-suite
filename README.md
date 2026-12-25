# macOS Suite

A macOS look for Windows 11: menu bar, Dock, Launchpad, Genie animation and island notifications.
*Aspecto de macOS para Windows 11: barra de menús, Dock, Launchpad, animación Genie y notificaciones tipo isla.*

![Desktop](docs/previews/desktop.jpg)

## Install · Instalar

1. Download **[macOS-Suite-Instalar.exe](https://github.com/nchavezs/macos-suite/releases/latest/download/macOS-Suite-Instalar.exe)** and open it.
2. The installer isn't signed with a paid certificate, so Windows may show "Windows protected your PC": *More info → Run anyway*.
3. The settings are in the apple menu and in Start. To remove it: *Settings → Apps → macOS Suite*.

It needs Windows 11, or Windows 10 1809 or later (in testing), 64 bits (not ARM). You don't need Windhawk; if you have it, both work together.

*Descarga el instalador y ábrelo. Los ajustes están en el menú de la manzana y en Inicio. Funciona en Windows 11 y, en pruebas, en Windows 10 desde la 1809. No hace falta Windhawk, y si lo tienes, funcionan juntos.*

## Updates · Actualizaciones

It only looks for a new version when you ask: *Settings → About → Check now*. Updates only install if they carry this project's signature.
*Solo busca versiones nuevas cuando se lo pides: Ajustes → Acerca de → Buscar ahora. Solo se instalan las que llevan la firma del proyecto.*

| | |
|---|---|
| ![Dock](docs/previews/dock.jpg) | ![Genie](docs/previews/genie.webp) |
| ![Launchpad](docs/previews/launchpad.jpg) | ![Control Center](docs/previews/control-center.jpg) |
| ![Calendar](docs/previews/calendar.jpg) | ![Notification](docs/previews/notification.jpg) |

## Build · Compilar

`python programa/compilar.py` (Python 3, [Windhawk](https://windhawk.net) for its compiler, Visual Studio Build Tools with C++ and the .NET SDK).
The mods it carries are listed in `programa/mods.json`.

## Credits · Créditos

Free software, [GPL-3.0](LICENSE). It uses the engine of [Windhawk](https://github.com/ramensoftware/windhawk), by Michael Maltsev, renamed; the changes are in
`programa/motor/compilar_motor.py`. The authors each part is based on are named at the top of `mods/macos-style-dock.wh.cpp`.
Not a product of Windhawk, Microsoft or Apple.

If you like it: [Buy me a coffee ☕](https://buymeacoffee.com/nchavezs)
