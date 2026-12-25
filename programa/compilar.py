"""Arma macOS Suite como programa propio: programa/salida/macOS-Suite-Instalar.exe

  python programa/compilar.py            todo (el motor, solo la primera vez)
  python programa/compilar.py instalador solo la ventana del instalador, con lo ya compilado
  python programa/compilar.py ajustes    solo la ventana de ajustes, para probarla con --prueba
  python programa/compilar.py mods       solo los mods

Necesita el compilador de Windhawk, Visual Studio Build Tools (C++) y el SDK de .NET.
Los mods que lleva están en mods.json.
"""
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

aqui = Path(__file__).resolve().parent
VERSION = (aqui / "version.txt").read_text().strip()
raiz = aqui.parent
salida = aqui / "salida"
sys.path.insert(0, str(raiz / "herramientas"))
from ajustes_en import EN  # noqa: E402

# Lo que hace falta de Python va en un entorno aparte.
entorno = salida / ".venv"
python = entorno / "Scripts" / "python.exe"
if Path(sys.executable).resolve() != python.resolve():
    if not python.exists():
        subprocess.run([sys.executable, "-m", "venv", str(entorno)], check=True)
        subprocess.run([str(python), "-m", "pip", "-q", "--disable-pip-version-check", "install", "pyyaml", "pillow"], check=True)
    sys.exit(subprocess.run([str(python), __file__, *sys.argv[1:]]).returncode)
import yaml  # noqa: E402
from PIL import Image, ImageChops, ImageDraw, ImageFilter  # noqa: E402

windhawk = Path(os.environ["ProgramFiles"]) / "Windhawk"
MODS = json.loads((aqui / "mods.json").read_text(encoding="utf-8"))


def correr(orden, **k):
    r = subprocess.run(orden, capture_output=True, text=True, encoding="utf-8", errors="replace", **k)
    if r.returncode:
        texto = r.stdout + r.stderr
        lineas = list(dict.fromkeys(l for l in texto.splitlines() if "error" in l.lower())) or texto.splitlines()[-20:]
        sys.exit("NO compila:\n" + "\n".join(lineas[:25]))
    return r.stdout


def cabecera(codigo, dato):
    return [m.strip() for m in re.findall(rf"(?m)^// @{dato}[ \t]+(.+?)[ \t]*$", codigo)]


def icono():
    n = 1024
    fondo = Image.new("RGB", (n, n))
    d = ImageDraw.Draw(fondo)
    for y in range(n):
        t = y / n
        d.line([(0, y), (n, y)], fill=(int(94 - 84 * t), int(160 - 58 * t), int(255 - 25 * t)))
    capa = Image.new("RGBA", (n, n))
    d = ImageDraw.Draw(capa)
    d.rounded_rectangle([170, 190, 854, 250], 30, fill=(255, 255, 255, 150))       # la barra
    d.rounded_rectangle([362, 300, 662, 392], 46, fill=(20, 22, 30, 235))           # la isla
    d.rounded_rectangle([170, 640, 854, 840], 66, fill=(255, 255, 255, 110))        # el Dock
    for i, c in enumerate([(255, 95, 87), (254, 188, 46), (40, 200, 64), (255, 255, 255)]):
        x = 214 + i * 156
        d.rounded_rectangle([x, 678, x + 124, 802], 34, fill=c + (255,))
    fondo = Image.alpha_composite(fondo.convert("RGBA"), capa)
    forma = Image.new("L", (n, n))
    ImageDraw.Draw(forma).rounded_rectangle([60, 60, n - 60, n - 60], 205, fill=255)
    fondo.putalpha(forma)
    sombra = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    sombra.putalpha(ImageChops.offset(forma, 0, 14).filter(ImageFilter.GaussianBlur(20)).point(lambda v: v * 70 // 255))
    todo = Image.alpha_composite(sombra, fondo)
    todo.resize((256, 256), Image.LANCZOS).save(salida / "icono.png")
    todo.save(salida / "icono.ico", sizes=[(s, s) for s in (16, 20, 24, 32, 40, 48, 64, 128, 256)])


def esquema(codigo, mod):
    """Los ajustes, tal como los declara el mod, con su inglés de ajustes_en.py."""
    bloque = codigo.split("// ==WindhawkModSettings==\n/*\n")[1].split("*/")[0]
    ingles = lambda t: EN.get(t, t)
    secciones = []
    grupos = yaml.safe_load(bloque)
    sueltos = [g for g in grupos if not isinstance(g[next(k for k in g if k[0] != "$")], list)]
    if sueltos:  # un mod sin secciones: todo en una
        s = mod["seccion"]
        ajustes = []
        for a in sueltos:
            k = next(x for x in a if x[0] != "$")
            v = a[k]
            es = lambda x: str(a.get(x + ":es-ES") or a.get(x) or "")
            ajustes.append({"clave": k, "tipo": "si" if isinstance(v, bool) else "numero" if isinstance(v, int) else "texto", "defecto": v,
                            "nombreEs": es("$name"), "nombreEn": str(a.get("$name", k)), "ayudaEs": es("$description"), "ayudaEn": str(a.get("$description", "")),
                            "opciones": [{"valor": str(x), "es": str(t), "en": str(t)} for o in a.get("$options", []) for x, t in o.items()]})
        secciones.append({"clave": mod["id"], "es": s["es"], "en": s["en"], "ajustes": ajustes})
    for grupo in [g for g in grupos if g not in sueltos]:
        clave = next(k for k in grupo if k[0] != "$")
        ajustes = []
        for a in grupo[clave]:
            k = next(x for x in a if x[0] != "$")
            v = a[k]
            tipo = "si" if isinstance(v, bool) else "numero" if isinstance(v, int) else "lista" if isinstance(v, list) else "texto"
            nombre, ayuda = str(a.get("$name", k)), str(a.get("$description", ""))
            sin_numero = lambda t: re.sub(r"\s*(Opciones en las? secci(ón|ones)|Options in sections?) [\d ato]+\.", "", t)
            opciones = [{"valor": str(x), "es": str(t), "en": ingles(str(t))} for o in a.get("$options", []) for x, t in o.items()]
            if (clave, k) == ("minimize", "web_apps"):
                v = ""  # propio de este equipo
            ajustes.append({"clave": f"{clave}.{k}", "tipo": tipo, "defecto": "\n".join(map(str, v)).strip() if tipo == "lista" else v,
                            "nombreEs": nombre, "nombreEn": ingles(nombre), "ayudaEs": sin_numero(ayuda), "ayudaEn": sin_numero(ingles(ayuda)) if ayuda else "",
                            "opciones": opciones})
        titulo = grupo["$name"]
        secciones.append({"clave": clave, "es": titulo, "en": ingles(titulo), "ajustes": ajustes})
    if i := mod.get("interruptor"):  # el servicio lo pone o lo quita (ver Enabled en servicio.cpp)
        secciones[0]["ajustes"].insert(0, {"clave": "suite.enabled", "tipo": "si", "defecto": i["defecto"], "nombreEs": i["es"], "nombreEn": i["en"],
                                           "ayudaEs": i["ayudaEs"], "ayudaEn": i["ayudaEn"], "opciones": []})
    return {"id": mod["id"], "es": mod["nombre"]["es"], "en": mod["nombre"]["en"], "secciones": secciones}


def compilar_mod(mod, codigo, motor):
    clang = windhawk / "Compiler/bin/clang++.exe"
    incluir = next(p for p in sorted((windhawk / "Compiler").rglob("windhawk_api.h")))
    opciones = " ".join(cabecera(codigo, "compilerOptions")).split()
    marca = hashlib.sha256(codigo.encode()).hexdigest()[:8]
    nombre = f"{mod['id']}_{VERSION}_{marca}.dll"
    procesos, listos = [], []
    # Dos veces: para el motor propio y para el de Windhawk, que es el que se usa si está abierto.
    arquitecturas = cabecera(codigo, "architecture") or ["x86", "x86-64"]
    for bits, destino, sitio, enlace in [(b, d, s, e) for b, d, a in (("64", "x86_64-w64-mingw32", "x86-64"), ("32", "i686-w64-mingw32", "x86")) if a in arquitecturas
                                         for s, e in (("Mods", motor / b / "macsuite-engine.lib"),
                                                      ("ConWindhawk", windhawk / "Engine/2.0.0" / b / "windhawk.lib"))]:
        carpeta = salida / "paquete/Engine" / sitio / bits
        guardado = salida / "compilados" / sitio / bits / nombre  # si el código no cambió, no se compila otra vez
        for c in (carpeta, guardado.parent):
            c.mkdir(parents=True, exist_ok=True)
        listos.append((guardado, carpeta))
        orden = [str(clang), "-std=c++23", "-O2", "-shared", "-DUNICODE", "-D_UNICODE", "-DWINVER=0x0A00", "-D_WIN32_WINNT=0x0A00",
                 "-D_WIN32_IE=0x0A00", "-DNTDDI_VERSION=0x0A000008", "-D__USE_MINGW_ANSI_STDIO=0", "-DWH_MOD", "-DMACSUITE_APP", f"-ffile-prefix-map={raiz}=.",
                 f'-DWH_MOD_ID=L"{mod["id"]}"', f'-DWH_MOD_VERSION=L"{VERSION}"', str(enlace),
                 "-x", "c++", str(raiz / mod["archivo"]), "-x", "none", "-include", str(incluir), "-target", destino, "-Wl,-s",
                 "-Wl,--export-all-symbols", "-o", str(guardado.with_suffix(".parte")), *opciones]
        if not guardado.exists():
            procesos.append((bits, guardado, subprocess.Popen(orden, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")))
        for f in ("libc++.whl", "libunwind.whl"):
            shutil.copy2(windhawk / "ModsRuntime" / bits / f, carpeta)
    for bits, guardado, p in procesos:
        texto = p.communicate()[0]
        if p.returncode:
            sys.exit(f"{mod['id']} ({bits} bits) NO compila:\n" + "\n".join(l for l in texto.splitlines() if "error" in l)[:3000])
        for viejo in guardado.parent.glob(f"{mod['id']}_*.dll"):
            viejo.unlink()
        guardado.with_suffix(".parte").replace(guardado)
    for guardado, carpeta in listos:
        shutil.copy2(guardado, carpeta)
    return nombre


def servicio(destino):
    vswhere = Path(os.environ["ProgramFiles(x86)"]) / "Microsoft Visual Studio/Installer/vswhere.exe"
    vs = subprocess.run([str(vswhere), "-latest", "-products", "*", "-property", "installationPath"], capture_output=True, text=True).stdout.strip()
    obra = salida / "obra"
    obra.mkdir(exist_ok=True)
    guion = obra / "servicio.cmd"
    guion.write_text(f'@echo off\r\nchcp 65001 >nul\r\ncall "{vs}\\VC\\Auxiliary\\Build\\vcvars64.bat" >nul || exit /b 1\r\n'
                     f'cl /nologo /utf-8 /std:c++20 /EHsc /O1 /MT /W3 "{aqui}\\servicio\\servicio.cpp" /Fo"{obra}\\\\" /Fe"{destino}" '
                     '/link /SUBSYSTEM:WINDOWS /DYNAMICBASE /NXCOMPAT /guard:cf advapi32.lib user32.lib\r\n', encoding="utf-8")
    correr(["cmd", "/d", "/c", str(guion)], cwd=obra)


def dotnet(proyecto, destino):
    correr(["dotnet", "build", str(proyecto), "-c", "Release", "-nologo", "-v", "q", "-o", str(destino), f"-p:Version={VERSION}"])


def instalador():
    dotnet(aqui / "instalador/Instalador.csproj", salida / "instalador")
    final = salida / "macOS-Suite-Instalar.exe"
    shutil.copy2(salida / "instalador/macOS-Suite-Instalar.exe", final)
    print(f"Instalador: {final} ({final.stat().st_size / 1e6:.1f} MB)")


salida.mkdir(exist_ok=True)
if sys.argv[1:] == ["instalador"]:
    sys.exit(instalador())
if sys.argv[1:] != ["mods"]:
    icono()
codigos = {m["id"]: (raiz / m["archivo"]).read_text(encoding="utf-8").replace("\r\n", "\n") for m in MODS}
(salida / "esquema.json").write_text(json.dumps([esquema(codigos[m["id"]], m) for m in MODS], ensure_ascii=False, indent=1), encoding="utf-8")
if sys.argv[1:] == ["mods"]:
    sys.exit([print(m["id"], compilar_mod(m, codigos[m["id"]], salida / "motor")) for m in MODS] and 0)
dotnet(aqui / "ajustes/Ajustes.csproj", salida / "ajustes")
print("Ventana de ajustes: lista")
if sys.argv[1:] == ["ajustes"]:
    sys.exit()

motor = salida / "motor"
if not (motor / "32/macsuite-engine.lib").exists():
    subprocess.run([sys.executable, str(aqui / "motor/compilar_motor.py")], check=True)
paquete = salida / "paquete"
shutil.rmtree(paquete, ignore_errors=True)
app = paquete / "App"
(app / "Motor/2.0.0").mkdir(parents=True)
(app / "Codigo").mkdir()
lista = []
for m in MODS:
    codigo = codigos[m["id"]]
    dll = compilar_mod(m, codigo, motor)
    arquitecturas = cabecera(codigo, "architecture") or ["x86", "x86-64"]
    lista.append({"id": m["id"], "dll": dll, "version": VERSION, "include": "|".join(cabecera(codigo, "include")),
                  "exclude": "|".join(e for e in cabecera(codigo, "exclude") if e != "codebase-memory-mcp.exe"),
                  "includeCustom": "|".join(m["incluir_tambien"]), "architecture": "|".join(arquitecturas), "enWindhawk": m["en_windhawk"]})
    (app / "Codigo" / Path(m["archivo"]).name).write_text(codigo, encoding="utf-8")
    print(f"{m['id']}: compilado")
(app / "Motor/2.0.0/engine.ini").write_text("[Storage]\r\nPortable=0\r\nAppDataPath=%ProgramData%\\macOS Suite\\Engine\r\n"
                                            "RegistryKey=HKLM\\SOFTWARE\\macOS Suite\\Engine\r\n", encoding="utf-16", newline="")
for bits in ("64", "32"):
    carpeta = app / "Motor/2.0.0" / bits
    carpeta.mkdir()
    shutil.copy2(motor / bits / "macsuite-engine.dll", carpeta)
    for f in ("msdia140_windhawk.dll", "symsrv_windhawk.dll", "symsrv.yes"):
        shutil.copy2(windhawk / "Engine/2.0.0" / bits / f, carpeta)
servicio(app / "macsuite-servicio.exe")
print("Servicio: listo")
shutil.copy2(salida / "ajustes/macOS Suite.exe", app)
shutil.copy2(motor / "LICENCIA-Windhawk-GPL3.txt", app / "LICENCIA.txt")
(app / "LEEME.txt").write_text(
    f"macOS Suite {VERSION}\n\nPrograma libre, con licencia GPL-3.0 (LICENCIA.txt). El código de los mods está en Codigo.\n"
    "Usa el motor de Windhawk 2.0.0-beta.1, de Michael Maltsev (https://github.com/ramensoftware/windhawk), con otros\n"
    "nombres de archivo; los cambios están en programa/motor/compilar_motor.py. No es un producto de Windhawk ni de Apple.\n"
    "Los créditos de cada parte están al principio del código del mod.\n", encoding="utf-8")
shutil.copy2(aqui / "motor/compilar_motor.py", app / "Codigo")
(salida / "mods-instalar.json").write_text(json.dumps(lista, ensure_ascii=False), encoding="utf-8")
with zipfile.ZipFile(salida / "paquete.zip", "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    for f in sorted(paquete.rglob("*")):
        if f.is_file():
            z.write(f, f.relative_to(paquete).as_posix())
instalador()
