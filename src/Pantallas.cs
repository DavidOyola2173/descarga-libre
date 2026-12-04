// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class Ventana
{
    private readonly Preferencias preferencias = Preferencias.Leer();
    private readonly List<Action> traducciones = new List<Action>();
    private readonly List<FilaActualizacion> filas = new List<FilaActualizacion>();
    private TableLayoutPanel inicio, configuracion, acerca;
    private Button buscar;
    private ProgressBar avance;
    private Label estadoActualizacion;
    private bool comprobando, instalando;

    private string T(string es, string en) { return preferencias.Ingles ? en : es; }

    private Control Traducir(Control control, string es, string en)
    {
        traducciones.Add(() => control.Text = T(es, en));
        control.Text = T(es, en);
        return control;
    }

    private Button Boton(string es, string en, Action accion)
    {
        var boton = new Button { AutoSize = true, MinimumSize = new Size(0, 32), Padding = new Padding(8, 0, 8, 0), FlatStyle = FlatStyle.Flat };
        Traducir(boton, es, en);
        boton.Click += delegate { accion(); };
        return boton;
    }

    private void Abrir(string ruta)
    {
        try { Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, T("Windows no pudo abrir el enlace o archivo.", "Windows could not open the link or file."), Text);
        }
    }

    private void Mostrar(TableLayoutPanel pantalla)
    {
        inicio.Visible = inicio == pantalla;
        configuracion.Visible = configuracion == pantalla;
        acerca.Visible = acerca == pantalla;
        pantalla.BringToFront();
    }

    private TableLayoutPanel Pantalla(string es, string en)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(24), ColumnCount = 1, Visible = false };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(Boton("← Volver", "← Back", () => Mostrar(inicio)));
        var titulo = Texto(panel, es, en);
        titulo.Font = new Font(Font.FontFamily, 23F, FontStyle.Bold);
        Controls.Add(panel);
        return panel;
    }

    private Label Texto(TableLayoutPanel panel, string es, string en, bool encabezado = false)
    {
        var etiqueta = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, encabezado ? 13 : 5, 3, 5) };
        if (encabezado) etiqueta.Font = new Font(Font, FontStyle.Bold);
        panel.Controls.Add(Traducir(etiqueta, es, en));
        return etiqueta;
    }

    private void CrearPantallas()
    {
        configuracion = Pantalla("Configuración", "Settings");
        Texto(configuracion, "Idioma", "Language", true);
        var idioma = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        EstilizarSelector(idioma);
        idioma.Items.AddRange(new[] { "Español", "English" });
        idioma.SelectedIndex = preferencias.Ingles ? 1 : 0;
        configuracion.Controls.Add(idioma);

        Texto(configuracion, "Apariencia", "Appearance", true);
        var tema = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
        EstilizarSelector(tema);
        EstilizarSelector(formatos);
        traducciones.Add(() => {
            tema.Items.Clear();
            tema.Items.AddRange(new[] { T("Claro", "Light"), T("Oscuro", "Dark") });
            tema.SelectedIndex = preferencias.Oscuro ? 1 : 0;
        });
        configuracion.Controls.Add(tema);

        Texto(configuracion, "Actualizaciones", "Updates", true);
        var aviso = new CheckBox { AutoSize = true, Checked = preferencias.Avisar };
        configuracion.Controls.Add(Traducir(aviso, "Avisarme al iniciar si hay actualizaciones", "Notify me about updates on startup"));
        buscar = Boton("Buscar actualizaciones", "Check for updates", async () => await Comprobar(false));
        configuracion.Controls.Add(buscar);
        foreach (var componente in new[] { Componente.Yt, Componente.Ff })
        {
            var fila = new FilaActualizacion { Componente = componente, Estado = new Label { AutoSize = true, Dock = DockStyle.Fill } };
            fila.Instalar = Boton("Actualizar", "Update", async () => await Instalar(fila));
            var tabla = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(3, 1, 3, 1) };
            tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tabla.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            fila.Estado.TextAlign = ContentAlignment.MiddleLeft;
            tabla.Controls.Add(fila.Estado, 0, 0);
            tabla.Controls.Add(fila.Instalar, 1, 0);
            configuracion.Controls.Add(tabla);
            filas.Add(fila);
        }
        avance = new ProgressBar { Dock = DockStyle.Fill, Height = 12, Visible = false };
        configuracion.Controls.Add(avance);
        estadoActualizacion = Texto(configuracion, "Las actualizaciones se descargan de GitHub y se verifica su SHA-256.", "Updates come from GitHub and are verified with SHA-256.");

        acerca = Pantalla("Acerca de", "About");
        Texto(acerca, "Descarga Libre", "Descarga Libre", true);
        Texto(acerca, "Aplicación portátil para guardar videos y audio desde enlaces. Su código fuente está incluido en la carpeta src del paquete.",
            "A portable app for saving video and audio from links. Its source code is included in the package’s src folder.");
        Texto(acerca, "Software libre · GPL-3.0 o posterior", "Free software · GPL-3.0 or later", true);
        Texto(acerca, "Puedes usar, estudiar, modificar y compartir la aplicación, incluso con fines comerciales, bajo los términos de la GPL. Los componentes de terceros conservan sus propias licencias.",
            "You can use, study, modify, and share the app, including commercially, under the GPL. Third-party components retain their own licenses.");
        Texto(acerca, "Cómo funciona", "How it works", true);
        Texto(acerca, "La interfaz usa C# y Windows Forms. yt-dlp obtiene el contenido del sitio, FFmpeg une o convierte las pistas y Node.js ayuda a yt-dlp a procesar los desafíos de JavaScript de YouTube.",
            "The interface uses C# and Windows Forms. yt-dlp retrieves media, FFmpeg merges or converts tracks, and Node.js helps yt-dlp handle YouTube’s JavaScript challenges.");
        Texto(acerca, "Tus descargas se guardan en la carpeta que elijas. La aplicación se conecta a las plataformas que indiques y consulta GitHub cuando buscas actualizaciones o activas los avisos al iniciar.",
            "Downloads are saved to your chosen folder. The app connects to the sites you enter and queries GitHub when you check for updates or enable startup notifications.");
        var enlacesAcerca = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        enlacesAcerca.Controls.Add(Boton("Ver licencia GPL", "View GPL license", () => Abrir(Path.Combine(Program.Carpeta, "GPL-3.0.txt"))));
        enlacesAcerca.Controls.Add(Boton("Ver código fuente", "View source code", () => Abrir(Path.Combine(Program.Carpeta, "src"))));
        acerca.Controls.Add(enlacesAcerca);

        idioma.SelectedIndexChanged += delegate {
            preferencias.Ingles = idioma.SelectedIndex == 1;
            AplicarPreferencias();
            GuardarPreferencias();
        };
        tema.SelectionChangeCommitted += delegate {
            preferencias.Oscuro = tema.SelectedIndex == 1;
            AplicarPreferencias();
            GuardarPreferencias();
        };
        aviso.CheckedChanged += delegate { preferencias.Avisar = aviso.Checked; GuardarPreferencias(); };
        Shown += async delegate { if (preferencias.Avisar) await Comprobar(true); };
    }

    private void GuardarPreferencias()
    {
        try { preferencias.Guardar(); }
        catch (IOException) { AvisarPreferencias(); }
        catch (UnauthorizedAccessException) { AvisarPreferencias(); }
    }

    private void AvisarPreferencias()
    {
        MessageBox.Show(this, T("No se pudieron guardar las preferencias junto al ejecutable. Los cambios se aplican a esta sesión.",
            "Preferences could not be saved next to the executable. Changes apply to this session."), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void AplicarPreferencias()
    {
        SuspendLayout();
        try
        {
            foreach (var traducir in traducciones) traducir();
            AplicarTema(this, false);
            estado.Text = T("Listo para descargar.", "Ready to download.");
            ActualizarFilas();
        }
        finally { ResumeLayout(true); }
    }

    private void AplicarTema(Control control, bool ficha)
    {
        ficha |= Equals(control.Tag, "badge");
        bool oscuro = preferencias.Oscuro && !ficha;
        var fondo = oscuro ? Color.FromArgb(23, 32, 30) : Color.FromArgb(245, 248, 247);
        var superficie = oscuro ? Color.FromArgb(39, 54, 50) : Color.White;
        var texto = oscuro ? Color.FromArgb(232, 244, 239) : Color.FromArgb(22, 42, 37);
        var colorAccion = oscuro ? Color.FromArgb(24, 108, 86) : Color.FromArgb(17, 91, 74);
        control.BackColor = ficha || control is TextBoxBase || control is ComboBox || control is Button ? superficie : fondo;
        control.ForeColor = texto;
        var boton = control as Button;
        if (boton != null)
        {
            boton.UseVisualStyleBackColor = false;
            boton.FlatStyle = FlatStyle.Flat;
            boton.FlatAppearance.BorderColor = oscuro ? Color.FromArgb(89, 116, 108) : Color.FromArgb(170, 191, 183);
            if (Equals(boton.Tag, "primary")) { boton.BackColor = colorAccion; boton.ForeColor = Color.White; boton.FlatAppearance.BorderSize = 0; }
        }
        var enlace = control as LinkLabel;
        if (enlace != null) enlace.LinkColor = oscuro ? Color.FromArgb(135, 230, 201) : colorAccion;
        foreach (Control hijo in control.Controls) AplicarTema(hijo, ficha);
    }

    private static void EstilizarSelector(ComboBox selector)
    {
        selector.FlatStyle = FlatStyle.Flat;
        selector.DrawMode = DrawMode.OwnerDrawFixed;
        selector.DrawItem += delegate(object sender, DrawItemEventArgs evento) {
            bool elegido = (evento.State & DrawItemState.Selected) != 0 && (evento.State & DrawItemState.ComboBoxEdit) == 0;
            using (var pincel = new SolidBrush(elegido ? SystemColors.Highlight : selector.BackColor))
                evento.Graphics.FillRectangle(pincel, evento.Bounds);
            int indice = evento.Index >= 0 ? evento.Index : selector.SelectedIndex;
            if (indice >= 0 && indice < selector.Items.Count)
                TextRenderer.DrawText(evento.Graphics, selector.GetItemText(selector.Items[indice]), selector.Font, evento.Bounds,
                    elegido ? SystemColors.HighlightText : selector.ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            evento.DrawFocusRectangle();
        };
    }

    private void ActualizarFilas()
    {
        buscar.Enabled = !comprobando && !instalando;
        bool hayActualizaciones = filas.Any(fila => fila.Dato != null && fila.Dato.Disponible);
        inicio.GetControlFromPosition(0, 14).Controls[0].Text = T("Configuración", "Settings") + (hayActualizaciones ? " •" : "");
        foreach (var fila in filas)
        {
            var dato = fila.Dato;
            string texto = T("Sin comprobar", "Not checked");
            if (comprobando) texto = T("Buscando…", "Checking…");
            else if (fila.Error) texto = T("No se pudo comprobar", "Could not check");
            else if (dato != null)
            {
                string version = fila.Componente.EsFfmpeg ? dato.Local.Split(' ').Skip(2).FirstOrDefault() ?? dato.Local : dato.Local;
                texto = dato.Disponible
                    ? string.Format(T("{0} · Nueva versión disponible", "{0} · Update available"), version)
                    : string.Format(T("{0} · Al día", "{0} · Up to date"), version);
            }
            fila.Estado.Text = fila.Componente.Nombre + " · " + texto;
            fila.Instalar.Enabled = !comprobando && !instalando && dato != null && dato.Disponible;
        }
    }

    private async Task Comprobar(bool automatico)
    {
        if (comprobando || instalando) return;
        comprobando = true;
        ActualizarFilas();
        await Task.WhenAll(filas.Select(async fila => {
            try { fila.Dato = await Task.Run(() => fila.Componente.Buscar()); fila.Error = false; }
            catch (Exception) { fila.Dato = null; fila.Error = true; }
        }));
        comprobando = false;
        if (IsDisposed) return;
        ActualizarFilas();
        if (automatico && preferencias.Avisar && !ocupado)
        {
            var disponibles = filas.Where(fila => fila.Dato != null && fila.Dato.Disponible).Select(fila => fila.Componente.Nombre).ToArray();
            if (disponibles.Length > 0) estado.Text = string.Format(T("Actualización disponible en Configuración · {0}", "Update available in Settings · {0}"), string.Join(", ", disponibles));
        }
    }

    private async Task Instalar(FilaActualizacion fila)
    {
        if (comprobando || instalando || ocupado || fila.Dato == null || !fila.Dato.Disponible) return;
        var publicacion = fila.Dato;
        instalando = true;
        descargar.Enabled = false;
        avance.Visible = true;
        avance.Value = 0;
        ActualizarFilas();
        estadoActualizacion.Text = string.Format(T("Descargando y verificando {0}…", "Downloading and verifying {0}…"), fila.Componente.Nombre);
        IProgress<int> progreso = new Progress<int>(valor => avance.Value = valor);
        try
        {
            await Task.Run(() => fila.Componente.Instalar(publicacion, progreso.Report));
            string actual = await Task.Run(() => fila.Componente.VersionActual());
            fila.Dato = new Publicacion(fila.Componente, actual, publicacion.Remota, false, publicacion.Id, publicacion.Sha, publicacion.Url, publicacion.Tamano);
            estadoActualizacion.Text = string.Format(T("{0} se actualizó correctamente.", "{0} was updated successfully."), fila.Componente.Nombre);
        }
        catch (Exception)
        {
            estadoActualizacion.Text = string.Format(T("No se pudo actualizar {0}. Puedes volver a intentarlo.", "Could not update {0}. You can try again."), fila.Componente.Nombre);
        }
        finally
        {
            avance.Visible = false;
            instalando = false;
            descargar.Enabled = true;
            ActualizarFilas();
        }
    }

    private sealed class FilaActualizacion
    {
        internal Componente Componente;
        internal Label Estado;
        internal Button Instalar;
        internal Publicacion Dato;
        internal bool Error;
    }
}
