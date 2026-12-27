# Decide si Claude puede escribir en el proyecto o enviar algo fuera. Usa las mismas reglas que los ganchos de git.
# Responde "deny" (no se hace) o "ask" (decide el usuario). Si algo falla, no se hace.
$ErrorActionPreference = 'Stop'
$utf8 = New-Object Text.UTF8Encoding($false); [Console]::OutputEncoding = $utf8
function Responder([string]$que, [string]$motivo) {
    @{ hookSpecificOutput = @{ hookEventName = 'PreToolUse'; permissionDecision = $que; permissionDecisionReason = $motivo } } | ConvertTo-Json -Compress
    exit 0
}
trap { Responder 'deny' "El control de privacidad ha fallado: $_" }

$e = (New-Object IO.StreamReader([Console]::OpenStandardInput(), $utf8)).ReadToEnd() | ConvertFrom-Json
$raiz = Split-Path (Split-Path $PSScriptRoot); $t = $e.tool_input

# Devuelve lo encontrado, o nada si está limpio.
function Buscar([string]$texto, [string]$nombre) {
    $w = New-Object IO.StringWriter; [Console]::SetError($w)
    $null = & "$PSScriptRoot\revisar.ps1" -Modo Mensaje -Texto $texto -Nombre $nombre
    if ($LASTEXITCODE) { ($w.ToString() -replace 'No se ha subido nada\.', '').Trim() }
}
# Las rutas de este PC son argumentos de la orden, no contenido que se envía.
function Sin-Rutas([string]$x) { $x -replace '(?i)(\b[a-z]:|/[a-z])[\\/]+Users[\\/]+[^\\/\s"'']+([\\/][^\s"'']*)?', '' }

if ($e.tool_name -in 'Write', 'Edit', 'NotebookEdit') {
    $f = [IO.Path]::GetFullPath([IO.Path]::Combine([string]$e.cwd, [string]$(if ($t.file_path) { $t.file_path } else { $t.notebook_path })))
    if (!$f.StartsWith("$raiz\", [StringComparison]::OrdinalIgnoreCase)) { exit 0 }
    $rel = $f.Substring($raiz.Length + 1).Replace('\', '/')
    git -C $raiz check-ignore -q -- $rel; if ($LASTEXITCODE -eq 0) { exit 0 } # no se sube nunca: ahí sí puede haber datos personales
    $h = Buscar ([string]$t.content + [string]$t.new_string + [string]$t.new_source) $rel
    if ($h) { Responder 'deny' "Este archivo se publica en GitHub y lo que ibas a escribir lleva datos personales. Lo privado va en memoria\ o en datos\. $h" }
}
elseif ($e.tool_name -in 'Bash', 'PowerShell') {
    $c = [string]$t.command
    if ($c -match '--no-verify' -or $c -match '\bgit\b[^|;&\n]*\bcommit\b[^|;&\n"'']*\s-[a-z]*n[a-z]*\b') { Responder 'deny' 'No se puede saltar la revisión de privacidad.' }
    if ($c -match 'core\.hooksPath' -and $c -match '(--unset|core\.hooksPath[\s=]+["'']?(?!\.githooks\b)[^\s"''|;&)])') { Responder 'deny' 'No se pueden desactivar los ganchos de git del proyecto.' }
    if ($c -match '\bgh(\.exe)?["'']?\s+release\s+(create|upload)\b') { Responder 'deny' 'Las versiones se publican solo con codigo\seguridad\publicar.ps1, que revisa el contenido.' }
    if ($c -notmatch '\bgit\b[^|;&\n]*\b(commit|push|tag)\b|\bgh(\.exe)?["'']?\s+[a-z]|\b(curl|wget|iwr|irm|scp|sftp|ftp|rclone)\b|Invoke-(WebRequest|RestMethod)') { exit 0 }
    $x = Sin-Rutas $c
    # También el contenido de los archivos que se adjuntan.
    foreach ($m in [regex]::Matches($c, '(?:--body-file|--notes-file|--input|\s-F|@)[\s=]*(?:"([^"]+)"|''([^'']+)''|([^\s"'';|&]+))')) {
        $a = ($m.Groups[1].Value + $m.Groups[2].Value + $m.Groups[3].Value) -replace '^@', '' -replace '^/([a-z])/', '$1:/'
        try { $a = [IO.Path]::Combine([string]$e.cwd, $a); if ([IO.File]::Exists($a) -and (New-Object IO.FileInfo($a)).Length -lt 2MB) { $x += "`n" + [IO.File]::ReadAllText($a) } } catch [ArgumentException] { }
    }
    $h = Buscar $x ''
    if ($h) { Responder $(if ($c -match '\bgh(\.exe)?["'']?\s+[a-z]') { 'deny' } else { 'ask' }) "Esta orden puede enviar datos personales fuera de este PC. $h" }
}
else {
    $h = Buscar (Sin-Rutas (($t | ConvertTo-Json -Depth 20 -Compress).Replace('\\', '\'))) ''
    if ($h) { Responder 'ask' "Esto enviaría datos personales a un servicio externo. $h" }
}
exit 0
