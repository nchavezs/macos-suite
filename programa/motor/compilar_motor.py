"""Compila el motor de Windhawk (GPL-3.0) con nombre propio, para que conviva con Windhawk.

  python programa/motor/compilar_motor.py

Baja el código de la versión fijada, le cambia los nombres y deja en salida/motor
macsuite-engine.dll y su .lib, en 64 y 32 bits. El mod se enlaza al motor por el nombre
del archivo: con el nombre de siempre, y Windhawk también abierto, tomaría el suyo.
"""
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

VERSION = "2.0.0-beta.1"
REPO = "https://github.com/ramensoftware/windhawk"
NOMBRE = "macsuite-engine"
aqui = Path(__file__).resolve().parent.parent
trabajo = Path(os.environ["LOCALAPPDATA"]) / "Temp" / "macsuite-motor"  # ruta corta: MSBuild falla con las largas
salida = aqui / "salida" / "motor"


def cambiar(archivo, viejo, nuevo):
    texto = archivo.read_text(encoding="utf-8-sig")
    assert texto.count(viejo) >= 1, f"{archivo.name}: no encuentro {viejo!r}"
    archivo.write_text(texto.replace(viejo, nuevo), encoding="utf-8-sig" if archivo.suffix != ".def" else "utf-8")


if trabajo.exists():
    shutil.rmtree(trabajo, onexc=lambda f, p, e: (os.chmod(p, 0o700), f(p)))
subprocess.run(["git", "clone", "-q", "--depth", "1", "-b", VERSION, "-c", "advice.detachedHead=false",
                "--filter=blob:none", "--sparse", REPO, str(trabajo)], check=True)
subprocess.run(["git", "-C", str(trabajo), "sparse-checkout", "set", "src/windhawk/engine", "src/windhawk/shared"], check=True)
raiz = trabajo / "src" / "windhawk"
motor = raiz / "engine"
cambiar(motor / "_exports.def", "windhawk.dll", f"{NOMBRE}.dll")
cambiar(motor / "engine.vcxproj", "<TargetName>windhawk</TargetName>", f"<TargetName>{NOMBRE}</TargetName>")
cambiar(motor / "dll_inject.cpp", 'L"windhawk.dll"', f'L"{NOMBRE}.dll"')
cambiar(raiz / "shared" / "session_metadata.h", r"SOFTWARE\\WindhawkSessions", r"SOFTWARE\\MacSuiteSessions")

# Los navegadores abren una docena de procesos auxiliares, sin ventanas, y cada uno espera a que
# el motor entre: con la suite, Edge tardaba en abrir. Los dos inyectores preguntan aquí.
cambiar(motor / "functions.cpp", "bool IsProcessBlockingNonMicrosoftBinaries(HANDLE hProcess) {\n", '''static bool IsHelperProcess(HANDLE hProcess) {
    using NtQueryInformationProcess_t = NTSTATUS(NTAPI*)(HANDLE, ULONG, PVOID, ULONG, PULONG);
    static const auto query = reinterpret_cast<NtQueryInformationProcess_t>(
        GetProcAddress(GetModuleHandle(L"ntdll.dll"), "NtQueryInformationProcess"));
    if (!query) return false;
    ULONG size = 0;
    query(hProcess, 60 /* ProcessCommandLineInformation */, nullptr, 0, &size);
    if (size < sizeof(UNICODE_STRING) || size > 0x20000) return false;
    std::vector<BYTE> data(size);
    if (query(hProcess, 60, data.data(), size, &size) < 0) return false;
    const auto* text = reinterpret_cast<const UNICODE_STRING*>(data.data());
    const std::wstring_view line(text->Buffer, text->Length / sizeof(WCHAR));
    return line.find(L" --type=") != line.npos || line.find(L" -contentproc ") != line.npos;
}

bool IsProcessBlockingNonMicrosoftBinaries(HANDLE hProcess) {
    if (IsHelperProcess(hProcess)) return true;
''')

vs = Path(os.environ["ProgramFiles(x86)"]) / "Microsoft Visual Studio/Installer/vswhere.exe"
msbuild = subprocess.run([str(vs), "-latest", "-products", "*", "-requires", "Microsoft.Component.MSBuild", "-find",
                          r"MSBuild\**\Bin\amd64\MSBuild.exe"], capture_output=True, text=True).stdout.splitlines()[0]
tareas = {}
for plataforma, carpeta in (("x64", "64"), ("Win32", "32")):
    destino = salida / carpeta
    destino.mkdir(parents=True, exist_ok=True)
    fuera = trabajo / f"o{carpeta}"
    tareas[carpeta] = (fuera, subprocess.Popen(
        [msbuild, str(motor / "engine.vcxproj"), "/m:4", "/nologo", "/v:minimal", "/p:Configuration=Release",
         f"/p:Platform={plataforma}", f"/p:SolutionDir={raiz}\\", f"/p:OutDir={fuera}\\", f"/p:IntDir={trabajo}\\i{carpeta}\\"],
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="cp850", errors="replace"))
mal = False
for carpeta, (fuera, p) in tareas.items():
    texto = p.communicate()[0]
    if p.returncode:
        mal = True
        print(f"{carpeta} bits: NO compila")
        print("\n".join(dict.fromkeys(l.strip() for l in texto.splitlines() if re.search(r"error", l)))[:3000])
        continue
    for ext in ("dll", "lib"):
        archivo = next(fuera.rglob(f"{NOMBRE}.{ext}"), None) or next(trabajo.rglob(f"*{carpeta}/{NOMBRE}.{ext}"))
        shutil.copy2(archivo, salida / carpeta)
    print(f"{carpeta} bits: motor listo, {(salida / carpeta / (NOMBRE + '.dll')).stat().st_size // 1024} KB")
shutil.copy2(trabajo / "LICENSE", salida / "LICENCIA-Windhawk-GPL3.txt")
sys.exit(mal)
