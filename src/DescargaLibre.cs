// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    internal static readonly string Carpeta = Path.GetDirectoryName(typeof(Program).Assembly.Location);

    [STAThread]
    private static int Main(string[] args)
    {
        if ((args.Length == 5 || args.Length == 6) && args[0] == "--prueba")
        {
            try
            {
                File.WriteAllText(args[4], Motor.Descargar(args[1], args[2], args[3], delegate { }, false, args.Length == 6 ? int.Parse(args[5], CultureInfo.InvariantCulture) : 0));
                return 0;
            }
            catch (Exception error)
            {
                File.WriteAllText(args[4], error.Message);
                return 1;
            }
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Ventana());
        return 0;
    }
}

internal static class Motor
{
    internal static readonly string[] Formatos = { "MP4", "MP3", "M4A", "WAV", "MKV" };
    internal static readonly int[] Alturas = { 0, 480, 720, 1080, 1440, 2160 };
    private static readonly int[] Tasas = { 0, 96, 128, 192, 256, 320 };
    private static readonly int[] Bits = { 0, 16, 24, 32 };
    internal static int[] Opciones(string formato)
    {
        if (formato == "WAV") return Bits;
        if (formato == "MP3" || formato == "M4A") return Tasas;
        return Alturas;
    }

    internal static string Descargar(string enlace, string formato, string destino, Action<int> progreso, bool ingles = false, int nivel = 0)
    {
        if (!Opciones(formato).Contains(nivel)) throw new ArgumentException(ingles ? "Invalid quality." : "Calidad no válida.");
        bool audioManual = nivel != 0 && (formato == "WAV" || formato == "MP3" || formato == "M4A");
        if (!audioManual) return Obtener(enlace, formato, destino, progreso, ingles, nivel, false);
        if (!Directory.Exists(destino)) throw new DirectoryNotFoundException(ingles ? "Select an existing folder." : "Selecciona una carpeta que exista.");
        var temporal = Path.Combine(destino, ".descarga-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporal);
        try
        {
            string original = Obtener(enlace, formato, temporal, progreso, ingles, 0, true);
            string extension = "." + formato.ToLowerInvariant();
            string nombre = Path.GetFileNameWithoutExtension(original) + " [" + nivel + (formato == "WAV" ? " bit]" : " kbps]") + extension;
            string final = Path.Combine(destino, nombre);
            if (File.Exists(final)) return final;
            string convertido = Path.Combine(temporal, Guid.NewGuid().ToString("N") + extension);
            string codec = formato == "WAV" ? "pcm_s" + nivel + "le" : formato == "MP3" ? "libmp3lame" : "aac";
            var opciones = new List<string> { "-nostdin", "-v", "error", "-i", original, "-map", "0:a:0", "-c:a", codec };
            if (formato != "WAV") opciones.AddRange(new[] { "-b:a", nivel + "k" });
            opciones.Add(convertido);
            using (var proceso = Process.Start(new ProcessStartInfo(Path.Combine(Componente.Ff.DirectorioActual(), "ffmpeg.exe"), string.Join(" ", opciones.Select(Citar))) {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
            }))
            {
                string error = proceso.StandardError.ReadToEnd();
                proceso.WaitForExit();
                if (proceso.ExitCode != 0) throw new IOException((ingles ? "Audio conversion failed. " : "Falló la conversión de audio. ") + error);
            }
            try { File.Move(convertido, final); }
            catch (IOException) { if (!File.Exists(final)) throw; }
            return final;
        }
        finally { Directory.Delete(temporal, true); }
    }

    private static string Obtener(string enlace, string formato, string destino, Action<int> progreso, bool ingles, int altura, bool audioOriginal)
    {
        var directorioYt = Componente.Yt.DirectorioActual();
        var directorioFf = Componente.Ff.DirectorioActual();
        var node = Path.Combine(Componente.Base, "node.exe");
        Uri uri;
        if (!Uri.TryCreate(enlace, UriKind.Absolute, out uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            throw new ArgumentException(ingles ? "Paste a valid link starting with https:// or http://." : "Pega un enlace válido que empiece por https:// o http://.");
        if (!Formatos.Contains(formato)) throw new ArgumentException(ingles ? "Select an available format." : "Selecciona un formato de la lista.");
        if (!Directory.Exists(destino)) throw new DirectoryNotFoundException(ingles ? "Select an existing folder." : "Selecciona una carpeta que exista.");
        var yt = Path.Combine(directorioYt, "yt-dlp.exe");
        foreach (var archivo in new[] { yt, Path.Combine(directorioFf, "ffmpeg.exe"), Path.Combine(directorioFf, "ffprobe.exe"), node })
            if (!File.Exists(archivo))
                throw new FileNotFoundException(string.Format(ingles ? "Missing {0}. Extract the entire ZIP." : "Falta {0}. Extrae la carpeta completa del ZIP.", Path.GetFileName(archivo)));

        bool limitar = altura > 0 && (formato == "MP4" || formato == "MKV");
        string filtro = limitar ? "[height<=" + altura.ToString(CultureInfo.InvariantCulture) + "]" : "";
        string seleccion = "bv*" + filtro + "+ba/b" + filtro;
        var argumentos = new List<string> {
            "--ignore-config", "--no-plugin-dirs", "--no-cache-dir", "--no-playlist", "--no-overwrites",
            "--windows-filenames", "--socket-timeout", "20", "--retries", "2", "--fragment-retries", "2",
            "--match-filter", "!is_live", "--ffmpeg-location", directorioFf,
            "--no-js-runtimes", "--js-runtimes", "node:" + node,
            "--encoding", "utf-8", "--newline", "--no-colors", "--progress", "--no-simulate",
            "--progress-template", "download:PROGRESO:%(progress._percent_str)s",
            "--print", "after_move:ARCHIVO:%(filepath)s",
            "-P", destino, "-o", "%(title).120B [%(id)s]" + (limitar ? " [%(height)sp]" : "") + ".%(ext)s"
        };
        if (formato == "MP4")
            argumentos.AddRange(new[] { "-f", seleccion, "-S", (limitar ? "height," : "") + "vcodec:h264,acodec:aac", "--merge-output-format", "mp4", "--recode-video", "mp4" });
        else if (formato == "MKV")
            argumentos.AddRange(new[] { "-f", seleccion, "--merge-output-format", "mkv", "--remux-video", "mkv" });
        else if (audioOriginal)
            argumentos.AddRange(new[] { "-f", "ba/b" });
        else
            argumentos.AddRange(new[] { "-f", "ba/b", "-x", "--audio-format", formato.ToLowerInvariant(), "--audio-quality", "0" });
        argumentos.AddRange(new[] { "--", enlace });

        using (var proceso = new Process())
        {
            proceso.StartInfo = new ProcessStartInfo {
                FileName = yt, Arguments = string.Join(" ", argumentos.Select(Citar)),
                WorkingDirectory = directorioYt, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
            };
            string archivoFinal = null;
            string errorFinal = null;
            proceso.OutputDataReceived += delegate(object sender, DataReceivedEventArgs evento) {
                string linea = evento.Data;
                if (linea == null) return;
                if (linea.StartsWith("ARCHIVO:", StringComparison.Ordinal)) archivoFinal = linea.Substring(8);
                if (!linea.StartsWith("PROGRESO:", StringComparison.Ordinal)) return;
                double porcentaje;
                if (double.TryParse(linea.Substring(9).Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out porcentaje))
                    progreso(Math.Max(0, Math.Min(100, (int)porcentaje)));
            };
            proceso.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs evento) {
                if (evento.Data != null && evento.Data.StartsWith("ERROR:", StringComparison.Ordinal)) errorFinal = evento.Data;
            };
            proceso.Start();
            proceso.BeginOutputReadLine();
            proceso.BeginErrorReadLine();
            proceso.WaitForExit();
            if (proceso.ExitCode != 0) throw new IOException((ingles ? "The platform or converter could not complete the download." : "La plataforma o el conversor no completó la descarga.") +
                (errorFinal == null ? "" : Environment.NewLine + errorFinal));
            if (archivoFinal == null || !File.Exists(archivoFinal) ||
                (!audioOriginal && !string.Equals(Path.GetExtension(archivoFinal), "." + formato, StringComparison.OrdinalIgnoreCase)))
                throw new IOException(ingles ? "No file was returned in the selected format. The link may point to a live stream." : "No se obtuvo un archivo en el formato elegido. El enlace puede ser de una transmisión en directo.");
            return archivoFinal;
        }
    }

    private static string Citar(string argumento)
    {
        // Windows duplica las barras que preceden a una comilla de cierre o escapada.
        return "\"" + System.Text.RegularExpressions.Regex.Replace(argumento, "(\\\\*)(\"|$)",
            coincidencia => coincidencia.Groups[1].Value + coincidencia.Groups[1].Value +
            (coincidencia.Groups[2].Value == "\"" ? "\\\"" : "")) + "\"";
    }
}

internal sealed partial class Ventana : Form
{
    private readonly TextBox enlaces = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly TextBox destino = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
    private readonly ComboBox formatos = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Left, Width = 130 };
    private readonly Button elegir = new Button { Text = "Elegir carpeta…", AutoSize = true };
    private readonly Button descargar = new Button { Text = "Descargar", Width = 144, Height = 38, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(17, 91, 74) };
    private readonly ProgressBar barra = new ProgressBar { Dock = DockStyle.Fill };
    private readonly Label estado = new Label { Dock = DockStyle.Fill, Text = "Listo para descargar.", AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private bool ocupado;

    internal Ventana()
    {
        Text = "Descarga Libre";
        Icon = Icon.ExtractAssociatedIcon(typeof(Ventana).Assembly.Location);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(640, 620);
        MinimumSize = new Size(500, 622);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.FromArgb(245, 248, 247);
        ForeColor = Color.FromArgb(22, 42, 37);
        var panel = inicio = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 15 };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (int altura in new[] { 46, 26, 0, 28, 34, 20, 26, 33, 26, 35, 12, 44, 14, 44, 46 })
            panel.RowStyles.Add(altura == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, altura));
        Controls.Add(panel);
        var encabezado = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        encabezado.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 46));
        encabezado.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var bandera = new PictureBox { Size = new Size(36, 36), Anchor = AnchorStyles.Left,
            SizeMode = PictureBoxSizeMode.Zoom, Image = Icon.ToBitmap(), TabStop = false };
        bandera.Disposed += delegate { bandera.Image.Dispose(); };
        encabezado.Controls.Add(bandera, 0, 0);
        encabezado.Controls.Add(new Label { Text = "Descarga Libre", Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, Font = new Font(Font.FontFamily, 23F, FontStyle.Bold) }, 1, 0);
        panel.Controls.Add(encabezado, 0, 0);
        panel.Controls.Add(Traducir(Etiqueta(""), "Ingresar enlaces a descargar (uno por línea):", "Enter links to download (one per line):"), 0, 1);
        panel.Controls.Add(enlaces, 0, 2);
        panel.Controls.Add(Traducir(Etiqueta(""), "Plataformas admitidas", "Supported platforms"), 0, 3);
        var plataformas = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(3, 2, 0, 0) };
        foreach (var nombre in new[] { "YouTube", "TikTok", "Vimeo", "Twitch" })
            plataformas.Controls.Add(Plataforma(nombre));
        panel.Controls.Add(plataformas, 0, 4);
        var masPlataformas = new LinkLabel {
            Text = "Ver más plataformas en yt-dlp", AutoSize = true, Margin = new Padding(3, 0, 0, 0),
            LinkColor = Color.FromArgb(17, 91, 74), TabStop = true
        };
        Traducir(masPlataformas, "Ver más plataformas en yt-dlp", "See more platforms on yt-dlp");
        masPlataformas.LinkClicked += delegate { Abrir("https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md"); };
        panel.Controls.Add(masPlataformas, 0, 5);
        var titulos = ColumnasFormato();
        var selectores = ColumnasFormato();
        var tituloCalidad = Traducir(Etiqueta(""), "Calidad", "Quality");
        titulos.Controls.Add(Traducir(Etiqueta(""), "Formato", "Format"), 0, 0);
        titulos.Controls.Add(tituloCalidad, 1, 0);
        selectores.Controls.Add(formatos, 0, 0);
        selectores.Controls.Add(calidad, 1, 0);
        panel.Controls.Add(titulos, 0, 6);
        panel.Controls.Add(selectores, 0, 7);
        EstilizarSelector(calidad);
        traducciones.Add(() => CargarCalidades(Math.Max(0, calidad.SelectedIndex)));
        formatos.SelectedIndexChanged += delegate { CargarCalidades(0); };
        panel.Controls.Add(Traducir(Etiqueta(""), "Carpeta de destino", "Destination folder"), 0, 8);
        var carpeta = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        carpeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        carpeta.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        carpeta.Controls.Add(destino, 0, 0);
        carpeta.Controls.Add(elegir, 1, 0);
        panel.Controls.Add(carpeta, 0, 9);
        panel.Controls.Add(descargar, 0, 11);
        panel.Controls.Add(barra, 0, 12);
        panel.Controls.Add(estado, 0, 13);
        Traducir(elegir, "Elegir carpeta…", "Choose folder…");
        Traducir(descargar, "Descargar", "Download");
        descargar.Tag = "primary";
        var navegacion = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        navegacion.Controls.Add(Boton("Configuración", "Settings", () => Mostrar(configuracion)));
        navegacion.Controls.Add(Boton("Acerca de", "About", () => Mostrar(acerca)));
        panel.Controls.Add(navegacion, 0, 14);
        CrearPantallas();
        AplicarPreferencias();
        Mostrar(inicio);
        formatos.Items.AddRange(Motor.Formatos);
        formatos.SelectedIndex = 0;
        var descargas = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        destino.Text = Directory.Exists(descargas) ? descargas : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        elegir.Click += delegate {
            using (var dialogo = new FolderBrowserDialog { Description = T("Elige dónde guardar las descargas", "Choose where to save downloads"), SelectedPath = destino.Text })
                if (dialogo.ShowDialog(this) == DialogResult.OK) destino.Text = dialogo.SelectedPath;
        };
        descargar.Click += Descargar;
        FormClosing += delegate(object sender, FormClosingEventArgs evento) {
            if ((ocupado || instalando) && evento.CloseReason == CloseReason.UserClosing) evento.Cancel = true;
        };
    }

    private readonly ComboBox calidad = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };

    private void CargarCalidades(int indice)
    {
        string formato = formatos.SelectedItem as string;
        calidad.Items.Clear();
        foreach (int nivel in Motor.Opciones(formato))
        {
            if (nivel == 0) calidad.Items.Add(T("Automática", "Automatic"));
            else if (formato == "WAV") calidad.Items.Add(nivel + " bits");
            else if (formato == "MP3" || formato == "M4A") calidad.Items.Add(nivel + " kb/s");
            else calidad.Items.Add(T("Hasta ", "Up to ") + nivel + "p" + (nivel == 2160 ? " (4K)" : ""));
        }
        calidad.SelectedIndex = indice;
    }

    private static TableLayoutPanel ColumnasFormato()
    {
        var fila = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        fila.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 151));
        fila.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return fila;
    }

    private static Label Etiqueta(string texto)
    {
        return new Label { Text = texto, Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft };
    }

    private static Control Plataforma(string nombre)
    {
        var ficha = new FlowLayoutPanel {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
            Tag = "badge", BackColor = Color.White, Padding = new Padding(7, 3, 8, 3), Margin = new Padding(0, 2, 7, 0)
        };
        var icono = new PictureBox { Size = new Size(18, 18), Margin = new Padding(0, 1, 5, 0), SizeMode = PictureBoxSizeMode.Zoom };
        using (var recurso = typeof(Ventana).Assembly.GetManifestResourceStream(nombre.ToLowerInvariant() + ".png"))
        {
            if (recurso != null)
                using (var imagen = Image.FromStream(recurso)) icono.Image = new Bitmap(imagen);
        }
        icono.Disposed += delegate { if (icono.Image != null) icono.Image.Dispose(); };
        ficha.Controls.Add(icono);
        ficha.Controls.Add(new Label { Text = nombre, AutoSize = true, Margin = Padding.Empty });
        return ficha;
    }

    private async void Descargar(object sender, EventArgs evento)
    {
        var lista = enlaces.Lines.Select(linea => linea.Trim()).Where(linea => linea.Length > 0).Distinct().ToArray();
        if (lista.Length == 0)
        {
            estado.Text = T("Pega al menos un enlace.", "Paste at least one link.");
            enlaces.Focus();
            return;
        }
        ocupado = true;
        inicio.GetControlFromPosition(0, 14).Enabled = false;
        descargar.Enabled = elegir.Enabled = enlaces.Enabled = formatos.Enabled = false;
        var carpeta = destino.Text;
        var formato = formatos.SelectedItem.ToString();
        int nivel = Motor.Opciones(formato)[calidad.SelectedIndex];
        calidad.Enabled = false;
        var fallos = new List<string>();
        try
        {
            for (int i = 0; i < lista.Length; i++)
            {
                int numero = i + 1;
                string enlace = lista[i];
                string mensaje = string.Format(T("Archivo {0} de {1}", "File {0} of {1}"), numero, lista.Length);
                barra.Value = 0;
                estado.Text = mensaje + T(" · preparando…", " · preparing…");
                IProgress<int> progreso = new Progress<int>(valor => {
                    barra.Value = valor;
                    estado.Text = mensaje + (valor == 100 ? T(" · procesando…", " · processing…") : T(" · descargando…", " · downloading…"));
                });
                try { await Task.Run(() => Motor.Descargar(enlace, formato, carpeta, progreso.Report, preferencias.Ingles, nivel)); }
                catch (Exception error) { fallos.Add(string.Format(T("Enlace {0}: {1}", "Link {0}: {1}"), numero, error.Message)); }
            }
            barra.Value = fallos.Count == 0 ? 100 : 0;
            estado.Text = string.Format(T("{0} de {1} archivos listos.", "{0} of {1} files ready."), lista.Length - fallos.Count, lista.Length);
            if (fallos.Count > 0)
                MessageBox.Show(this, string.Join(Environment.NewLine + Environment.NewLine, fallos.Take(6)) +
                    (fallos.Count > 6 ? T("\n\nHay más enlaces con errores.", "\n\nMore links failed.") : ""), T("Descargas incompletas", "Incomplete downloads"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            ocupado = false;
            calidad.Enabled = true;
            inicio.GetControlFromPosition(0, 14).Enabled = true;
            descargar.Enabled = elegir.Enabled = enlaces.Enabled = formatos.Enabled = true;
        }
    }
}
