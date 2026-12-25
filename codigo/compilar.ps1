# Compila los dos programas con el compilador de Microsoft ya instalado.
# Con -Prueba <carpeta> crea ahi la version de comprobacion.
param([string]$Prueba, [string]$Destino = (Split-Path $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$csc = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -all -products * -find '**\Roslyn\csc.exe' | Select-Object -First 1
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$refs = 'mscorlib.dll','System.dll','System.Core.dll','Microsoft.CSharp.dll','System.Xml.dll','System.Web.Extensions.dll','System.ServiceProcess.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll' | ForEach-Object { "/r:$fw\$_" }
$src = Get-ChildItem "$PSScriptRoot\base","$PSScriptRoot\modulos" -Filter *.cs | ForEach-Object FullName
$res = Get-ChildItem "$PSScriptRoot\base","$PSScriptRoot\modulos" -Filter *.xaml | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
$com = '/nologo','/noconfig','/target:winexe','/platform:x64','/optimize+'
if ($Prueba) { & $csc $com /define:PRUEBA "/out:$Prueba\prueba.exe" $refs $res $src; exit $LASTEXITCODE }
& $csc $com "/win32manifest:$PSScriptRoot\base\admin.manifest" "/out:$Destino\Pkdor Streaming Menu.exe" $refs $res $src
if ($LASTEXITCODE) { exit $LASTEXITCODE }
& $csc $com "/out:$Destino\Pkdor Lanzador.exe" $refs "$PSScriptRoot\lanzador\Lanzador.cs"
exit $LASTEXITCODE
