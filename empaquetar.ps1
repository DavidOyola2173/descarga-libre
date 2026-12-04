param([string]$Oficial = (Join-Path $PSScriptRoot 'build\oficial'))
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$dist = Join-Path $raiz 'dist'
$app = Join-Path $raiz 'build\paquete\Descarga-Libre'
$binarios = Join-Path $app 'herramientas'
$avisos = Join-Path $app 'licencias'
$fuentes = Join-Path $app 'src'
$imagenes = Join-Path $raiz 'build\imagenes'
$logos = Join-Path $raiz 'src\logos'
New-Item -ItemType Directory -Force -Path $dist,$binarios,$avisos,$fuentes,$imagenes | Out-Null

Add-Type -AssemblyName PresentationCore,WindowsBase
$marcas = [ordered]@{ youtube = '#FF0033'; tiktok = '#161823'; vimeo = '#0076A8'; twitch = '#9146FF' }
$recursos = foreach ($marca in $marcas.Keys) {
    [xml]$svg = Get-Content -Raw -LiteralPath (Join-Path $logos "$marca.svg")
    $geometria = [Windows.Media.Geometry]::Parse('F1 ' + $svg.svg.path.d).Clone()
    $geometria.Transform = [Windows.Media.ScaleTransform]::new(4, 4)
    $pincel = [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($marcas[$marca]))
    $visual = [Windows.Media.DrawingVisual]::new()
    $dibujo = $visual.RenderOpen()
    try { $dibujo.DrawGeometry($pincel, $null, $geometria) } finally { $dibujo.Close() }
    $imagen = [Windows.Media.Imaging.RenderTargetBitmap]::new(96, 96, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $imagen.Render($visual)
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($imagen))
    $rutaImagen = Join-Path $imagenes "$marca.png"
    $archivo = [IO.File]::Create($rutaImagen)
    try { $png.Save($archivo) } finally { $archivo.Dispose() }
    "/resource:$rutaImagen,$marca.png"
}

$compilador = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$codigo = @(Get-ChildItem -LiteralPath (Join-Path $raiz 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$ejecutable = Join-Path $app 'DescargaLibre.exe'
$icono = Join-Path $raiz 'src\DescargaLibre.ico'
& $compilador /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll "/win32icon:$icono" "/out:$ejecutable" @recursos @codigo
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar Descarga Libre.' }

$node = Join-Path $Oficial 'node.exe'
$nodeEsperado = '58E74BF02FC5BBACC41DCB8BEF089961CD5BDDD37830B87784E4FC624D145D1F'
if ((Get-FileHash -LiteralPath $node).Hash -ne $nodeEsperado) { throw 'La suma SHA-256 de Node.js no coincide con la publicada.' }
Copy-Item -LiteralPath $node -Destination $binarios -Force
foreach ($nombre in 'yt-dlp','ffmpeg','ffprobe') {
    $origen = (Get-Command "$nombre.exe" -CommandType Application -ErrorAction Stop).Source
    Copy-Item -LiteralPath $origen -Destination $binarios -Force
}

$versionYt = & (Join-Path $binarios 'yt-dlp.exe') --version
$versionNode = & (Join-Path $binarios 'node.exe') --version
$origenFfmpeg = (Get-Command ffmpeg.exe -CommandType Application).Source
$licenciaFfmpeg = Join-Path (Split-Path (Split-Path $origenFfmpeg)) 'LICENSE.txt'
Copy-Item -LiteralPath $licenciaFfmpeg -Destination (Join-Path $avisos 'FFmpeg-GPL.txt') -Force
Copy-Item -LiteralPath $licenciaFfmpeg -Destination (Join-Path $app 'GPL-3.0.txt') -Force
Copy-Item -LiteralPath (Join-Path $Oficial 'Node-LICENSE.txt'),(Join-Path $Oficial 'yt-dlp-THIRD_PARTY_LICENSES.txt') -Destination $avisos -Force
Copy-Item -LiteralPath $codigo -Destination $fuentes -Force
Copy-Item -LiteralPath $icono -Destination $fuentes -Force
Copy-Item -LiteralPath $logos -Destination $fuentes -Recurse -Force
Copy-Item -LiteralPath (Join-Path $raiz 'LEEME.md'),$PSCommandPath -Destination $app -Force

$manifiesto = @(
    "yt-dlp $versionYt https://github.com/yt-dlp/yt-dlp/tree/$versionYt"
    "Node.js $versionNode https://github.com/nodejs/node/tree/$versionNode"
    "Node.js licencia https://github.com/nodejs/node/blob/$versionNode/LICENSE"
    "yt-dlp avisos https://github.com/yt-dlp/yt-dlp/releases/tag/$versionYt"
    'FFmpeg y ffprobe https://github.com/yt-dlp/FFmpeg-Builds'
    'FFmpeg revisión de este paquete https://github.com/FFmpeg/FFmpeg/tree/5d4d3bdc61'
    'Iconos de marcas https://github.com/simple-icons/simple-icons/tree/15.0.0 (CC0 1.0 para la colección; las marcas pertenecen a sus titulares)'
)
$manifiesto += & (Join-Path $binarios 'ffmpeg.exe') -version
$manifiesto += Get-ChildItem -LiteralPath $binarios -File | ForEach-Object {
    $hash = Get-FileHash -LiteralPath $_.FullName
    "$($hash.Hash)  $($_.Name)"
}
Set-Content -LiteralPath (Join-Path $avisos 'Componentes.txt') -Value $manifiesto -Encoding UTF8

$zip = Join-Path $dist 'Descarga-Libre-Windows-x64.zip'
Compress-Archive -LiteralPath $app -DestinationPath $zip -CompressionLevel Fastest -Force
Get-Item -LiteralPath $zip | Select-Object FullName,Length
