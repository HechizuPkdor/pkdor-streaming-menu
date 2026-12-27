# Compila y crea el .zip para compartir. Solo incluye el programa, el driver y las instrucciones; nunca la carpeta "datos".
param([ValidatePattern('^\d+\.\d+(\.\d+)?(-rc\d+)?$')][string]$Version = (Get-Content "$PSScriptRoot\version.txt" -TotalCount 1).Trim())
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
$tmp = Join-Path ([IO.Path]::GetTempPath()) "pkdor-$([guid]::NewGuid())"
$carpeta = New-Item -ItemType Directory "$tmp\Pkdor Streaming Menu"
try {
    & "$PSScriptRoot\compilar.ps1" -Destino $carpeta.FullName -Version $Version
    if ($LASTEXITCODE) { throw 'No se pudo compilar.' }
    Copy-Item "$raiz\driver" $carpeta.FullName -Recurse
    # Sin la imagen del principio, que en texto plano no se ve.
    [IO.File]::WriteAllText("$($carpeta.FullName)\LEEME.txt", ([IO.File]::ReadAllText("$raiz\README.md") -replace '^<img[^>]*>\s*', ''), (New-Object Text.UTF8Encoding($true)))
    # Nada se comparte sin pasar la revision de privacidad.
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\seguridad\revisar.ps1" -Modo Paquete -Ruta $tmp | Write-Host
    if ($LASTEXITCODE) { throw "El paquete no ha pasado la revision de privacidad." }
    New-Item -ItemType Directory -Force "$raiz\salida" | Out-Null
    $zip = "$raiz\salida\Pkdor-Streaming-Menu-$Version.zip"
    if (Test-Path $zip) { throw "Ya existe $zip" }
    Compress-Archive -Path $carpeta.FullName -DestinationPath $zip
    $zip
}
finally { Remove-Item -LiteralPath $tmp -Recurse -Force }
