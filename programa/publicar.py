"""Publica una versión de Glasello en GitHub, para que el programa se actualice solo.

  python programa/publicar.py 1.0.1 "Qué cambia" "What's new"            lo prepara y enseña, sin subir nada
  python programa/publicar.py 1.0.1 "Qué cambia" "What's new" --subir    además lo sube

Al repositorio público va una copia limpia: ni el historial de este ni las carpetas que no hacen falta.
La firma está en ~/.macos-suite/firma.pem. Sin ella nadie puede publicar una actualización que el programa
acepte, y si se pierde, quien ya lo tenga instalado deberá bajar la siguiente versión a mano.
"""
import hashlib
import json
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

REPO = "nchavezs/macos-suite"
CORREO = "nchavezs@users.noreply.github.com"
VAN = [".gitattributes", "mods/macos-style-dock.wh.cpp", "herramientas/ajustes_en.py", "herramientas/compilar.ps1", "docs/previews", "programa"]
NOMBRE, VISIBLE = "macOS-Suite-Instalar.exe", "Glasello-Instalar.exe"  # el mismo: el primero lo piden las versiones instaladas
aqui = Path(__file__).resolve().parent
raiz, salida = aqui.parent, aqui / "salida"
clave = Path.home() / ".macos-suite/firma.pem"


def correr(*orden, **k):
    r = subprocess.run([str(o) for o in orden], capture_output=True, text=True, encoding="utf-8", errors="replace", **k)
    if r.returncode:
        sys.exit(f"Falló: {' '.join(map(str, orden))}\n{(r.stdout + r.stderr)[-1500:]}")
    return r.stdout.strip()


# Nada de este equipo ni de su dueño: carpetas, correos o claves.
usuario = re.escape(Path.home().name)
PROHIBIDO = [rb"(?i)users[\\/]+" + usuario.encode() + rb"\b", re.escape(str(raiz)).encode(), rb"(?i)[\w.]+@(gmail|ugto|hotmail|outlook)\.\w+",
             rb"AIza[\w-]{30}", rb"\bsk-[\w-]{20}", rb"gh[pousr]_\w{30}", rb"gsk_\w{20}", rb"xai-\w{20}", rb"\bAQ\.[\w-]{30}", rb"BEGIN (RSA |EC )?PRIVATE KEY"]


def revisar(nombre, datos):
    malas = []
    for texto in (datos, datos[::2], datos[1::2]):  # también el texto de dos bytes de los programas
        malas += [f"{nombre}: {p.decode()}" for p in PROHIBIDO if re.search(p, texto)]
    return malas


args = [a for a in sys.argv[1:] if a != "--subir"]
if len(args) != 3 or not re.fullmatch(r"\d+\.\d+\.\d+", args[0]):
    sys.exit(__doc__)
version, notas, notas_en = args
if not clave.exists():
    sys.exit(f"Falta la clave de firma: {clave}")
(aqui / "version.txt").write_text(version + "\n")
if not (salida / "version-hecha.txt").exists() or (salida / "version-hecha.txt").read_text() != version + hashlib.sha256((raiz / VAN[1]).read_bytes()).hexdigest() \
        or any(f.stat().st_mtime > (salida / NOMBRE).stat().st_mtime for d in ("ajustes", "instalador", "servicio", "motor") for f in (aqui / d).glob("*.*")):
    print("Compilando…")
    correr(sys.executable, aqui / "compilar.py")
    (salida / "version-hecha.txt").write_text(version + hashlib.sha256((raiz / VAN[1]).read_bytes()).hexdigest())

# Lo que se baja el programa: el instalador, su ficha y la firma de la ficha.
listo = salida / "publicar"
shutil.rmtree(listo, ignore_errors=True)
listo.mkdir()
shutil.copy2(salida / NOMBRE, listo)
shutil.copy2(salida / NOMBRE, listo / VISIBLE)
exe = (listo / NOMBRE).read_bytes()
ficha = listo / "actualizacion.json"
ficha.write_bytes(json.dumps({"version": version, "sha256": hashlib.sha256(exe).hexdigest(), "tamano": len(exe), "notas": notas, "notasEn": notas_en},
                             ensure_ascii=False, indent=1).encode("utf-8"))
correr("openssl", "dgst", "-sha256", "-sign", clave, "-out", listo / "actualizacion.json.firma", ficha)

# La copia limpia: solo archivos que están en git, y no los de fuera de VAN.
copia = salida / "publico"
if not (copia / ".git").exists():
    shutil.rmtree(copia, ignore_errors=True)
    copia.mkdir()
    correr("git", "init", "-q", "-b", "main", cwd=copia)
    if subprocess.run(["gh", "repo", "view", REPO], capture_output=True).returncode == 0:
        correr("git", "remote", "add", "origin", f"https://github.com/{REPO}.git", cwd=copia)
        correr("git", "fetch", "-q", "origin", cwd=copia)
        if correr("git", "ls-remote", "--heads", "origin", "main", cwd=copia):
            correr("git", "reset", "-q", "--soft", "origin/main", cwd=copia)
for f in copia.iterdir():
    if f.name != ".git":
        shutil.rmtree(f) if f.is_dir() else f.unlink()
archivos = correr("git", "ls-files", "--cached", "--others", "--exclude-standard", "--", *VAN, cwd=raiz).splitlines()
for a in archivos:
    if a.startswith("programa/publico/"):
        continue
    (copia / a).parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(raiz / a, copia / a)
shutil.copytree(aqui / "publico", copia, dirs_exist_ok=True)
shutil.copy2(salida / "motor/LICENCIA-Windhawk-GPL3.txt", copia / "LICENSE")

malas = []
publicos = [f for f in copia.rglob("*") if f.is_file() and ".git" not in f.relative_to(copia).parts]
for f in publicos:
    malas += revisar(f.relative_to(copia).as_posix(), f.read_bytes())
with zipfile.ZipFile(salida / "paquete.zip") as z:
    for n in z.namelist():
        malas += revisar("instalador/" + n, z.read(n))
malas += revisar(NOMBRE, exe) + revisar(ficha.name, ficha.read_bytes())
if malas:
    sys.exit("No se publica, hay datos personales:\n" + "\n".join(malas))
correr("git", "add", "-A", cwd=copia)
print(f"Glasello {version}: {len(exe) / 1e6:.1f} MB, firmado. Sin datos personales en {len(publicos)} archivos.")
print("\n".join(f"  {f.relative_to(copia).as_posix()} ({f.stat().st_size // 1024} KB)" for f in publicos))
if "--subir" not in sys.argv:
    print("Preparado en " + str(copia) + " y " + str(listo) + ". No se ha subido nada (falta --subir).")
    sys.exit()

if subprocess.run(["git", "diff", "--cached", "--quiet"], cwd=copia).returncode:
    correr("git", "-c", "user.name=nchavezs", "-c", f"user.email={CORREO}", "commit", "-qm", f"Glasello {version}\n\n{notas_en}", cwd=copia)
if subprocess.run(["gh", "repo", "view", REPO], capture_output=True).returncode:
    correr("gh", "repo", "create", REPO, "--public", "--description", "Glasello: a macOS look for Windows 10 and 11. Menu bar, Dock, Launchpad, Genie and island notifications")
if "origin" not in correr("git", "remote", cwd=copia).split():
    correr("git", "remote", "add", "origin", f"https://github.com/{REPO}.git", cwd=copia)
correr("git", "push", "-q", "-u", "origin", "main", cwd=copia)
# En borrador hasta que esté todo: el programa solo mira la última publicada.
correr("gh", "release", "create", f"v{version}", listo / NOMBRE, listo / VISIBLE, ficha, listo / "actualizacion.json.firma", "--repo", REPO, "--draft", "--target", "main",
       "--title", f"Glasello {version}", "--notes", f"{notas_en}\n\n{notas}")
correr("gh", "release", "edit", f"v{version}", "--repo", REPO, "--draft=false", "--latest")
print(f"Publicado: https://github.com/{REPO}/releases/tag/v{version}")
