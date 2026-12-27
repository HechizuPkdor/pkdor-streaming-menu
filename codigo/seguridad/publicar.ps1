# Publica en GitHub la versión de codigo\version.txt, solo si todo pasa la revisión de privacidad.
# Sin -Confirmar únicamente comprueba y enseña lo que haría.
# Con -Prueba sale como versión de prueba: solo se ofrece a quien haya activado las versiones de prueba.
param([Parameter(Mandatory)][string]$Titulo, [Parameter(Mandatory)][string]$Notas, [switch]$Prueba, [switch]$Confirmar)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path (Split-Path $PSScriptRoot)
Set-Location -LiteralPath $raiz
$Notas = (Resolve-Path -LiteralPath $Notas).ProviderPath
$version = (Get-Content codigo\version.txt -TotalCount 1).Trim()
if ($version -match '-rc' -and !$Prueba) { throw 'No se publica: es una versión de prueba. Añade -Prueba.' }
$etiqueta = "v$version"; $zip = "salida\Pkdor-Streaming-Menu-$version.zip"
$tmp = New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) "pkdor-$([guid]::NewGuid())")

function Exigir([string]$que) { if ($LASTEXITCODE) { throw "No se publica: $que" } }
function Revisar { powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\revisar.ps1" @args | Write-Host; Exigir 'no ha pasado la revisión de privacidad.' }

try {
    if (git status --porcelain) { throw 'No se publica: hay cambios sin guardar en git.' }
    git fetch -q origin; Exigir 'no se pudo consultar GitHub.'
    $commit = git rev-parse HEAD
    if ($commit -ne (git rev-parse origin/main)) { throw 'No se publica: lo que hay aquí no es lo mismo que hay en GitHub.' }
    if (git ls-remote --tags origin "refs/tags/$etiqueta") { throw "No se publica: $etiqueta ya existe." }
    $ci = gh run list --workflow compilar.yml --commit $commit --limit 1 --json conclusion --jq '.[0].conclusion'; Exigir 'no se pudo consultar la comprobación de GitHub.'
    if ($ci -ne 'success') { throw "No se publica: la comprobación de GitHub no está en verde ($ci)." }

    [IO.File]::WriteAllText("$tmp\titulo.txt", $Titulo, (New-Object Text.UTF8Encoding($false)))
    Revisar -Modo Historial
    Revisar -Modo Mensaje -Ruta "$tmp\titulo.txt"
    Revisar -Modo Mensaje -Ruta $Notas
    if (!(Test-Path $zip)) { & codigo\empaquetar.ps1 | Out-Null }
    Revisar -Modo Paquete -Ruta $zip
    $huella = (Get-FileHash $zip).Hash
    Write-Output "Listo$(if ($Prueba) { ' (versión de prueba)' }): $etiqueta, `"$Titulo`", $zip ($huella)"
    if (!$Confirmar) { Write-Output 'No se ha publicado nada. Repite con -Confirmar para publicarlo.'; return }

    # Se crea como borrador, se descarga y solo se hace visible si es idéntico a lo revisado.
    gh release create $etiqueta $zip --draft --target $commit --title $Titulo --notes-file $Notas; Exigir 'GitHub no aceptó la versión.'
    gh release download $etiqueta --dir "$tmp\bajada"; Exigir 'no se pudo comprobar lo subido; queda como borrador, sin publicar.'
    $bajado = @(Get-ChildItem "$tmp\bajada" -File)
    if ($bajado.Count -ne 1 -or (Get-FileHash $bajado[0].FullName).Hash -ne $huella) { throw 'Lo subido no coincide con lo revisado. Queda como borrador, sin publicar.' }
    if ($Prueba) { gh release edit $etiqueta --draft=false --prerelease } else { gh release edit $etiqueta --draft=false --latest }
    Exigir 'queda como borrador.'
}
finally { Remove-Item -LiteralPath $tmp.FullName -Recurse -Force }
