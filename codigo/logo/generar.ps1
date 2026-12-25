# Dibuja el logo y crea logo.png (256) y logo.ico. Solo hace falta ejecutarlo si cambia el diseno.
# Diseno propio: yelmo con cuernos, visor en forma de "play" y ondas de transmision.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$def = @'
<LinearGradientBrush x:Key="F" StartPoint="0,0" EndPoint="1,1"><GradientStop Color="#134A5C" Offset="0"/><GradientStop Color="#0B2234" Offset=".6"/><GradientStop Color="#132A52" Offset="1"/></LinearGradientBrush>
<LinearGradientBrush x:Key="M" StartPoint=".2,0" EndPoint=".8,1"><GradientStop Color="#A9B4FF" Offset="0"/><GradientStop Color="#6168DE" Offset=".45"/><GradientStop Color="#2E3187" Offset="1"/></LinearGradientBrush>
<LinearGradientBrush x:Key="C" StartPoint="0,0" EndPoint="0,1"><GradientStop Color="#F4F8FF" Offset="0"/><GradientStop Color="#9FB2D6" Offset="1"/></LinearGradientBrush>
<RadialGradientBrush x:Key="L"><GradientStop Color="#CC5FE0D3" Offset="0"/><GradientStop Color="#005FE0D3" Offset="1"/></RadialGradientBrush>
'@
$fondo = '<Border Width="256" Height="256" CornerRadius="56" Background="{StaticResource F}" BorderBrush="#40FFFFFF" BorderThickness="3"/>'
$grande = @'
<Canvas Canvas.Top="6">
<Path Fill="{StaticResource C}" Data="M72,112 C40,104 22,74 34,34 C46,62 64,76 92,80 Z M184,112 C216,104 234,74 222,34 C210,62 192,76 164,80 Z"/>
<Path Fill="{StaticResource M}" Data="M128,66 C170,66 196,92 196,130 L194,164 L162,212 L128,226 L94,212 L62,164 L60,130 C60,92 86,66 128,66 Z"/>
<Path Fill="#33FFFFFF" Data="M128,66 C86,66 60,92 60,130 L60.6,142 C74,104 98,84 128,82 Z"/><Path Fill="#40101440" Data="M120,66 L136,66 L132,112 L124,112 Z"/>
<Path Fill="#07131F" Data="M74,122 C108,112 148,112 182,122 L176,158 L146,166 L128,172 L110,166 L80,158 Z"/><Ellipse Canvas.Left="84" Canvas.Top="98" Width="88" Height="88" Fill="{StaticResource L}"/>
<Path Fill="#5FE0D3" Stroke="#5FE0D3" StrokeThickness="6" StrokeLineJoin="Round" Data="M115,123 L148,142 L115,161 Z"/>
<Path Stroke="#66070F2A" StrokeThickness="6" StrokeStartLineCap="Round" StrokeEndLineCap="Round" Data="M112,186 L112,200 M128,190 L128,208 M144,186 L144,200"/>
<Path Stroke="#5FE0D3" StrokeThickness="9" StrokeStartLineCap="Round" StrokeEndLineCap="Round" Data="M106,48 A31,31 0 0 1 150,48"/><Path Stroke="#5FE0D3" Opacity=".6" StrokeThickness="9" StrokeStartLineCap="Round" StrokeEndLineCap="Round" Data="M90,31 A54,54 0 0 1 166,31"/>
</Canvas>
'@
$pequeno = @'
<Canvas Canvas.Left="-19" Canvas.Top="-22"><Canvas.RenderTransform><ScaleTransform ScaleX="1.15" ScaleY="1.15"/></Canvas.RenderTransform>
<Path Fill="#5FE0D3" Data="F0 M72,112 C40,104 22,74 34,34 C46,62 64,76 92,80 C102,71 114,66 128,66 C142,66 154,71 164,80 C192,76 210,62 222,34 C234,74 216,104 194,112 C196,118 196,124 196,130 L194,164 L162,212 L128,226 L94,212 L62,164 L60,130 C60,124 60,118 62,112 Z M74,122 L80,158 L110,166 L128,172 L146,166 L176,158 L182,122 C148,112 108,112 74,122 Z"/>
<Path Fill="#5FE0D3" Stroke="#5FE0D3" StrokeThickness="6" StrokeLineJoin="Round" Data="M116,125 L146,142 L116,159 Z"/></Canvas>
'@
function Get-Png([string]$Dibujo, [int]$Lado) {
    $x = "<Viewbox xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Width='$Lado' Height='$Lado'><Canvas Width='256' Height='256'><Canvas.Resources>$def</Canvas.Resources>$fondo$Dibujo</Canvas></Viewbox>"
    $e = [Windows.Markup.XamlReader]::Parse($x); $s = New-Object Windows.Size $Lado, $Lado; $e.Measure($s); $e.Arrange((New-Object Windows.Rect $s)); $e.UpdateLayout()
    $r = New-Object Windows.Media.Imaging.RenderTargetBitmap $Lado, $Lado, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $r.Render($e)
    $p = New-Object Windows.Media.Imaging.PngBitmapEncoder; $p.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r)); $m = New-Object IO.MemoryStream; $p.Save($m); , $m.ToArray()
}
[IO.File]::WriteAllBytes("$PSScriptRoot\logo.png", (Get-Png $grande 256))
$lados = 16, 20, 24, 32, 40, 48, 64, 128, 256; $img = @(); foreach ($l in $lados) { $img += , (Get-Png $(if ($l -le 24) { $pequeno } else { $grande }) $l) }
$f = [IO.File]::Create("$PSScriptRoot\logo.ico"); $w = New-Object IO.BinaryWriter $f; $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$lados.Count); $pos = 6 + 16 * $lados.Count
for ($i = 0; $i -lt $lados.Count; $i++) { $b = [byte]($lados[$i] % 256); $w.Write($b); $w.Write($b); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$img[$i].Length); $w.Write([uint32]$pos); $pos += $img[$i].Length }
foreach ($b in $img) { $w.Write([byte[]]$b) }; $w.Close()
