# Activa la revisión de privacidad en esta copia del proyecto. Hay que ejecutarlo una vez en cada PC desde el que se suba código.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path (Split-Path $PSScriptRoot)
git -C $raiz config core.hooksPath .githooks
if ($LASTEXITCODE) { throw 'No se pudieron activar los ganchos de git.' }
$lista = "$raiz\datos\privado.txt"
if (!(Test-Path -LiteralPath $lista)) {
    New-Item -ItemType Directory -Force "$raiz\datos" | Out-Null
    [IO.File]::WriteAllText($lista, "# Datos que nunca deben subirse, uno por línea (mínimo 4 letras): nombre, correos, dominios, nombres de tus PC...`r`n# Este archivo se queda en este PC. El usuario y el nombre de este PC se añaden solos.`r`n", (New-Object Text.UTF8Encoding($true)))
    Write-Output "Rellena $lista. Mientras esté vacía, no se podrá subir nada."
}
Write-Output 'Revisión de privacidad activada.'
