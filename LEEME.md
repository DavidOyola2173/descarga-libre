# Descarga Libre

Primera versión portátil para Windows de 64 bits. Extrae el ZIP completo y abre `DescargaLibre.exe`. Pega un enlace por línea, elige MP4, MP3, M4A, WAV o MKV, selecciona la carpeta de destino y pulsa **Descargar**.

El ZIP incluye yt-dlp, FFmpeg, ffprobe y Node.js. La aplicación usa el .NET Framework incluido en Windows 11 y requiere conexión a internet para descargar. Procesa enlaces individuales de YouTube y de otros sitios compatibles con yt-dlp.

En **Configuración** puedes cambiar entre español e inglés, elegir el tema claro u oscuro, consultar actualizaciones de yt-dlp y FFmpeg y activar avisos al iniciar. Para instalar una actualización, pulsa **Actualizar** en la fila del componente. El programa verifica el tamaño y la suma SHA-256 publicada por GitHub antes de activar la nueva versión. FFmpeg y ffprobe se actualizan juntos. Conserva la carpeta completa para llevar contigo tus preferencias y actualizaciones.

## Código fuente

El código de la aplicación está en `src`, bajo GPL-3.0-or-later. `empaquetar.ps1` es el script para desarrolladores. Compila con el compilador de .NET Framework de Windows y usa yt-dlp y FFmpeg del entorno de desarrollo. El script espera la distribución de FFmpeg de yt-dlp con `LICENSE.txt` junto a su carpeta `bin`.

Coloca estos archivos en `build/oficial` o indica la carpeta con `-Oficial`.

- [`node.exe` de Node.js 24.14.1 para Windows x64](https://nodejs.org/dist/v24.14.1/win-x64/node.exe).
- [Licencia de Node.js 24.14.1](https://raw.githubusercontent.com/nodejs/node/v24.14.1/LICENSE), guardada como `Node-LICENSE.txt`.
- [Avisos de terceros de yt-dlp 2026.11.23](https://raw.githubusercontent.com/yt-dlp/yt-dlp/2026.11.23/THIRD_PARTY_LICENSES.txt), guardados como `yt-dlp-THIRD_PARTY_LICENSES.txt`.

El paquete de prueba incluye un registro de versiones, fuentes y sumas SHA-256 en `licencias/Componentes.txt`. Antes de una distribución pública, completa y verifica los avisos de terceros y la disponibilidad de las fuentes correspondientes a los binarios distribuidos.
