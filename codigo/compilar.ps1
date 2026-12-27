# Compila los dos programas con el compilador de Microsoft ya instalado.
# Con -Prueba <carpeta> crea ahi la version de comprobacion.
param([string]$Prueba, [string]$Destino = (Split-Path $PSScriptRoot), [string]$Version = (Get-Content "$PSScriptRoot\version.txt" -TotalCount 1).Trim())
$ErrorActionPreference = 'Stop'
$csc = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -all -products * -find '**\Roslyn\csc.exe' | Select-Object -First 1
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$refs = 'mscorlib.dll','System.Drawing.dll','System.Windows.Forms.dll','System.dll','System.Core.dll','System.Security.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','Microsoft.CSharp.dll','System.Xml.dll','System.Web.Extensions.dll','System.ServiceProcess.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\UIAutomationTypes.dll' | ForEach-Object { "/r:$fw\$_" }
$src = Get-ChildItem "$PSScriptRoot\base","$PSScriptRoot\modulos" -Filter *.cs | ForEach-Object FullName
$res = Get-ChildItem "$PSScriptRoot\base\*","$PSScriptRoot\modulos\*" -Include *.xaml | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
$res = @($res) + 'logo.png','logo.ico' | ForEach-Object { if ($_ -like '/resource:*') { $_ } else { "/resource:$PSScriptRoot\logo\$_,$_" } }
$com = '/nologo','/noconfig','/target:winexe','/platform:x64','/optimize+',"/win32icon:$PSScriptRoot\logo\logo.ico"
$ver = Join-Path ([IO.Path]::GetTempPath()) "pkdor-version-$([guid]::NewGuid()).cs"
if ($Version -notmatch '^(\d+)\.(\d+)(?:\.(\d+))?(?:-rc(\d+))?$') { throw "Version no valida: $Version" }
[IO.File]::WriteAllText($ver, "[assembly: System.Reflection.AssemblyVersion(`"$($Matches[1]).$($Matches[2]).$([int]$Matches[3]).$([int]$Matches[4])`")]")
try {
    if ($Prueba) { & $csc $com /define:PRUEBA "/out:$Prueba\prueba.exe" $refs $res $src $ver; exit $LASTEXITCODE }
    & $csc $com "/win32manifest:$PSScriptRoot\base\admin.manifest" "/out:$Destino\Pkdor Streaming Menu.exe" $refs $res $src $ver
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    & $csc $com "/out:$Destino\Pkdor Lanzador.exe" $refs "$PSScriptRoot\lanzador\Lanzador.cs" "$PSScriptRoot\base\Privacidad.cs" $ver
    exit $LASTEXITCODE
}
finally { Remove-Item -LiteralPath $ver }