# Compila y crea el .zip para compartir. Solo incluye el programa, el driver y las instrucciones; nunca la carpeta "datos".
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
$tmp = Join-Path ([IO.Path]::GetTempPath()) "pkdor-$([guid]::NewGuid())"
$carpeta = New-Item -ItemType Directory "$tmp\Pkdor Streaming Menu"
try {
    & "$PSScriptRoot\compilar.ps1" -Destino $carpeta.FullName
    if ($LASTEXITCODE) { throw 'No se pudo compilar.' }
    Copy-Item "$raiz\driver" $carpeta.FullName -Recurse
    Copy-Item "$raiz\README.md" "$($carpeta.FullName)\LEEME.txt"
    New-Item -ItemType Directory -Force "$raiz\salida" | Out-Null
    $zip = "$raiz\salida\Pkdor-Streaming-Menu-$Version.zip"
    if (Test-Path $zip) { throw "Ya existe $zip" }
    Compress-Archive -Path $carpeta.FullName -DestinationPath $zip
    $zip
}
finally { Remove-Item -LiteralPath $tmp -Recurse -Force }
