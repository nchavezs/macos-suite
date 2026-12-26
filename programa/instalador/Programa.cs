using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacSuite
{
    static class Programa
    {
        // --actualizar empieza solo (viene de los ajustes); --desinstalar abre la otra ventana; --silencioso lo hace sin ventana (0: bien).
        [STAThread]
        static int Main(string[] args)
        {
            bool quitar = args.Contains("--desinstalar");
            var yo = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (quitar && yo.StartsWith(Instalacion.Carpeta, StringComparison.OrdinalIgnoreCase))
            {
                // No se puede borrar a sí mismo: sigue desde una copia.
                var carpeta = Path.Combine(Path.GetTempPath(), "macOS-Suite-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(carpeta);
                var copia = Path.Combine(carpeta, "Desinstalar.exe");
                File.Copy(yo, copia);
                Process.Start(new ProcessStartInfo(copia, string.Join(" ", args)) { UseShellExecute = false });
                return 0;
            }
            if (args.Contains("--silencioso"))
            {
                try
                {
                    if (quitar) Instalacion.Desinstalar(args.Contains("--todo"), (t, n) => { });
                    else { if (Instalacion.Impedimento() != null) return 2; Instalacion.Instalar(!Instalacion.Instalado && Instalacion.AjustesPorTraer(), (t, n) => { }); }
                    return 0;
                }
                catch (Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "Glasello-error.txt"), e.ToString()); return 1; }
            }
            var app = new Application();
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Estilo.xaml") });
            Tema.Forzado = args.Contains("--claro") ? false : args.Contains("--oscuro") ? true : (bool?)null;
            Tema.Aplicar(app.Resources);
            if (args.Length > 1 && args[0] == "--fotos") { Ventana.Fotos(args[1]); return 0; }
            return app.Run(new Ventana(quitar, args.Contains("--actualizar") && Instalacion.Instalado, args.Contains("--prueba")));
        }
    }

    class Ventana : Window
    {
        const double Ancho = 760;
        readonly bool _quitar, _prueba;
        readonly Escena _escena = new Escena(Ancho);
        readonly TextBlock _titulo = Tema.Texto("", 26, fuerte: true), _texto = Tema.Texto("", 13.5, "Tenue"), _version = Tema.Texto("", 11.5, "Tenue");
        readonly StackPanel _extra = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
        readonly StackPanel _pie = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        readonly Border _avance = new Border { Height = 3, Width = 0, HorizontalAlignment = HorizontalAlignment.Left };
        bool _trabajando;

        public Ventana(bool quitar, bool ya, bool prueba = false)
        {
            _quitar = quitar; _prueba = prueba;
            Title = quitar ? Tema.T("Desinstalar Glasello", "Uninstall Glasello") : Tema.T("Instalar Glasello", "Install Glasello");
            Width = Ancho; Height = 532; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/icono.png"));
            Tema.Marco(this);
            Colores(Application.Current.Resources);

            _escena.VerticalAlignment = VerticalAlignment.Top;
            Tema.Arrastrable(_escena, this);
            var controles = Tema.Controles(this);  // sobre la escena, que siempre es oscura
            foreach (Button b in controles.Children) b.Foreground = Brushes.White;
            var menos = (Button)controles.Children[0]; menos.Content = new TextBlock { Text = (string)menos.Content, Foreground = Brushes.White, FontSize = menos.FontSize = 10 };
            var carril = new Border { Height = 3, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, _escena.Height, 0, 0), Child = _avance };
            _avance.SetResourceReference(Border.BackgroundProperty, "Acento");

            foreach (var x in new[] { _texto, _titulo }) x.TextWrapping = TextWrapping.Wrap;
            _texto.LineHeight = 20; _texto.Margin = new Thickness(0, 6, 0, 0); _texto.MaxWidth = 560; _texto.HorizontalAlignment = HorizontalAlignment.Left;
            System.Windows.Automation.AutomationProperties.SetLiveSetting(_texto, System.Windows.Automation.AutomationLiveSetting.Polite);
            var cuerpo = new StackPanel { Margin = new Thickness(36, _escena.Height + 24, 36, 0), VerticalAlignment = VerticalAlignment.Top };
            cuerpo.Children.Add(_titulo); cuerpo.Children.Add(_texto); cuerpo.Children.Add(_extra);
            var pie = new Grid { Margin = new Thickness(36, 0, 31, 26), VerticalAlignment = VerticalAlignment.Bottom };
            _version.Text = Instalacion.Version; _version.VerticalAlignment = VerticalAlignment.Center;
            pie.Children.Add(_version); pie.Children.Add(_pie);

            var raiz = new Grid { Background = Brushes.Transparent };
            foreach (UIElement x in new UIElement[] { _escena, carril, cuerpo, pie, controles }) raiz.Children.Add(x);
            Content = raiz;
            Closing += (s, e) => e.Cancel = _trabajando;
            // Con la ventana ya en marcha: antes, lo que sigue al trabajo volvía por otro hilo y el instalador se cerraba.
            if (ya && Instalacion.Impedimento() == null) Loaded += (s, e) => { _escena.Fase(1, 0); Trabajar(p => Instalacion.Instalar(false, p)); }; else Inicio();
        }

        // El verde del canto del vidrio, como el icono.
        static void Colores(ResourceDictionary r)
        {
            void C(string n, string oscuro, string claro) => r[n] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Tema.Oscuro ? oscuro : claro));
            C("Fondo", "#161A1A", "#FAFBFB"); C("Texto", "#F1F5F4", "#141A19"); C("Tenue", "#A3AFAC", "#55625F"); C("Tarjeta", "#1F2525", "#F0F4F3");
            C("Acento", "#8FDDC3", "#136B57"); C("SobreAcento", "#0C1714", "#FFFFFF"); C("Foco", "#C9F3E5", "#0B4A3C"); C("BotonFondo", "#262D2D", "#FFFFFF"); C("Apagado", "#3C4645", "#C3CCCA");
        }

        void Decir(string titulo, string texto)
        {
            _titulo.Text = titulo; _texto.Text = texto; _extra.Children.Clear(); _pie.Children.Clear();
            Tema.Aparecer(_titulo); Tema.Aparecer(_texto);
        }
        Button Boton(string texto, bool principal, Action hacer)
        {
            var letra = new TextBlock { Text = texto };
            letra.SetResourceReference(TextBlock.ForegroundProperty, principal ? "SobreAcento" : "Texto"); if (principal) letra.FontWeight = FontWeights.SemiBold;
            var b = new Button { Content = letra, MinWidth = principal ? 132 : 104, Height = 36, Margin = new Thickness(5, 0, 5, 0), IsDefault = principal, IsCancel = !principal };
            b.SetResourceReference(StyleProperty, principal ? "Principal" : "Boton");
            System.Windows.Automation.AutomationProperties.SetName(b, texto);
            b.Click += (s, e) => hacer(); _pie.Children.Add(b); if (principal) b.Loaded += (s, e) => b.Focus(); return b;
        }
        CheckBox Opcion(string texto, string ayuda, bool si)
        {
            var c = new CheckBox { IsChecked = si, VerticalAlignment = VerticalAlignment.Center }; c.SetResourceReference(StyleProperty, "Interruptor");
            System.Windows.Automation.AutomationProperties.SetName(c, texto);
            var g = new DockPanel { Margin = new Thickness(16, 10, 14, 10) }; DockPanel.SetDock(c, Dock.Right); g.Children.Add(c);
            var p = new StackPanel { Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(Tema.Texto(texto));
            if (ayuda != null) { var a = Tema.Texto(ayuda, 11.5, "Tenue"); a.TextWrapping = TextWrapping.Wrap; a.Margin = new Thickness(0, 2, 0, 0); p.Children.Add(a); }
            g.Children.Add(p);
            var b = new Border { CornerRadius = new CornerRadius(10), Child = g }; b.SetResourceReference(Border.BackgroundProperty, "Tarjeta");
            _extra.Children.Add(b); return c;
        }

        void Inicio()
        {
            Tema.Animar(_avance, WidthProperty, 0, 0); _escena.SinAviso();
            if (_quitar)
            {
                _escena.Fase(1, 0);
                Decir(Tema.T("Desinstalar Glasello", "Uninstall Glasello"), Tema.T("Windows volverá a su aspecto de siempre.", "Windows will go back to its usual look."));
                var borrar = Opcion(Tema.T("Borrar también mis ajustes e iconos", "Also delete my settings and icons"), null, false);
                Boton(Tema.T("Cancelar", "Cancel"), false, Close);
                Boton(Tema.T("Desinstalar", "Uninstall"), true, () => { bool todo = borrar.IsChecked == true; Trabajar(p => Instalacion.Desinstalar(todo, p)); });
                return;
            }
            bool hay = Instalacion.Instalado && !_prueba;
            // Lo que va a tener: la barra de Windows se va y llega la suya. Al pulsar Instalar vuelve atrás, y entonces va de verdad.
            _escena.Fase(hay ? 1 : 0, 0);
            if (!hay && Instalacion.Impedimento() == null) { if (IsLoaded) _escena.Fase(1); else Loaded += async (s, e) => { await Task.Delay(550); if (!_trabajando) _escena.Fase(1, 720); }; }
            Decir("Glasello", Tema.T("Una barra arriba, un Dock que se amplía, tus apps en una pantalla y ventanas con movimiento. Para Windows 10 y 11.",
                "A bar at the top, a Dock that magnifies, your apps on one screen and windows that move. For Windows 10 and 11."));
            var no = Instalacion.Impedimento();
            if (no != null) { _texto.Text = no; Boton(Tema.T("Cerrar", "Close"), true, Close); return; }
            CheckBox traer = null;
            bool activo = Instalacion.ActivosEnWindhawk().Count > 0;
            if (activo || Instalacion.AjustesPorTraer())
                traer = Opcion(Tema.T("Traer mis ajustes de Windhawk", "Bring my settings from Windhawk"),
                    activo ? Tema.T("Lo tienes activo en Windhawk: se apagará allí para que no choquen. Tus otros mods no cambian.", "It is on in Windhawk: it will be turned off there so they don't clash. Your other mods don't change.")
                           : Tema.T("Los que tenías puestos allí para este mod.", "The ones you had there for this mod."), Instalacion.AjustesPorTraer());
            Boton(Tema.T("Cancelar", "Cancel"), false, Close);
            Height = _extra.Children.Count > 0 ? 532 : 478;
            Boton(hay ? Tema.T("Actualizar", "Update") : Tema.T("Instalar", "Install"), true, () => { bool si = traer?.IsChecked == true; Trabajar(p => Instalacion.Instalar(si, p)); });
        }

        async void Trabajar(Action<Action<string, double>> tarea)
        {
            _trabajando = true;
            bool hay = !_quitar && Instalacion.Instalado && !_prueba;  // al actualizar, el escritorio ya está puesto
            if (_prueba) tarea = Ensayo;
            if (!_quitar && !hay) _escena.Fase(0, 260);
            Decir(_quitar ? Tema.T("Desinstalando", "Uninstalling") : hay ? Tema.T("Actualizando", "Updating") : Tema.T("Instalando", "Installing"), "");
            void Paso(string t, double n) => Dispatcher.Invoke(() =>
            {
                _texto.Text = t; Tema.Animar(_avance, WidthProperty, Ancho * n, 450);
                if (!hay) _escena.Fase(_quitar ? 1 - n : n);
            });
            Exception mal = null;
            await Task.Run(() => { try { tarea(Paso); } catch (Exception e) { mal = e; } });
            _trabajando = false;
            if (mal != null)
            {
                Decir(Tema.T("No se pudo terminar", "Couldn't finish"), (mal.InnerException ?? mal).Message);
                Boton(Tema.T("Cerrar", "Close"), false, Close); Boton(Tema.T("Reintentar", "Try again"), true, Inicio); return;
            }
            Tema.Animar(_avance, WidthProperty, Ancho, 200); _escena.Fase(_quitar ? 0 : 1);
            if (_quitar) { Decir(Tema.T("Desinstalado", "Uninstalled"), Tema.T("Si algún archivo estaba en uso, se borrará al reiniciar.", "Any file that was in use is deleted when you restart.")); Boton(Tema.T("Cerrar", "Close"), true, Close); return; }
            _escena.Avisar(hay ? Tema.T("Actualizado", "Updated") : Tema.T("Instalado", "Installed"));
            Decir(Tema.T("Todo listo", "All set"), Tema.T("Tu escritorio ya ha cambiado. Los ajustes están en el primer menú de la barra y en Inicio.", "Your desktop has already changed. The settings are in the first menu of the top bar and in Start."));
            Boton(Tema.T("Cerrar", "Close"), false, Close);
            Boton(Tema.T("Abrir ajustes", "Open settings"), true, () => { if (!_prueba) Instalacion.AbrirAjustes(); Close(); });
        }

        // --prueba: la ventana entera, sin tocar el equipo.
        void Ensayo(Action<string, double> paso)
        {
            foreach (var (t, n) in new[] { (Tema.T("Preparando…", "Getting ready…"), .05), (Tema.T("Copiando archivos…", "Copying files…"), .25), (Tema.T("Guardando los ajustes…", "Saving the settings…"), .55), (Tema.T("Poniéndolo en marcha…", "Starting it…"), .8) })
            { paso(t, n); System.Threading.Thread.Sleep(900); }
        }

        // --fotos CARPETA: cada estado en un PNG, sin abrir nada en la pantalla.
        public static void Fotos(string carpeta)
        {
            foreach (var (nombre, quitar, hacer) in new (string, bool, Action<Ventana>)[] {
                ("1-inicio", false, v => v._escena.Fase(1, 0)), ("2-opcion", false, v => { v.Height = 532; v._escena.Fase(1, 0); v._extra.Children.Clear(); v.Opcion(Tema.T("Traer mis ajustes de Windhawk", "Bring my settings from Windhawk"), Tema.T("Lo tienes activo en Windhawk: se apagará allí para que no choquen. Tus otros mods no cambian.", "It is on in Windhawk."), true); }),
                ("3-mitad", false, v => { v.Decir(Tema.T("Instalando", "Installing"), Tema.T("Guardando los ajustes…", "Saving the settings…")); v._escena.Fase(.55, 0); v._avance.Width = Ancho * .55; }),
                ("4-listo", false, v => { v._escena.Fase(1, 0); v._escena.Avisar(Tema.T("Instalado", "Installed")); v._avance.Width = Ancho; v.Decir(Tema.T("Todo listo", "All set"), Tema.T("Tu escritorio ya ha cambiado. Los ajustes están en el primer menú de la barra y en Inicio.", "Your desktop has already changed.")); v.Boton(Tema.T("Cerrar", "Close"), false, v.Close); v.Boton(Tema.T("Abrir ajustes", "Open settings"), true, v.Close); }),
                ("5-error", false, v => { v.Decir(Tema.T("No se pudo terminar", "Couldn't finish"), "Acceso denegado a la ruta de acceso 'C:\\Program Files'."); v.Boton(Tema.T("Cerrar", "Close"), false, v.Close); v.Boton(Tema.T("Reintentar", "Try again"), true, v.Close); }),
                ("6-quitar", true, v => { }) })
            {
                var v = new Ventana(quitar, false, true); hacer(v);
                var c = (FrameworkElement)v.Content; v.Content = null;
                var marco = new Border { Child = c, Width = Ancho, Height = v.Height }; marco.SetResourceReference(Border.BackgroundProperty, "Fondo");
                System.Windows.Documents.TextElement.SetFontFamily(marco, v.FontFamily);
                if (nombre.StartsWith("4")) v._escena.Isla.RenderTransform = null;
                marco.Measure(new Size(Ancho, v.Height)); marco.Arrange(new Rect(0, 0, Ancho, v.Height)); marco.UpdateLayout();
                foreach (var x in new UIElement[] { v._titulo, v._texto, v._escena.Isla }) { x.BeginAnimation(OpacityProperty, null); x.Opacity = x == v._escena.Isla && !nombre.StartsWith("4") ? 0 : 1; }
                var foto = new RenderTargetBitmap((int)Ancho * 2, (int)v.Height * 2, 192, 192, PixelFormats.Pbgra32); foto.Render(marco);
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(foto));
                using (var f = File.Create(Path.Combine(carpeta, nombre + ".png"))) png.Save(f);
            }
        }
    }
}
