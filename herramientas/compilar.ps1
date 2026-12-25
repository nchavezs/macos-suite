<#
Compila un mod como lo hace Windhawk, sin instalarlo: avisa de los errores y dice cuánto pesa.

  .\herramientas\compilar.ps1                       el mod principal, en 64 y 32 bits
  .\herramientas\compilar.ps1 -Copiar               y, si compila, lo deja en el portapapeles
  .\herramientas\compilar.ps1 -Mod .\mods\otro.wh.cpp
#>
param(
    [string]$Mod = (Join-Path (Split-Path $PSScriptRoot) 'mods\macos-style-dock.wh.cpp'),
    [switch]$Copiar
)
$ErrorActionPreference = 'Stop'
$Mod = (Resolve-Path -LiteralPath $Mod).Path
$windhawk = Join-Path $env:ProgramFiles 'Windhawk'
$clang = Join-Path $windhawk 'Compiler\bin\clang++.exe'
if (-not (Test-Path -LiteralPath $clang)) { throw "No encuentro el compilador de Windhawk: $clang" }
$motor = Get-ChildItem (Join-Path $windhawk 'Engine') -Directory | Sort-Object LastWriteTime | Select-Object -Last 1

$codigo = [IO.File]::ReadAllText($Mod, [Text.Encoding]::UTF8)
function Get-Dato($nombre) {
    if ($codigo -match "(?m)^// @$nombre[ \t]+(.+?)[ \t]*\r?$") { $Matches[1] }
}
$opciones = Get-Dato 'compilerOptions'
$id = Get-Dato 'id'
$version = Get-Dato 'version'

# Sin @architecture, Windhawk compila para las dos.
$bits = @()
if ($codigo -notmatch '(?m)^// @architecture' -or $codigo -match '(?m)^// @architecture[ \t]+(x86-64|amd64)') { $bits += '64' }
if ($codigo -notmatch '(?m)^// @architecture' -or $codigo -match '(?m)^// @architecture[ \t]+x86[ \t]*\r?$') { $bits += '32' }

$salida = Join-Path $env:TEMP 'windhawk-compilar'
New-Item -ItemType Directory -Force $salida | Out-Null

$trabajos = foreach ($b in $bits) {
    $dll = Join-Path $salida "$id-$b.dll"
    if (Test-Path -LiteralPath $dll) { Remove-Item -LiteralPath $dll }
    $destino = if ($b -eq '64') { 'x86_64-w64-mingw32' } else { 'i686-w64-mingw32' }
    # --export-all-symbols: Windhawk lo pone, y cambia mucho el peso del DLL.
    $argumentos = '-std=c++23 -O2 -shared -DUNICODE -D_UNICODE -DWINVER=0x0A00 -D_WIN32_WINNT=0x0A00 ' +
        '-D_WIN32_IE=0x0A00 -DNTDDI_VERSION=0x0A000008 -D__USE_MINGW_ANSI_STDIO=0 -DWH_MOD ' +
        "`"-DWH_MOD_ID=L\`"local@$id\`"`" `"-DWH_MOD_VERSION=L\`"$version\`"`" " +
        "`"$($motor.FullName)\$b\windhawk.lib`" -x c++ `"$Mod`" -x none -include windhawk_api.h " +
        "-target $destino -Wl,-s -Wl,--export-all-symbols -o `"$dll`" $opciones"
    $proceso = Start-Process -FilePath $clang -ArgumentList $argumentos -NoNewWindow -PassThru -RedirectStandardError "$dll.txt"
    $null = $proceso.Handle  # sin esto, ExitCode sale vacío
    [pscustomobject]@{ Bits = $b; Dll = $dll; Proceso = $proceso }
}

$bien = $true
foreach ($t in $trabajos) {
    $t.Proceso.WaitForExit()
    if ($t.Proceso.ExitCode -eq 0 -and (Test-Path -LiteralPath $t.Dll)) {
        '{0} bits: compila, {1:N0} KB' -f $t.Bits, ((Get-Item -LiteralPath $t.Dll).Length / 1KB)
    } else {
        $bien = $false
        '{0} bits: NO compila' -f $t.Bits
        Get-Content -LiteralPath "$($t.Dll).txt" -Encoding UTF8 | Where-Object { $_ -match 'error' } | Select-Object -First 15
    }
}
if (-not $bien) { exit 1 }
if ($Copiar) {
    Set-Clipboard -Value $codigo
    'Copiado al portapapeles: pégalo en Windhawk y compila.'
}
