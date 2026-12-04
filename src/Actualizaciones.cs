// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal sealed class Preferencias
{
    private static readonly string Ruta = Path.Combine(Program.Carpeta, "preferencias.json");
    public bool Ingles { get; set; }
    public bool Oscuro { get; set; }
    public bool Avisar { get; set; }

    internal static Preferencias Leer()
    {
        try { if (File.Exists(Ruta)) return new JavaScriptSerializer().Deserialize<Preferencias>(File.ReadAllText(Ruta)) ?? new Preferencias(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        return new Preferencias();
    }

    internal void Guardar() { Escribir(Ruta, new JavaScriptSerializer().Serialize(this)); }

    internal static void Escribir(string ruta, string contenido)
    {
        var temporal = ruta + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporal, contenido);
            if (File.Exists(ruta)) File.Replace(temporal, ruta, null);
            else File.Move(temporal, ruta);
        }
        finally { if (File.Exists(temporal)) File.Delete(temporal); }
    }
}

internal sealed class Componente
{
    internal static readonly Componente Yt = new Componente("yt-dlp", "yt-dlp/yt-dlp", "yt-dlp.exe", false);
    internal static readonly Componente Ff = new Componente("FFmpeg", "yt-dlp/FFmpeg-Builds", "ffmpeg-master-latest-win64-gpl.zip", true);
    internal static readonly string Base = Path.Combine(Program.Carpeta, "herramientas");
    internal readonly string Nombre;
    internal readonly string Repositorio;
    internal readonly string Recurso;
    internal readonly bool EsFfmpeg;
    private string Almacen { get { return Path.Combine(Base, Nombre + "-actualizaciones"); } }

    private Componente(string nombre, string repositorio, string recurso, bool esFfmpeg)
    {
        Nombre = nombre;
        Repositorio = repositorio;
        Recurso = recurso;
        EsFfmpeg = esFfmpeg;
    }

    internal string DirectorioActual()
    {
        string id;
        return DirectorioActual(out id);
    }

    private string DirectorioActual(out string id)
    {
        id = null;
        var indice = Path.Combine(Almacen, "activo.txt");
        if (!File.Exists(indice)) return Base;
        string valor = File.ReadAllText(indice).Trim();
        if (!Regex.IsMatch(valor, @"\A[0-9]+\z")) return Base;
        string candidato = Path.Combine(Almacen, valor);
        if (!File.Exists(Path.Combine(candidato, EsFfmpeg ? "ffmpeg.exe" : "yt-dlp.exe")) ||
            (EsFfmpeg && !File.Exists(Path.Combine(candidato, "ffprobe.exe")))) return Base;
        id = valor;
        return candidato;
    }

    internal string VersionActual()
    {
        return LeerVersion(Path.Combine(DirectorioActual(), EsFfmpeg ? "ffmpeg.exe" : "yt-dlp.exe"), EsFfmpeg ? "-version" : "--version");
    }

    internal Publicacion Buscar()
    {
        var solicitud = Solicitud(new Uri("https://api.github.com/repos/" + Repositorio + "/releases/latest"));
        solicitud.Accept = "application/vnd.github+json";
        Release datos;
        using (var respuesta = solicitud.GetResponse())
        using (var lector = new StreamReader(respuesta.GetResponseStream()))
            datos = new JavaScriptSerializer().Deserialize<Release>(lector.ReadToEnd());

        var activo = datos.assets.SingleOrDefault(item => item.name == Recurso);
        Uri enlace;
        if (activo == null || activo.id <= 0 || activo.size <= 0 || activo.size > 600L * 1024 * 1024 ||
            !Regex.IsMatch(activo.digest ?? "", @"\Asha256:[0-9a-fA-F]{64}\z") ||
            !Uri.TryCreate(activo.browser_download_url, UriKind.Absolute, out enlace) || enlace.Scheme != "https" ||
            enlace.Host != "github.com" || !enlace.AbsolutePath.StartsWith("/" + Repositorio + "/releases/download/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Missing or invalid release asset metadata.");

        string instalado = VersionActual();
        string id;
        DirectorioActual(out id);
        string remoto = EsFfmpeg ? datos.name : datos.tag_name;
        string idRemoto = activo.id.ToString(CultureInfo.InvariantCulture);
        bool disponible = id != idRemoto;
        if (EsFfmpeg)
        {
            var fechaActual = Regex.Match(instalado, @"-(20\d{6})(?:\b|-)" );
            var fechaRemota = Regex.Match(remoto ?? "", @"20\d{2}-\d{2}-\d{2}");
            if (fechaActual.Success && fechaRemota.Success)
                disponible &= string.CompareOrdinal(fechaActual.Groups[1].Value, fechaRemota.Value.Replace("-", "")) <= 0;
        }
        else
        {
            Version local, nueva;
            if (!Version.TryParse(instalado, out local) || !Version.TryParse(remoto, out nueva))
                throw new InvalidDataException("Invalid yt-dlp version metadata.");
            disponible &= nueva > local;
        }
        return new Publicacion(this, instalado, remoto, disponible, idRemoto, activo.digest.Substring(7), enlace, activo.size);
    }

    internal void Instalar(Publicacion publicacion, Action<int> progreso)
    {
        if (publicacion.Componente != this || !publicacion.Disponible) throw new InvalidOperationException();
        Directory.CreateDirectory(Almacen);
        string temporal = Path.Combine(Almacen, "preparando-" + Guid.NewGuid().ToString("N"));
        string version = Path.Combine(Almacen, publicacion.Id);
        Directory.CreateDirectory(temporal);
        try
        {
            string descargado = Path.Combine(temporal, Recurso);
            Descargar(publicacion, descargado, progreso);
            if (EsFfmpeg)
            {
                using (var zip = ZipFile.OpenRead(descargado))
                {
                    foreach (var nombre in new[] { "ffmpeg.exe", "ffprobe.exe" })
                    {
                        var entrada = zip.Entries.Single(item => Regex.IsMatch(item.FullName.Replace('\\', '/'), @"\A[^/]+/bin/" + Regex.Escape(nombre) + @"\z"));
                        if (entrada.Length <= 0 || entrada.Length > 400L * 1024 * 1024) throw new InvalidDataException();
                        entrada.ExtractToFile(Path.Combine(temporal, nombre));
                    }
                    var licencia = zip.Entries.FirstOrDefault(item => Regex.IsMatch(item.FullName.Replace('\\', '/'), @"\A[^/]+/LICENSE\.txt\z"));
                    if (licencia != null && licencia.Length < 1024 * 1024) licencia.ExtractToFile(Path.Combine(temporal, "LICENSE.txt"));
                }
                File.Delete(descargado);
                if (!LeerVersion(Path.Combine(temporal, "ffmpeg.exe"), "-version").StartsWith("ffmpeg version ", StringComparison.Ordinal) ||
                    !LeerVersion(Path.Combine(temporal, "ffprobe.exe"), "-version").StartsWith("ffprobe version ", StringComparison.Ordinal))
                    throw new InvalidDataException();
            }
            else if (LeerVersion(descargado, "--version") != publicacion.Remota) throw new InvalidDataException();

            try { Directory.Move(temporal, version); }
            catch (IOException) { if (!Directory.Exists(version)) throw; }
            Preferencias.Escribir(Path.Combine(Almacen, "activo.txt"), publicacion.Id);
        }
        finally { if (Directory.Exists(temporal)) Directory.Delete(temporal, true); }
    }

    private static HttpWebRequest Solicitud(Uri uri)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var solicitud = (HttpWebRequest)WebRequest.Create(uri);
        solicitud.UserAgent = "Descarga-Libre";
        solicitud.Timeout = 20000;
        solicitud.ReadWriteTimeout = 30000;
        return solicitud;
    }

    private static void Descargar(Publicacion publicacion, string archivo, Action<int> progreso)
    {
        using (var respuesta = Solicitud(publicacion.Url).GetResponse())
        using (var entrada = respuesta.GetResponseStream())
        using (var salida = File.Create(archivo))
        using (var sha = SHA256.Create())
        {
            var buffer = new byte[65536];
            long total = 0;
            int anterior = -1;
            int cantidad;
            while ((cantidad = entrada.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += cantidad;
                if (total > publicacion.Tamano) throw new InvalidDataException();
                salida.Write(buffer, 0, cantidad);
                sha.TransformBlock(buffer, 0, cantidad, buffer, 0);
                int porcentaje = (int)(100 * total / publicacion.Tamano);
                if (porcentaje != anterior) progreso(porcentaje);
                anterior = porcentaje;
            }
            sha.TransformFinalBlock(new byte[0], 0, 0);
            if (total != publicacion.Tamano || !string.Equals(BitConverter.ToString(sha.Hash).Replace("-", ""), publicacion.Sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SHA-256 verification failed.");
        }
    }

    private static string LeerVersion(string ruta, string argumento)
    {
        using (var proc = Process.Start(new ProcessStartInfo(ruta, argumento) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        }))
        {
            var salida = proc.StandardOutput.ReadToEndAsync();
            var errores = proc.StandardError.ReadToEndAsync();
            if (!proc.WaitForExit(12000)) { proc.Kill(); throw new TimeoutException(); }
            var primera = salida.GetAwaiter().GetResult().Split('\n')[0].Trim();
            errores.GetAwaiter().GetResult();
            if (proc.ExitCode != 0 || primera.Length == 0) throw new InvalidDataException();
            return primera;
        }
    }

    private sealed class Release
    {
        public string name { get; set; }
        public string tag_name { get; set; }
        public Asset[] assets { get; set; }
    }

    private sealed class Asset
    {
        public long id { get; set; }
        public string name { get; set; }
        public long size { get; set; }
        public string digest { get; set; }
        public string browser_download_url { get; set; }
    }
}

internal sealed class Publicacion
{
    internal readonly Componente Componente;
    internal readonly string Local, Remota, Id, Sha;
    internal readonly bool Disponible;
    internal readonly Uri Url;
    internal readonly long Tamano;

    internal Publicacion(Componente componente, string local, string remota, bool disponible, string id, string sha, Uri url, long tamano)
    {
        Componente = componente; Local = local; Remota = remota; Disponible = disponible;
        Id = id; Sha = sha; Url = url; Tamano = tamano;
    }
}
