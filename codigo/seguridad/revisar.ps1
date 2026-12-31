# Busca datos privados y claves antes de que nada salga de este PC.
# Ante cualquier duda o fallo, bloquea. Nunca escribe el dato encontrado completo.
#   Preparado : lo que va a entrar en el próximo commit (gancho pre-commit)
#   Mensaje   : el texto de un commit, un título o unas notas (-Ruta archivo)
#   Envio     : todo el historial de lo que se va a subir (gancho pre-push)
#   Historial : todas las ramas y etiquetas
#   Paquete   : la carpeta o el .zip que se va a compartir (-Ruta)
param(
    [Parameter(Mandatory)][ValidateSet('Preparado', 'Mensaje', 'Envio', 'Historial', 'Paquete')][string]$Modo,
    [string]$Ruta,
    [string]$Texto,     # en lugar de -Ruta, el texto directamente
    [string]$Nombre     # nombre del archivo donde se va a escribir ese texto
)
$ErrorActionPreference = 'Stop'
trap { [Console]::Error.WriteLine("BLOQUEADO: la revisión de privacidad ha fallado. $_"); exit 1 }

$raiz = Split-Path (Split-Path $PSScriptRoot)
$utf8 = New-Object Text.UTF8Encoding($false)
$latin = [Text.Encoding]::GetEncoding(28591)
[Console]::OutputEncoding = $utf8
$enGitHub = $env:GITHUB_ACTIONS -eq 'true'
$hallazgos = New-Object 'Collections.Generic.SortedSet[string]'

# --- Reglas -----------------------------------------------------------------
$opc = [Text.RegularExpressions.RegexOptions]'IgnoreCase, CultureInvariant'
$reglas = @(
    @('clave privada', '-----BEGIN [A-Z ]*PRIVATE KEY'),
    @('clave de GitHub', '\bgh[pousr]_[A-Za-z0-9]{30,}|\bgithub_pat_[A-Za-z0-9_]{30,}'),
    @('clave de un servicio', '\bsk-[A-Za-z0-9_-]{20,}|\bAKIA[0-9A-Z]{16}\b|\bAIza[0-9A-Za-z_-]{35}|\bxox[abposr]-[A-Za-z0-9-]{10,}|\bglpat-[A-Za-z0-9_-]{20,}|\bnpm_[A-Za-z0-9]{36}'),
    @('token de sesión', '\beyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}\.'),
    @('webhook', 'discord(app)?\.com/api/webhooks/\d|hooks\.slack\.com/services/T|api\.telegram\.org/bot\d'),
    @('usuario y clave en una dirección', '\b[a-z][a-z0-9+.-]*://[^\s/:@"''<>{}$]+:[^\s/@"''<>{}$]+@'),
    @('cabecera con credenciales', '\bAuthorization["'']?\s*[:=,]\s*["'']?(Basic|Bearer)\s+[A-Za-z0-9+/_.=-]{12,}'),
    @('contraseña o clave escrita', '(passw(or)?d|passwd|pwd|contrase(ñ|n)a|secret|token|api_?key|access_?key)["'']?\s*[:=]\s*@?["''](?=[^"''\s]*\d)[^"''\s{}$]{8,}["'']'),
    @('carpeta de un usuario de Windows', '(\b[a-z]:|/[a-z]|/mnt/[a-z])[\\/]+(Users|Usuarios)[\\/]+(?!(Public|Default|All Users|usuario|nombre)\b)[^\\/\s"''<>|%${}*?:]{2,}'),
    @('identificador de cuenta de Windows', '\bS-1-5-21-\d+-\d+'),
    @('dirección física de red', '(?<![0-9a-f:-])([0-9a-f]{2}[:-]){5}[0-9a-f]{2}(?![0-9a-f:-])'),
    @('dirección IPv6', '(?<![0-9a-f:])(fe80|f[cd][0-9a-f]{2}|2[0-9a-f]{3}):(?=[0-9a-f:]*:)[0-9a-f:]{4,}')
) | ForEach-Object { , @($_[0], (New-Object Text.RegularExpressions.Regex($_[1], $opc))) }
$correo = New-Object Text.RegularExpressions.Regex('[a-z0-9._%+-]+@[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}', $opc)
$correoValido = '^((\d+\+)?[a-z0-9-]+(\[bot\])?@users\.noreply\.github\.com|noreply@(github|anthropic)\.com|git@github\.com)$'
$ip = New-Object Text.RegularExpressions.Regex('(?<![\d.])(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})(?![\d.])')
$ipValida = '^(127\.|0\.0\.0\.0$|255\.|192\.168\.1\.50$|192\.0\.2\.|198\.51\.100\.|203\.0\.113\.)'
$ipPrivada = '^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.|169\.254\.|100\.(6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)'

# Solo entran los tipos de archivo que usa el proyecto; cualquier otro se mira antes.
$tipos = '.cs', '.xaml', '.ps1', '.yml', '.md', '.txt', '.manifest', '.ico', '.png', '.dll', '.sys', '.cat', '.inf', '.sh'
$sinTipo = '^(\.gitignore|\.gitattributes|\.claude/settings\.json|\.githooks/[a-z-]+)$'
$prohibidos = '^(datos|salida|paquete|memoria)/|^\.claude/(?!settings\.json$)|^CLAUDE\.local\.md$|(^|/)(privado\.txt|ajustes\.txt|sonido\.txt|juegos\.json|windows-(original|sesion)\.json|registro[^/]*|sunshine[^/]*\.(conf|json|log)|apps\.json|credentials[^/]*|id_(rsa|ed25519)[^/]*|\.env[^/]*|hosts\.yml)$|^LEEME\.txt$'

$aprobados = @{}
foreach ($l in [IO.File]::ReadAllLines("$PSScriptRoot\binarios.txt")) { if ($l -match '^([0-9a-f]{64})\s') { $aprobados[$Matches[1]] = $true } }

# --- Lista privada ----------------------------------------------------------
function Quitar-Acentos([string]$t) { ($t.Normalize('FormD') -replace '\p{Mn}', '') }

$terminos = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$lista = "$raiz\datos\privado.txt"
$propios = 0
if (Test-Path -LiteralPath $lista) {
    foreach ($l in [IO.File]::ReadAllLines($lista)) {
        $l = $l.Trim(); if (!$l -or $l[0] -eq '#') { continue }
        if ($l.Length -lt 4) { throw 'En datos\privado.txt hay un dato de menos de 4 letras.' }
        [void]$terminos.Add($l); $propios++
    }
}
if (!$enGitHub) {
    if (!$propios) { throw 'Falta la lista datos\privado.txt o está vacía. Ejecuta codigo\seguridad\activar.ps1.' }
    # Los de este PC se añaden solos, aunque nadie los apunte.
    $auto = @($env:USERNAME, $env:COMPUTERNAME, (Split-Path $env:USERPROFILE -Leaf))
    $auto += try { (Get-LocalUser -Name $env:USERNAME -ErrorAction Stop).FullName } catch { }
    $auto += (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').RegisteredOwner
    foreach ($a in $auto) {
        if (!$a -or $a.Trim().Length -lt 4 -or $a -match '^(admin|administra(dor|tor)|runneradmin|user|usuario|owner|default|guest|invitado|windows)$') { continue }
        [void]$terminos.Add($a.Trim())
        if ($a -match '^([^@]{5,})@') { [void]$terminos.Add($Matches[1]) }
    }
}
$privado = $null
if ($terminos.Count) {
    # Encuentra también "nombre.apellido", "nombre_apellido", sin acentos o en mayúsculas.
    $partes = foreach ($t in $terminos) { ((Quitar-Acentos $t) -split '[\s._-]+' | Where-Object { $_ } | ForEach-Object { [regex]::Escape($_) }) -join '(?:[\s._-]|%20)*' }
    $privado = New-Object Text.RegularExpressions.Regex(($partes -join '|'), $opc)
}

# --- Revisión ---------------------------------------------------------------
function Anotar([string]$donde, [string]$que) { [void]$hallazgos.Add("$donde  ->  $que") }
function Tapar([string]$t) { $t = $t -replace '\s+', ' '; if ($enGitHub -or $t.Length -lt 6) { '***' } else { $t.Substring(0, 2) + '***' } }
function Linea([string]$t, [int]$i) { $n = 1; $p = -1; while (($p = $t.IndexOf("`n", $p + 1)) -ge 0 -and $p -lt $i) { $n++ }; $n }

function Revisar-Texto([string]$donde, [string]$t, [bool]$binario, [bool]$soloPrivado) {
    $pos = { param($i) if ($binario) { $donde } else { "${donde}:$(Linea $t $i)" } }
    if ($privado) {
        $plano = Quitar-Acentos $t
        foreach ($m in $privado.Matches($plano)) {
            $d = if ($binario) { $donde } else { "${donde}:$(Linea $plano $m.Index)" }
            Anotar $d "dato de tu lista privada ($(Tapar $m.Value))"
        }
    }
    if ($soloPrivado) { return }
    foreach ($r in $reglas) { foreach ($m in $r[1].Matches($t)) { Anotar (& $pos $m.Index) "$($r[0]) ($(Tapar $m.Value))" } }
    foreach ($m in $correo.Matches($t)) { if ($m.Value -notmatch $correoValido) { Anotar (& $pos $m.Index) "correo ($(Tapar $m.Value))" } }
    foreach ($m in $ip.Matches($t)) {
        if (@(1..4 | Where-Object { [int]$m.Groups[$_].Value -gt 255 }).Count -or $m.Value -match $ipValida) { continue }
        $antes = $t.Substring([Math]::Max(0, $m.Index - 30), [Math]::Min(30, $m.Index))
        if ($antes -match '(version\W*|DriverVer\s*=\s*[\d/]+,)$') { continue }
        # En un programa compilado hay números de versión con la misma forma: ahí solo cuentan las de red local.
        if ($binario -and $m.Value -notmatch $ipPrivada) { continue }
        Anotar (& $pos $m.Index) "dirección IP ($(Tapar $m.Value))"
    }
}

function Revisar-Bytes([string]$donde, [byte[]]$b, [bool]$programa) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $h = -join ($sha.ComputeHash($b) | ForEach-Object { $_.ToString('x2') })
    $conocido = $aprobados.ContainsKey($h)
    $utf16 = $b.Length -ge 2 -and (($b[0] -eq 255 -and $b[1] -eq 254) -or ($b[0] -eq 254 -and $b[1] -eq 255))
    if ($utf16) {
        $e = if ($b[0] -eq 255) { [Text.Encoding]::Unicode } else { [Text.Encoding]::BigEndianUnicode }
        Revisar-Texto $donde $e.GetString($b) $false $conocido; return
    }
    if ([Array]::IndexOf($b, [byte]0) -lt 0) { Revisar-Texto $donde $utf8.GetString($b) $false $conocido; return }
    # Binario: el texto puede ir en UTF-8 o con dos bytes por letra.
    if (!$conocido -and !$programa) { Anotar $donde 'imagen o binario sin aprobar: míralo y añade su huella a codigo\seguridad\binarios.txt' }
    if ($donde -match '\.(png|jpe?g)$' -and $latin.GetString($b) -cmatch 'tEXt|iTXt|zTXt|eXIf|Exif\x00\x00') { Anotar $donde 'imagen con datos ocultos (autor, fecha, lugar...)' }
    Revisar-Texto $donde $utf8.GetString($b) $true $conocido
    Revisar-Texto $donde $latin.GetString($b).Replace("`0", '') $true $conocido
}

# Las protecciones de la aplicación (codigo\base\Privacidad.cs) no se pueden rodear.
function Revisar-Programa([string]$donde, [string]$t) {
    if ($donde -notmatch '^codigo/.*\.cs$') { return }
    $n = 0
    foreach ($l in $t -split "`n") {
        $n++
        if ($l -match 'WebRequest\.Create\(|new (WebClient|HttpClient|TcpClient|UdpClient|SmtpClient|Socket|Ping|ClientWebSocket)\b' -and $l -notmatch 'WebRequest\.Create\(Privacidad\.Salida\(') { Anotar "${donde}:$n" 'conexión sin control: usa Privacidad.Salida(url)' }
        if ($l -match 'AppendAll(Text|Lines)\(|File\.AppendText\(' -and $l -notmatch 'Privacidad\.Limpiar\(') { Anotar "${donde}:$n" 'registro sin filtrar: usa Log.Escribir' }
        if ($l -match '(MachineName|UserName|UserDomainName|SpecialFolder\.UserProfile)\b' -and $donde -ne 'codigo/base/Privacidad.cs') { Anotar "${donde}:$n" 'lee el nombre del usuario o del PC fuera de Privacidad.cs' }
    }
}

function Revisar-Nombre([string]$n) {
    Revisar-Texto "nombre de archivo $n" $n $true $false
    if ($n -match $prohibidos) { Anotar $n 'archivo personal o que no debe subirse' }
    elseif ($n -notmatch $sinTipo -and $tipos -notcontains [IO.Path]::GetExtension($n)) { Anotar $n 'tipo de archivo no previsto' }
}

function Git([string]$argumentos, [string]$entrada) {
    $i = New-Object Diagnostics.ProcessStartInfo('git', "-c core.quotepath=off $argumentos")
    $i.WorkingDirectory = $raiz; $i.UseShellExecute = $false; $i.CreateNoWindow = $true
    $i.RedirectStandardOutput = $i.RedirectStandardInput = $true
    $p = [Diagnostics.Process]::Start($i); $s = New-Object IO.MemoryStream
    $copia = $p.StandardOutput.BaseStream.CopyToAsync($s)
    if ($entrada) { $e = $utf8.GetBytes($entrada); $p.StandardInput.BaseStream.Write($e, 0, $e.Length) }
    $p.StandardInput.Close(); $copia.Wait(); $p.WaitForExit()
    if ($p.ExitCode) { throw "git $(($argumentos -split ' ')[0]) ha terminado con error $($p.ExitCode)." }
    , $s.ToArray()
}

# $archivos: lista de @(huella de git, nombre)
function Revisar-Objetos($archivos, [bool]$programa) {
    $porHuella = @{}
    foreach ($a in $archivos) { Revisar-Nombre $a[1]; if (!$porHuella.ContainsKey($a[0])) { $porHuella[$a[0]] = $a[1] } }
    if (!$porHuella.Count) { return }
    # Con la consola en UTF-8, Windows antepone una marca invisible: se la lleva una primera línea vacía, cuya respuesta se descarta.
    $b = Git 'cat-file --batch' ("`n" + (@($porHuella.Keys) -join "`n") + "`n")
    $p = [Array]::IndexOf($b, [byte]10) + 1; $leidos = 0
    if ($latin.GetString($b, 0, $p) -notmatch '^\S* missing\n$') { throw 'Respuesta de git inesperada.' }
    while ($p -lt $b.Length) {
        $f = [Array]::IndexOf($b, [byte]10, $p); $c = $latin.GetString($b, $p, $f - $p) -split ' '
        if ($c.Count -ne 3) { throw 'No se pudo leer un archivo de git.' }
        $n = [int]$c[2]; $d = New-Object byte[] $n; [Array]::Copy($b, $f + 1, $d, 0, $n); $p = $f + 1 + $n + 1; $leidos++
        Revisar-Bytes $porHuella[$c[0]] $d $false
        if ($programa) { Revisar-Programa $porHuella[$c[0]] $utf8.GetString($d) }
    }
    if ($leidos -ne $porHuella.Count) { throw 'No se pudieron leer todos los archivos de git.' }
}

function Revisar-Identidad([string]$donde, [string]$nombre, [string]$mail) {
    if ($mail -notmatch $correoValido) { Anotar $donde "el autor usa un correo real ($(Tapar $mail)); debe ser el noreply de GitHub" }
    Revisar-Texto "$donde (autor)" $nombre $true $false
}

function Revisar-Historia([string]$desde) {
    $objetos = foreach ($l in ($utf8.GetString((Git "rev-list --objects --filter=object:type=blob --filter-provided-objects $desde")) -split "`n")) {
        if ($l -match '^([0-9a-f]{40,64}) (.+)$') { , @($Matches[1], $Matches[2]) }
    }
    # rev-list da un solo nombre por contenido; los demás nombres salen del registro de cambios.
    Revisar-Objetos $objetos
    foreach ($n in ($utf8.GetString((Git "log -m --root --name-only --no-renames -z --format= $desde")) -split "`0" | ForEach-Object { $_.Trim("`n") } | Where-Object { $_ } | Sort-Object -Unique)) { Revisar-Nombre $n }
    foreach ($c in ($utf8.GetString((Git "log -z --format=%h%x01%an%x01%ae%x01%cn%x01%ce%x01%B $desde")) -split "`0" | Where-Object { $_ })) {
        $x = $c -split [string][char]1, 6
        if ($x.Count -ne 6) { throw 'No se pudo leer un commit.' }
        Revisar-Identidad "commit $($x[0])" $x[1] $x[2]; Revisar-Identidad "commit $($x[0])" $x[3] $x[4]
        Revisar-Texto "mensaje del commit $($x[0])" $x[5] $false $false
    }
}

switch ($Modo) {
    'Preparado' {
        Revisar-Objetos @(foreach ($l in ($utf8.GetString((Git 'ls-files -s -z')) -split "`0")) { if ($l -match '^\d+ ([0-9a-f]+) \d\t([\s\S]+)$') { , @($Matches[1], $Matches[2]) } }) $true
        if (!$enGitHub) { foreach ($v in 'GIT_AUTHOR_IDENT', 'GIT_COMMITTER_IDENT') {
            if ($utf8.GetString((Git "var $v")) -notmatch '^(.*) <(.*)> \d+') { throw 'No se pudo leer el autor.' }
            Revisar-Identidad 'este commit' $Matches[1] $Matches[2]
        } }
    }
    'Mensaje' {
        if ($Nombre) { Revisar-Nombre $Nombre }
        if ($Ruta) { Revisar-Bytes 'texto' ([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Ruta).ProviderPath)) $false } else { Revisar-Texto $(if ($Nombre) { $Nombre } else { 'texto' }) $Texto $false $false; Revisar-Programa $Nombre $Texto }
    }
    'Envio' {
        # Se revisa siempre toda la historia, no solo lo nuevo: es pequeña y así no depende de lo que git crea ya subido.
        while ($null -ne ($l = [Console]::In.ReadLine())) {
            $x = $l.Trim() -split ' '; if ($x.Count -ne 4) { throw 'No se entiende lo que se va a subir.' }
            Revisar-Texto 'nombre de la rama o etiqueta' $x[2] $true $false
            if ($x[1] -match '^0+$') { continue }
            if ($utf8.GetString((Git "cat-file -t $($x[1])")).Trim() -eq 'tag') { Revisar-Texto "etiqueta $($x[2])" $utf8.GetString((Git "cat-file tag $($x[1])")) $false $false }
            Revisar-Historia $x[1]
        }
    }
    'Historial' { Revisar-Historia $(if ($enGitHub) { 'HEAD' } else { '--branches --tags --remotes' }) }
    'Paquete' {
        $esperados = 'Pkdor Streaming Menu.exe', 'Pkdor Lanzador.exe', 'LEEME.txt', 'driver/LICENCIA-driver.txt', 'driver/MttVDD.cat', 'driver/MttVDD.dll', 'driver/MttVDD.inf', 'driver/mando/LICENCIA-mando.txt', 'driver/mando/ViGEmBus.cat', 'driver/mando/ViGEmBus.inf', 'driver/mando/ViGEmBus.sys' | ForEach-Object { "Pkdor Streaming Menu/$_" }
        $vistos = @{}
        $uno = { param($n, $b) $vistos[$n] = 1; if ($esperados -notcontains $n) { Anotar $n 'no debería ir en el paquete' }; Revisar-Texto "nombre de archivo $n" $n $true $false; Revisar-Bytes $n $b ($n -like '*.exe') }
        $r = (Resolve-Path -LiteralPath $Ruta).ProviderPath
        if (Test-Path -LiteralPath $r -PathType Container) {
            Get-ChildItem -LiteralPath $r -Recurse -File -Force | ForEach-Object { & $uno $_.FullName.Substring($r.TrimEnd('\').Length + 1).Replace('\', '/') ([IO.File]::ReadAllBytes($_.FullName)) }
        }
        else {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $z = [IO.Compression.ZipFile]::OpenRead($r)
            try {
                foreach ($e in $z.Entries) {
                    if ($e.FullName -match '[\\/]$') { continue }
                    $m = New-Object IO.MemoryStream; $s = $e.Open(); $s.CopyTo($m); $s.Dispose()
                    & $uno $e.FullName.Replace('\', '/') $m.ToArray()
                }
            }
            finally { $z.Dispose() }
        }
        foreach ($n in $esperados) { if (!$vistos[$n]) { Anotar $n 'falta en el paquete' } }
    }
}

if ($hallazgos.Count) {
    $hallazgos | Select-Object -First 40 | ForEach-Object { [Console]::Error.WriteLine("  $_") }
    [Console]::Error.WriteLine("BLOQUEADO: $($hallazgos.Count) posible(s) dato(s) privado(s). No se ha subido nada.")
    exit 1
}
Write-Output "Privacidad ($Modo): sin datos privados ni claves."
exit 0
