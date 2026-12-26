<div align="center">

<img src="docs/previews/icon.png" width="112" alt="Icono de Glasello">

# Glasello

Aspecto de macOS para Windows 10 y 11: barra de menús, Dock, Launchpad, animación Genie y notificaciones en una isla.

**[Descargar](https://github.com/nchavezs/macos-suite/releases/latest/download/Glasello-Instalar.exe)** · [Novedades](https://github.com/nchavezs/macos-suite/releases/latest) · [English](README.md)

![Escritorio con la barra y el Dock](docs/previews/desktop.jpg)

</div>

## Qué hace

- **Barra superior.** La hora, un calendario, el Wi‑Fi, el volumen, un centro de control y los iconos de tus programas.
- **Dock.** Crece bajo el ratón, enseña vistas previas de las ventanas y puede ocultarse solo.
- **Launchpad.** Todas tus apps en una cuadrícula, con buscador y categorías, en lugar del menú Inicio.
- **Genie.** Las ventanas salen de su icono y vuelven a él.
- **Notificaciones.** Salen arriba, en una isla.

Cada parte se enciende o se apaga por separado. El aspecto puede ser Liquid Glass, blur, semitransparente o sólido, en claro u oscuro.

| | |
|---|---|
| ![Dock](docs/previews/dock.jpg) | ![Genie](docs/previews/genie.webp) |
| ![Launchpad](docs/previews/launchpad.jpg) | ![Centro de control](docs/previews/control-center.jpg) |
| ![Calendario](docs/previews/calendar.jpg) | ![Ajustes](docs/previews/settings.png) |

## Instalar

1. Descarga [Glasello-Instalar.exe](https://github.com/nchavezs/macos-suite/releases/latest/download/Glasello-Instalar.exe) y ábrelo. Pide permiso de administrador.
2. El instalador no lleva un certificado de pago, así que Windows puede decir «Windows protegió su PC»: *Más información → Ejecutar de todas formas*.
3. Los ajustes están en el primer menú de la barra y en Inicio.

Hace falta Windows 11 de 64 bits, o Windows 10 desde la 1809. No funciona en ARM. No necesitas Windhawk; si lo tienes, funcionan juntos.

En Windows 10, Liquid Glass no curva lo que tiene detrás, y está menos probado que en Windows 11.

**Actualizar:** *Ajustes → Acerca de → Buscar ahora*. Solo busca cuando se lo pides y solo instala lo que lleva la firma del proyecto.
**Desinstalar:** *Configuración de Windows → Aplicaciones → Glasello*. Windows vuelve a su aspecto de siempre.

¿Algo falla? [Cuéntalo aquí](https://github.com/nchavezs/macos-suite/issues) con tu versión de Windows y lo que estabas haciendo.

## Compilar

`python programa/compilar.py`. Hacen falta Python 3, [Windhawk](https://windhawk.net) por su compilador, Visual Studio Build Tools con C++ y el SDK de .NET.

| Carpeta | Qué hay |
|---|---|
| `mods/` | La barra, el Dock, Launchpad, Genie y las notificaciones, en C++ |
| `programa/ajustes/` | La ventana de ajustes, en C# |
| `programa/instalador/` | El instalador, en C# |
| `programa/servicio/`, `programa/motor/` | El servicio y los cambios al motor de Windhawk |

El proyecto se llamaba macOS Suite, y algunos archivos y carpetas conservan ese nombre para que funcionen las actualizaciones.

## Créditos

Creado por [nchavezs](https://github.com/nchavezs). Si te gusta, [invítame un café](https://buymeacoffee.com/nchavezs).

Programa libre, con licencia [GPL-3.0](LICENSE). Usa el motor de [Windhawk](https://github.com/ramensoftware/windhawk), de Michael Maltsev, con otros nombres de archivo; los cambios están en `programa/motor/compilar_motor.py`. Los autores en los que se basa cada parte están al principio de `mods/macos-style-dock.wh.cpp`. No es un producto de Windhawk, Microsoft ni Apple.
