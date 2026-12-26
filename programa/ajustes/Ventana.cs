using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MacSuite
{
    class Ventana : Window
    {
        const string Donar = "https://buymeacoffee.com/nchavezs", Casa = "https://github.com/nchavezs/macos-suite", PaginaArke = "https://github.com/Koimsurai/Arke";
        static readonly Pagina Inicio = new Pagina { clave = "inicio", es = "Inicio", en = "Home", glifo = "E80F", color = "#34C759", resumenEs = "Enciende solo lo que quieras usar. Los cambios se aplican al momento.", resumenEn = "Turn on only what you want to use. Changes apply right away." };
        static readonly Pagina Apps = new Pagina { clave = "apps", es = "Apps recomendadas", en = "Recommended apps", glifo = "E71D", color = "#30B0C7", resumenEs = "Programas de otros proyectos que combinan bien con macOS Suite.", resumenEn = "Programs from other projects that go well with macOS Suite." };
        static readonly Pagina Acerca = new Pagina { clave = "acerca", es = "Acerca de", en = "About", glifo = "E946", color = "#8E8E93" };

        // Un ajuste a la vista: se despliega o se pliega según otros.
        class Renglon { public string clave; public FrameworkElement caja, linea; public Border tarjeta; public FrameworkElement grupo; public bool visto = true; }

        readonly Datos _datos;
        readonly Paginas _paginas;
        readonly StackPanel _lista = new StackPanel(), _contenido = new StackPanel { Margin = new Thickness(28, 4, 28, 28), MaxWidth = 720 };
        readonly TextBlock _titulo = Tema.Texto("", 22, fuerte: true), _resumen = Tema.Texto("", 12.5, "Tenue"), _aviso = Tema.Texto("", 12.5);
        readonly Button _deshacer = new Button { Content = Tema.T("Deshacer", "Undo") }, _restablecer = new Button { Content = Tema.T("Restablecer", "Reset"), VerticalAlignment = VerticalAlignment.Center };
        readonly CheckBox _parte = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
        readonly TextBox _buscar = new TextBox { Height = 30 };
        readonly ScrollViewer _zona = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        readonly Dictionary<string, DispatcherTimer> _esperas = new Dictionary<string, DispatcherTimer>();
        readonly Dictionary<string, Action> _pendientes = new Dictionary<string, Action>();
        readonly Border _novedad = Caja(), _barraAviso = Caja();
        readonly List<Renglon> _renglones = new List<Renglon>();
        readonly HashSet<string> _abiertas = new HashSet<string>();  // páginas con lo avanzado desplegado
        readonly Dictionary<string, FrameworkElement> _iconos = new Dictionary<string, FrameworkElement>();
        readonly List<FrameworkElement> _conParte = new List<FrameworkElement>();  // se apagan con la parte de su página
        TextBlock _estado; Button _marcha, _version; Border _parado; string _textoVersion = Tema.T("Buscar ahora", "Check now");
        Action _alDeshacer;
        Pagina _pagina;

        public Ventana(Datos datos, string pagina)
        {
            _datos = datos; _paginas = new Paginas(datos.Lista); TomarTema();
            Title = Tema.T("Ajustes de macOS Suite", "macOS Suite Settings");
            // Siempre del mismo tamaño, salvo que la pantalla sea más pequeña: ahí, lo que quepa.
            Width = Math.Min(900, SystemParameters.WorkArea.Width); Height = Math.Min(680, SystemParameters.WorkArea.Height);
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/icono.png"));
            Tema.Marco(this, true);

            var raiz = new Grid();
            raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            raiz.ColumnDefinitions.Add(new ColumnDefinition());
            var lateral = new DockPanel { Margin = new Thickness(12) };
            var arriba = new StackPanel();
            var campo = new Grid { Margin = new Thickness(0, 4, 0, 12) };
            var pista = Tema.Texto(Tema.T("Buscar un ajuste", "Search settings"), 13, "Tenue"); pista.Margin = new Thickness(11, 6, 0, 0); pista.IsHitTestVisible = false;
            AutomationProperties.SetName(_buscar, pista.Text);
            _buscar.TextChanged += (s, e) => { pista.Visibility = _buscar.Text == "" ? Visibility.Visible : Visibility.Hidden; Mostrar(); };
            campo.Children.Add(_buscar); campo.Children.Add(pista); arriba.Children.Add(campo);
            DockPanel.SetDock(arriba, Dock.Top); lateral.Children.Add(arriba);
            lateral.Children.Add(new ScrollViewer { Content = _lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            var fondo = new Border { Child = lateral }; fondo.SetResourceReference(Border.BackgroundProperty, "Lateral"); Tema.Arrastrable(fondo, this);
            raiz.Children.Add(fondo);

            var derecha = new DockPanel();
            var cabeza = new DockPanel { MaxWidth = 720, Margin = new Thickness(28, 38, 28, 14), Background = Brushes.Transparent };  // por debajo de los controles
            _parte.SetResourceReference(StyleProperty, "Interruptor"); AlCambiar(_parte, v => Guardar(_pagina.mod, _paginas[_pagina.parte], v));
            DockPanel.SetDock(_parte, Dock.Right); cabeza.Children.Add(_parte);
            _restablecer.SetResourceReference(StyleProperty, "Boton"); _restablecer.Click += (s, e) => Restablecer();
            DockPanel.SetDock(_restablecer, Dock.Right); cabeza.Children.Add(_restablecer);
            var letrero = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) }; _resumen.Margin = new Thickness(0, 2, 0, 0);
            letrero.Children.Add(_titulo); letrero.Children.Add(_resumen); cabeza.Children.Add(letrero);
           
            var tira = new Border { Child = cabeza, Background = Brushes.Transparent }; Tema.Arrastrable(tira, this);
            DockPanel.SetDock(tira, Dock.Top); derecha.Children.Add(tira);

            var linea = new DockPanel { Margin = new Thickness(16, 9, 10, 9) };
            _deshacer.SetResourceReference(StyleProperty, "Boton"); _deshacer.Click += (s, e) => { var d = _alDeshacer; Callar(); d?.Invoke(); };
            DockPanel.SetDock(_deshacer, Dock.Right); linea.Children.Add(_deshacer); _aviso.VerticalAlignment = VerticalAlignment.Center; linea.Children.Add(_aviso);
            _barraAviso.Child = linea;
            AutomationProperties.SetLiveSetting(_aviso, AutomationLiveSetting.Polite);
            _novedad.SetResourceReference(Border.BorderBrushProperty, "Acento");
            foreach (var b in new[] { _barraAviso, _novedad }) { b.Margin = new Thickness(28, 0, 28, 14); b.MaxWidth = 720; b.Visibility = Visibility.Collapsed; DockPanel.SetDock(b, Dock.Top); derecha.Children.Add(b); }
            _zona.SetResourceReference(TemplateProperty, "Zona"); _zona.Content = _contenido; derecha.Children.Add(_zona);
            var hoja = new Border { Child = derecha }; hoja.SetResourceReference(Border.BackgroundProperty, "Hoja");
            Grid.SetColumn(hoja, 1); raiz.Children.Add(hoja);
            var controles = Tema.Controles(this); Grid.SetColumn(controles, 1); raiz.Children.Add(controles);
            Content = raiz;

            _lista.Children.Add(Boton(Inicio));
            foreach (var p in _paginas.Lista) _lista.Children.Add(Boton(p));
            var otras = Boton(Apps); otras.Margin = new Thickness(0, 15, 0, 1); _lista.Children.Add(otras);
            _lista.Children.Add(Boton(Acerca));
            Ir(_paginas.Lista.Concat(new[] { Apps, Acerca }).FirstOrDefault(p => p.clave == pagina) ?? Inicio);
            Refrescar(false);
            var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; reloj.Tick += (s, e) => Estado(); reloj.Start();
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) _buscar.Focus();
                else if (e.Key == Key.W && Keyboard.Modifiers == ModifierKeys.Control) Close();
                else if (e.Key == Key.Escape && _buscar.Text != "") _buscar.Text = "";
            };
            Closing += (s, e) => { foreach (var p in _pendientes.Values.ToList()) p(); };
            if (Actualizar.Fuente != null) Loaded += async (s, e) => await Buscar();  // para probar una versión antes de publicarla
        }

        // ---- Actualizaciones: solo cuando se piden ----

        async Task Buscar()
        {
            void Boton(string t, bool activo) { _textoVersion = t; if (_version != null) { _version.Content = t; _version.IsEnabled = activo; } }
            Boton(Tema.T("Buscando…", "Checking…"), false);
            Novedad n = null; Exception mal = null;
            await Task.Run(() => { try { n = Actualizar.Buscar(); } catch (Exception e) { mal = e; } });
            Boton(n != null || mal != null ? Tema.T("Buscar ahora", "Check now") : Tema.T("Está al día", "Up to date"), true);
            if (mal != null) { Avisar(Tema.T("No se pudo buscar: ", "Couldn't check: ") + mal.Message); return; }
            Callar();
            if (n != null) Ofrecer(n);
        }

        void Ofrecer(Novedad n)
        {
            var g = new DockPanel { Margin = new Thickness(16, 12, 14, 12) };
            var b = new Button { Content = Tema.T("Actualizar", "Update"), MinWidth = 104, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            b.SetResourceReference(StyleProperty, "Principal"); DockPanel.SetDock(b, Dock.Right); g.Children.Add(b);
            g.Children.Add(Textos(Tema.T("Hay una versión nueva: ", "A new version is available: ") + n.version, Tema.T(n.notas, string.IsNullOrEmpty(n.notasEn) ? n.notas : n.notasEn), true));
            _novedad.Child = g; Tema.Desplegar(_novedad, true);
            b.Click += async (s, e) =>
            {
                b.IsEnabled = false; Callar();
                Exception mal = null;
                await Task.Run(() => { try { Actualizar.Instalar(n, v => Dispatcher.BeginInvoke(new Action(() => b.Content = $"{v * 100:0} %"))); } catch (Exception x) { mal = x; } });
                if (mal == null) { Close(); return; }  // sigue el instalador
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
                b.IsEnabled = true; b.Content = Tema.T("Actualizar", "Update");
                if (!(mal is System.ComponentModel.Win32Exception w && w.NativeErrorCode == 1223)) Avisar(Tema.T("No se pudo actualizar: ", "Couldn't update: ") + mal.Message);  // 1223: dijo que no
            };
        }

        // ---- Piezas ----

        static Border Caja()
        {
            var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
            b.SetResourceReference(Border.BackgroundProperty, "Tarjeta"); b.SetResourceReference(Border.BorderBrushProperty, "Linea");
            return b;
        }

        static StackPanel Textos(string nombre, string ayuda, bool fuerte = false)
        {
            var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            p.Children.Add(Tema.Texto(nombre, 13, fuerte: fuerte));
            if (!string.IsNullOrEmpty(ayuda)) { var d = Tema.Texto(ayuda, 12, "Tenue"); d.Margin = new Thickness(0, 2, 0, 0); p.Children.Add(d); }
            return p;
        }

        static Border Icono(Pagina p, double lado) => new Border
        {
            Width = lado, Height = lado, CornerRadius = new CornerRadius(lado * 0.24), Background = (Brush)new BrushConverter().ConvertFromString(p.color), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = p.Glifo, FontFamily = Tema.Signos, FontSize = lado * 0.57, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };

        static FrameworkElement Linea(double izquierda = 16) { var l = new Border { Height = 1, Margin = new Thickness(izquierda, 0, 0, 0) }; l.SetResourceReference(Border.BackgroundProperty, "Linea"); return l; }

        // Un renglón con botón a la derecha.
        Border Accion(string nombre, string ayuda, FrameworkElement izquierda, params Button[] botones)
        {
            var g = new DockPanel { Margin = new Thickness(16, 12, 14, 12) };
            foreach (var b in botones.Reverse()) { b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); g.Children.Add(b); }
            if (izquierda != null) { DockPanel.SetDock(izquierda, Dock.Left); g.Children.Add(izquierda); }
            var t = Textos(nombre, ayuda); t.Margin = new Thickness(0, 0, 12, 0); g.Children.Add(t);
            return new Border { Child = g };
        }

        Button Pulsar(string texto, Action hacer, bool principal = false)
        {
            var b = new Button { Content = texto, MinWidth = 104 }; b.SetResourceReference(StyleProperty, principal ? "Principal" : "Boton");
            b.Click += (s, e) => { try { hacer(); } catch (System.ComponentModel.Win32Exception x) { Avisar(x.Message); } };
            return b;
        }
        static void Abrir(string que) => Process.Start(new ProcessStartInfo(que) { UseShellExecute = true });

        // ---- Navegación ----

        RadioButton Boton(Pagina p)
        {
            var fila = new StackPanel { Orientation = Orientation.Horizontal };
            var icono = Icono(p, 22); icono.Margin = new Thickness(0, 0, 9, 0); fila.Children.Add(icono); _iconos[p.clave] = icono;
            var texto = new TextBlock { Text = p.Titulo, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
            var b = new RadioButton { Content = fila, GroupName = "paginas", Tag = p };
            texto.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
            fila.Children.Add(texto);
            b.SetResourceReference(StyleProperty, "Seccion"); AutomationProperties.SetName(b, p.Titulo);
            b.Checked += (o, e) => { _pagina = p; if (_buscar.Text != "") _buscar.Text = ""; else Mostrar(); };
            b.Click += (o, e) => { if (_buscar.Text != "") _buscar.Text = ""; };  // ya estaba elegida: sale de la búsqueda
            return b;
        }
        void Ir(Pagina p) => _lista.Children.OfType<RadioButton>().First(b => b.Tag == p).IsChecked = true;

        static string Plano(string t) => new string((t ?? "").Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

        void Mostrar()
        {
            if (_pagina == null) return;
            var busca = Plano(_buscar.Text.Trim());
            _contenido.Children.Clear(); _renglones.Clear(); _conParte.Clear(); _estado = null; _marcha = _version = null; _parado = null;
            _zona.ScrollToTop();
            bool deMod = busca == "" && _pagina.mod != null;
            _titulo.Text = busca == "" ? _pagina.Titulo : Tema.T("Resultados", "Results");
            _resumen.Text = busca == "" ? _pagina.Resumen ?? "" : ""; _resumen.Visibility = _resumen.Text == "" ? Visibility.Collapsed : Visibility.Visible;
            _restablecer.Visibility = deMod ? Visibility.Visible : Visibility.Collapsed;
            _parte.Visibility = deMod && _pagina.parte != null ? Visibility.Visible : Visibility.Collapsed;
            if (_parte.IsVisible || deMod) AutomationProperties.SetName(_parte, _pagina.Titulo);
            if (busca != "") Resultados(busca);
            else if (_pagina == Inicio) PonerInicio();
            else if (_pagina == Apps) _contenido.Children.Add(Arke());
            else if (_pagina == Acerca) PonerAcerca();
            else PonerPagina(_pagina);
            Refrescar(false); Estado();
            Tema.Aparecer(_contenido);
        }

        void PonerInicio()
        {
            _parado = Caja(); _parado.Margin = new Thickness(0, 0, 0, 14); _parado.Visibility = Visibility.Collapsed;
            _parado.Child = Accion(Tema.T("macOS Suite está cerrado", "macOS Suite is closed"), Tema.T("Windows tiene ahora su aspecto normal.", "Windows has its usual look now."), null, _marcha = Pulsar("", async () => await CambiarMarcha(), true));
            _contenido.Children.Add(_parado);
            _contenido.Children.Add(Seccion(_paginas.Lista.First(x => x.mod != null).mod, Tema.T("Aspecto de todo", "Look of everything"), new List<string> { "general.theme", "general.style" }));
            var partes = Tema.Texto(Tema.T("Partes", "Parts"), 13, fuerte: true); partes.Margin = new Thickness(4, 0, 0, 7); _contenido.Children.Add(partes);
            var filas = new StackPanel();
            foreach (var p in _paginas.Lista.Where(x => x.parte != null))
            {
                if (filas.Children.Count > 0) filas.Children.Add(Linea(62));
                var a = _paginas[p.parte];
                var g = new DockPanel { Margin = new Thickness(16, 13, 14, 13) };
                var flecha = new TextBlock { Text = "\uE76C", FontFamily = Tema.Signos, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) }; flecha.SetResourceReference(TextBlock.ForegroundProperty, "Tenue");
                DockPanel.SetDock(flecha, Dock.Right); g.Children.Add(flecha);
                var c = (CheckBox)Control(p.mod, a); c.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetName(c, p.Titulo); DockPanel.SetDock(c, Dock.Right); g.Children.Add(c);
                var i = Icono(p, 32); i.Margin = new Thickness(0, 0, 14, 0); g.Children.Add(i);
                var t = Textos(p.Titulo, p.Resumen, true); t.Margin = new Thickness(0, 0, 12, 0); g.Children.Add(t);
                var b = new Button { Content = g, HorizontalContentAlignment = HorizontalAlignment.Stretch }; b.SetResourceReference(StyleProperty, "Fila"); b.Click += (s, e) => Ir(p);
                AutomationProperties.SetName(b, Tema.T("Opciones de ", "Options for ") + p.Titulo);
                filas.Children.Add(b);
            }
            var caja = Caja(); caja.Child = filas; _contenido.Children.Add(caja);
        }

        void PonerAcerca()
        {
            var cabeza = new StackPanel { Margin = new Thickness(0, 4, 0, 20) };
            cabeza.Children.Add(new Image { Source = Icon, Width = 84, Height = 84 });
            var n = Tema.Texto("macOS Suite", 18, fuerte: true); n.TextAlignment = TextAlignment.Center; n.Margin = new Thickness(0, 6, 0, 2); cabeza.Children.Add(n);
            _estado = Tema.Texto("", 12.5, "Tenue"); _estado.TextAlignment = TextAlignment.Center; cabeza.Children.Add(_estado);
            _contenido.Children.Add(cabeza);
            var filas = new StackPanel();
            _version = new Button { Content = _textoVersion, MinWidth = 104, IsEnabled = _textoVersion != Tema.T("Buscando…", "Checking…") }; _version.SetResourceReference(StyleProperty, "Boton"); _version.Click += async (s, e) => await Buscar();
            filas.Children.Add(Accion(Tema.T("Actualizaciones", "Updates"), Tema.T("Solo se buscan cuando tú lo pides.", "Only checked when you ask."), null, _version)); filas.Children.Add(Linea());
            _marcha = Pulsar("", async () => await CambiarMarcha());
            filas.Children.Add(Accion(Tema.T("Apagar todo", "Turn everything off"), Tema.T("Windows vuelve a su aspecto normal. Tus ajustes se conservan.", "Windows goes back to its usual look. Your settings are kept."), null, _marcha));
            if (_datos.Informe)
            {
                filas.Children.Add(Linea()); Button b = null;
                b = Pulsar(Tema.T("Guardar informe", "Save report"), async () =>
                {
                    b.IsEnabled = false; WindowState = WindowState.Minimized; await Task.Delay(900);  // que no salga esta ventana en la foto
                    string donde = null; Exception mal = null;
                    await Task.Run(() => { try { donde = Informe.Guardar(_datos); } catch (Exception e) { mal = e; } });
                    WindowState = WindowState.Normal; b.IsEnabled = true;
                    Avisar(mal == null ? Tema.T("Guardado en el escritorio: ", "Saved on the desktop: ") + System.IO.Path.GetFileName(donde) : Tema.T("No se pudo guardar: ", "Couldn't save: ") + mal.Message);
                }, true);
                filas.Children.Add(Accion(Tema.T("Informe de prueba", "Test report"), Tema.T("Un archivo en el escritorio con una foto de la pantalla, la versión de Windows y lo que falló. Cierra antes lo que no quieras que salga.", "A file on the desktop with a picture of the screen, the Windows version and what failed. Close first anything you don't want in it."), null, b));
            }
            var caja = Caja(); caja.Child = filas; caja.Margin = new Thickness(0, 0, 0, 14); _contenido.Children.Add(caja);
            filas = new StackPanel();
            filas.Children.Add(Accion(Tema.T("Código y novedades", "Code and news"), Tema.T("Es libre y gratis, con licencia GPL-3.0.", "Free and open source, under the GPL-3.0 license."), null, Pulsar(Tema.T("Ver en GitHub", "View on GitHub"), () => Abrir(Casa)))); filas.Children.Add(Linea());
            filas.Children.Add(Accion(Tema.T("Apoyar el proyecto", "Support the project"), null, null, Pulsar(Tema.T("Invítame un café", "Buy me a coffee"), () => Abrir(Donar))));
            caja = Caja(); caja.Child = filas; _contenido.Children.Add(caja);
        }

        // No va en el instalador: es de otro proyecto, que publica sus propias versiones.
        Border Arke()
        {
            string donde = null;
            foreach (var (raiz, vista) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.CurrentUser, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32) })
                using (var r = RegistryKey.OpenBaseKey(raiz, vista)) using (var todos = r.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                    foreach (var id in todos?.GetSubKeyNames() ?? new string[0])
                        using (var k = todos.OpenSubKey(id))
                            if (donde == null && k?.GetValue("DisplayName") is string n && (n == "Arke" || n.StartsWith("Arke ")) && k.GetValue("InstallLocation") is string c && c != "" && System.IO.File.Exists(System.IO.Path.Combine(c, "arke.exe")))
                                donde = System.IO.Path.Combine(c, "arke.exe");
            var boton = Pulsar(donde != null ? Tema.T("Abrir", "Open") : Tema.T("Descargar", "Download"), () => Abrir(donde ?? PaginaArke), donde == null);
            AutomationProperties.SetName(boton, boton.Content + " Arke");
            var b = Caja();
            b.Child = Accion("Arke", Tema.T("Explorador de archivos rápido, con pestañas y vistas previas. Es gratis y de código abierto. Se descarga desde su página de GitHub.",
                "Fast file explorer with tabs and previews. Free and open source. You get it from its GitHub page."), null, boton);
            return b;
        }

        void PonerPagina(Pagina p)
        {
            foreach (var g in p.grupos) { var u = Seccion(p.mod, g.Titulo, g.ajustes); _contenido.Children.Add(u); _conParte.Add(u); }
            if (p.avanzados.Count == 0) return;
            bool abierta = _abiertas.Contains(p.clave);
            var dentro = new StackPanel(); foreach (var g in p.avanzados) dentro.Children.Add(Seccion(p.mod, g.Titulo, g.ajustes)); dentro.Visibility = abierta ? Visibility.Visible : Visibility.Collapsed;
            var fila = new StackPanel { Orientation = Orientation.Horizontal };
            var giro = new RotateTransform(abierta ? 90 : 0);
            var flecha = new TextBlock { Text = "\uE76C", FontFamily = Tema.Signos, FontSize = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 9, 0), RenderTransform = giro, RenderTransformOrigin = new Point(.5, .5) }; flecha.SetResourceReference(TextBlock.ForegroundProperty, "Tenue");
            var texto = Tema.Texto("", 13);
            fila.Children.Add(flecha); fila.Children.Add(texto);
            var b = new Button { Content = fila, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 10) }; b.SetResourceReference(StyleProperty, "Desplegar");
            void Nombre() { texto.Text = Tema.T("Opciones avanzadas", "Advanced options"); AutomationProperties.SetName(b, texto.Text); AutomationProperties.SetItemStatus(b, _abiertas.Contains(p.clave) ? Tema.T("Desplegadas", "Expanded") : Tema.T("Plegadas", "Collapsed")); }
            Nombre();
            b.Click += (s, e) =>
            {
                bool abrir = _abiertas.Add(p.clave); if (!abrir) _abiertas.Remove(p.clave);
                Tema.Animar(giro, RotateTransform.AngleProperty, abrir ? 90 : 0, 180); Tema.Desplegar(dentro, abrir); Nombre();
                if (abrir) Tema.Subir(_zona, b, 60);
            };
            _contenido.Children.Add(b); _contenido.Children.Add(dentro); _conParte.Add(b); _conParte.Add(dentro);
        }

        void Resultados(string busca)
        {
            bool hay = false;
            var todo = new[] { "general.theme", "general.style" }.Where(k => busca.Split(' ').All(x => Plano(_paginas[k].Buscable + " " + Inicio.Titulo).Contains(x))).ToList();
            if (todo.Count > 0) { hay = true; _contenido.Children.Add(Seccion(_paginas.Lista.First(x => x.mod != null).mod, Inicio.Titulo, todo, true)); }
            foreach (var p in _paginas.Lista)
            {
                var ok = p.Todos.Where(k => _paginas.DeEsteWindows(_paginas[k].Si) && busca.Split(' ').All(x => Plano(_paginas[k].Buscable + " " + p.Titulo).Contains(x))).ToList();
                if (ok.Count == 0) continue;
                hay = true; _contenido.Children.Add(Seccion(p.mod, p.Titulo, ok, true));
            }
            if (!hay) _contenido.Children.Add(Tema.Texto(Tema.T("Ningún ajuste coincide. Prueba con otra palabra.", "No setting matches. Try another word."), 13, "Tenue"));
        }

        // Un grupo: su título y una tarjeta con los ajustes.
        FrameworkElement Seccion(Mod mod, string titulo, List<string> claves, bool busqueda = false)
        {
            var todo = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
            if (!string.IsNullOrEmpty(titulo)) { var t = Tema.Texto(titulo, 13, fuerte: true); t.Margin = new Thickness(4, 0, 0, 7); todo.Children.Add(t); }
            var filas = new StackPanel(); var tarjeta = Caja(); tarjeta.Child = filas; todo.Children.Add(tarjeta);
            foreach (var a in claves.Select(k => _paginas[k]).Where(a => a != null))
            {
                var linea = Linea(); var caja = new StackPanel { ClipToBounds = true }; caja.Children.Add(linea); caja.Children.Add(Fila(mod, a, busqueda)); filas.Children.Add(caja);
                _renglones.Add(new Renglon { clave = busqueda ? null : a.clave, caja = caja, linea = linea, tarjeta = tarjeta, grupo = busqueda ? null : todo });
            }
            return todo;
        }

        // Lo que depende de otra opción aparece o desaparece al cambiarla.
        void Refrescar(bool animar = true)
        {
            object Valor(string k) => _datos.Leer(null, _paginas[k]);
            foreach (var p in _paginas.Lista.Where(x => x.parte != null)) _iconos[p.clave].Opacity = (bool)Valor(p.parte) ? 1 : 0.4;
            foreach (var g in _renglones.GroupBy(r => r.tarjeta))
            {
                bool primero = true, alguno = false;
                foreach (var r in g)
                {
                    bool ver = r.clave == null || _paginas.Cumple(_paginas[r.clave].Si, Valor);
                    if (ver) { r.linea.Visibility = primero ? Visibility.Collapsed : Visibility.Visible; primero = false; }
                    alguno |= ver;
                    if (ver == r.visto) continue;
                    r.visto = ver;
                    if (animar) Tema.Desplegar(r.caja, ver); else r.caja.Visibility = ver ? Visibility.Visible : Visibility.Collapsed;
                }
                var grupo = g.First().grupo;  // un grupo vacío no se enseña, ni su título
                if (grupo != null && !(alguno == (grupo.Visibility == Visibility.Visible))) grupo.Visibility = alguno ? Visibility.Visible : Visibility.Collapsed;
            }
            bool viva = _pagina?.parte == null || (bool)Valor(_pagina.parte);
            if (_pagina?.parte != null) _parte.IsChecked = viva;
            foreach (var c in _conParte) { c.IsEnabled = viva; Tema.Animar(c, OpacityProperty, viva ? 1 : 0.42, animar ? 160 : 0); }
            _restablecer.IsEnabled = viva;
        }

        FrameworkElement Fila(Mod mod, Ajuste a, bool busqueda)
        {
            var g = new Grid { Margin = new Thickness(16, 11, 14, 11), MinHeight = 28 };
            var ayuda = a.Ayuda; bool vale = !busqueda || _paginas.Cumple(a.Si, k => _datos.Leer(null, _paginas[k]));
            if (!vale) ayuda = Tema.T("Ahora no se usa: depende de «", "Not in use now: it depends on “") + _paginas.Depende(a.Si).Nombre + Tema.T("».", "”.");
            var textos = Textos(a.Nombre, ayuda); textos.Margin = new Thickness(0, 0, 18, 0);
            var control = Control(mod, a); control.IsEnabled = vale;
            AutomationProperties.SetName(control, a.Nombre); if (!string.IsNullOrEmpty(a.Ayuda)) AutomationProperties.SetHelpText(control, a.Ayuda);
            if (a.Largo)
            {
                g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition());
                control.Margin = new Thickness(0, 9, 0, 0); Grid.SetRow(control, 1);
            }
            else
            {
                g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                control.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(control, 1);
            }
            g.Children.Add(textos); g.Children.Add(control);
            if (!(control is CheckBox c)) return g;
            // Vale pulsar en todo el renglón, no solo en el interruptor.
            var b = new Border { Child = g, Background = Brushes.Transparent }; bool dentro = false;
            b.MouseLeftButtonDown += (s, e) => { dentro = true; e.Handled = true; };
            b.MouseLeave += (s, e) => dentro = false;
            b.MouseLeftButtonUp += (s, e) => { if (!dentro) return; dentro = false; c.IsChecked = c.IsChecked != true; };
            return b;
        }

        // ---- Controles ----

        // Con el ratón, el teclado o un lector de pantalla. Si no se pudo guardar, vuelve atrás.
        static void AlCambiar(CheckBox c, Func<bool, bool> guardar)
        {
            RoutedEventHandler h = (s, e) => { bool v = c.IsChecked == true; if (!guardar(v)) c.IsChecked = !v; };
            c.Checked += h; c.Unchecked += h;
        }

        FrameworkElement Control(Mod mod, Ajuste a)
        {
            var valor = _datos.Leer(mod, a);
            if (a.tipo == "si")
            {
                var c = new CheckBox { IsChecked = (bool)valor }; c.SetResourceReference(StyleProperty, "Interruptor");
                AlCambiar(c, v => Guardar(mod, a, v));
                return c;
            }
            if (a.opciones != null && a.opciones.Count > 0) return a.tipo == "texto" && a.Libre ? Formato(mod, a, valor.ToString()) : Elegir(a.opciones, valor.ToString(), v => Guardar(mod, a, v), a.Nombre);
            if (a.tipo == "numero") return Numero(mod, a, (int)valor);
            if (a.clave.EndsWith(".aiKey"))
            {
                var c = new PasswordBox { Password = valor.ToString(), Width = 220, Height = 30 };
                c.PasswordChanged += (s, e) => Luego(mod, a, () => c.Password.Trim());
                return c;
            }
            bool color = System.Text.RegularExpressions.Regex.IsMatch(a.defecto?.ToString() ?? "", "^#[0-9A-Fa-f]{6}$");
            var t = new TextBox { Text = valor.ToString(), Width = a.Largo ? double.NaN : color ? 96 : 220, Height = a.Largo ? (a.tipo == "lista" ? 84 : 52) : 30, AcceptsReturn = a.tipo == "lista", TextWrapping = a.Largo ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalScrollBarVisibility = a.Largo ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden };
            AutomationProperties.SetName(t, a.Nombre);
            if (!color) { t.TextChanged += (s, e) => Luego(mod, a, () => t.Text); return t; }
            var muestra = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 8, 0), BorderThickness = new Thickness(1) };
            muestra.SetResourceReference(Border.BorderBrushProperty, "Borde");
            bool Pintar() { try { muestra.Background = (Brush)new BrushConverter().ConvertFromString(t.Text.Trim()); return t.Text.Trim().StartsWith("#"); } catch (FormatException) { return false; } }
            Pintar(); t.TextChanged += (s, e) => { if (Pintar()) Luego(mod, a, () => t.Text.Trim()); };
            var fila = new StackPanel { Orientation = Orientation.Horizontal }; fila.Children.Add(muestra); fila.Children.Add(t);
            return fila;
        }

        // Pocas opciones y cortas: todas a la vista. Si no, una lista.
        FrameworkElement Elegir(List<Opcion> opciones, string valor, Func<string, bool> guardar, string nombre)
        {
            var actual = opciones.FirstOrDefault(o => o.valor == valor) ?? opciones[0];
            if (opciones.Count <= 3 && opciones.Sum(o => o.ToString().Length) <= 34)
            {
                var fila = new StackPanel { Orientation = Orientation.Horizontal }; var id = "g" + Guid.NewGuid().ToString("N");
                foreach (var o in opciones)
                {
                    var r = new RadioButton { Content = o.ToString(), GroupName = id, IsChecked = o == actual }; r.SetResourceReference(StyleProperty, "Segmento");
                    AutomationProperties.SetName(r, nombre + ": " + o); r.Checked += (s, e) => guardar(o.valor); fila.Children.Add(r);
                }
                var b = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(2), Child = fila }; b.SetResourceReference(Border.BackgroundProperty, "Encima"); return b;
            }
            var c = new ComboBox { ItemsSource = opciones, MinWidth = 170, MaxWidth = 280, Height = 30, SelectedItem = actual };
            AutomationProperties.SetName(c, nombre);
            c.SelectionChanged += (s, e) => guardar(((Opcion)c.SelectedItem).valor);
            c.PreviewMouseWheel += (s, e) => { if (!c.IsDropDownOpen) { e.Handled = true; _zona.ScrollToVerticalOffset(_zona.VerticalOffset - e.Delta / 2.0); } };
            return c;
        }

        // La hora y la fecha: unos formatos ya hechos, o uno propio.
        FrameworkElement Formato(Mod mod, Ajuste a, string valor)
        {
            const string propio = "\0";
            var todas = a.opciones.Concat(new[] { new Opcion { valor = propio, es = "Personalizado…", en = "Custom…" } }).ToList();
            var caja = new TextBox { Text = valor, Width = 170, Height = 30, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, ToolTip = Tema.T("d: día · M: mes · y: año · H: hora · m: minutos", "d: day · M: month · y: year · H: hour · m: minutes") };
            AutomationProperties.SetName(caja, a.Nombre); caja.TextChanged += (s, e) => { if (caja.IsVisible) Luego(mod, a, () => caja.Text); };
            bool suyo = a.opciones.All(o => o.valor != valor); caja.Visibility = suyo ? Visibility.Visible : Visibility.Collapsed;
            var p = new StackPanel();
            p.Children.Add(Elegir(todas, suyo ? propio : valor, v =>
            {
                if (v == propio) { caja.Text = _datos.Leer(mod, a).ToString(); caja.Visibility = Visibility.Visible; caja.Focus(); return true; }
                caja.Visibility = Visibility.Collapsed; return Guardar(mod, a, v);
            }, a.Nombre));
            p.Children.Add(caja);
            return p;
        }

        FrameworkElement Numero(Mod mod, Ajuste a, int valor)
        {
            var caja = new TextBox { Text = valor.ToString(), Width = 54, Height = 28, TextAlignment = TextAlignment.Right };
            bool hayMargen = a.Margen(out int min, out int max), propio = false;
            Slider barra = null;
            void Poner(int n) { propio = true; caja.Text = n.ToString(); if (barra != null) barra.Value = n; propio = false; }
            void DeCaja()
            {
                Ya(mod, a);
                if (!int.TryParse(caja.Text, out int n) || n < 0 || n > 100000) { Poner((int)_datos.Leer(mod, a)); return; }
                if (hayMargen) n = Math.Max(min, Math.Min(max, n));
                Poner(n); Guardar(mod, a, n);
            }
            caja.LostKeyboardFocus += (s, e) => DeCaja();
            caja.KeyDown += (s, e) => { if (e.Key == Key.Enter) DeCaja(); };
            caja.PreviewTextInput += (s, e) => e.Handled = !e.Text.All(char.IsDigit);
            AutomationProperties.SetName(caja, a.Nombre);
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            if (hayMargen)
            {
                barra = new Slider { Minimum = min, Maximum = max, Value = valor, Width = 150, Margin = new Thickness(0, 0, 10, 0), SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(barra, a.Nombre);
                barra.ValueChanged += (s, e) => { if (propio) return; int n = (int)Math.Round(barra.Value); caja.Text = n.ToString(); Luego(mod, a, () => n); };
                barra.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((s, e) => Ya(mod, a)));  // al soltar, sin esperar
                p.Children.Add(barra);
            }
            p.Children.Add(caja);
            if (a.Unidad != null) { var u = Tema.Texto(a.Unidad, 12, "Tenue"); u.Margin = new Thickness(6, 0, 0, 0); u.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(u); }
            return p;
        }

        // ---- Guardar ----

        // Mientras se arrastra o se escribe, se guarda al parar. Lo que se aplica sin rehacer nada (color,
        // desenfoque...), también mientras se arrastra.
        void Luego(Mod mod, Ajuste a, Func<object> valor)
        {
            if (_esperas.TryGetValue(a.clave, out var viejo)) { if (!a.Vivo) viejo.Stop(); }
            _pendientes[a.clave] = () => { if (_esperas.TryGetValue(a.clave, out var r)) r.Stop(); _esperas.Remove(a.clave); _pendientes.Remove(a.clave); Guardar(mod, a, valor()); };
            if (a.Vivo && viejo != null) return;
            var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(a.Vivo ? 70 : 300) };
            reloj.Tick += (s, e) => Ya(mod, a); _esperas[a.clave] = reloj; reloj.Start();
        }
        void Ya(Mod mod, Ajuste a) { if (_pendientes.TryGetValue(a.clave, out var p)) p(); }

        bool Guardar(Mod mod, Ajuste a, object valor)
        {
            if (Equals(_datos.Leer(mod, a), valor)) return true;  // sin cambios: nada que aplicar
            try { _datos.Guardar(mod, a, valor); if (a.clave == "general.theme") TomarTema(); Callar(); Refrescar(); return true; }
            catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is System.IO.IOException)
            { Avisar(Tema.T("No se pudo guardar: ", "Couldn't save: ") + e.Message); return false; }
        }

        // El tema de Inicio es también el de esta ventana.
        void TomarTema()
        {
            var t = _datos.Leer(null, _paginas["general.theme"]) as string;
            Tema.Elegido = t == "dark" ? true : t == "light" ? false : (bool?)null; Tema.Repintar(this);
        }

        void Avisar(string t, Action deshacer = null)
        {
            _aviso.Text = t; _alDeshacer = deshacer; _deshacer.Visibility = deshacer != null ? Visibility.Visible : Visibility.Collapsed;
            if (_barraAviso.Visibility != Visibility.Visible) Tema.Desplegar(_barraAviso, true);
        }
        void Callar() { _alDeshacer = null; if (_barraAviso.Visibility == Visibility.Visible) Tema.Desplegar(_barraAviso, false); }

        void Restablecer()
        {
            var p = _pagina; var antes = new Dictionary<Ajuste, object>();
            foreach (var a in p.Todos.Select(k => _paginas[k]))
            {
                if (a.clave.EndsWith(".aiKey")) continue;  // una clave no es un gusto: no se borra
                Ya(p.mod, a);
                var v = _datos.Leer(p.mod, a); if (Equals(v, _datos.Defecto(a))) continue;
                antes[a] = v; if (!Guardar(p.mod, a, _datos.Defecto(a))) return;
            }
            if (antes.Count == 0) { Avisar(p.Titulo + Tema.T(": ya tiene los ajustes originales.", ": already has the original settings.")); return; }
            Mostrar();
            Avisar(p.Titulo + Tema.T(": ajustes originales puestos.", ": original settings restored."), () => { foreach (var x in antes) if (!Guardar(p.mod, x.Key, x.Value)) return; Mostrar(); });
        }

        // ---- El servicio ----

        void Estado()
        {
            var m = _datos.EnMarcha();
            if (_estado != null) _estado.Text = Tema.T("Versión ", "Version ") + Actualizar.Texto + " · " + (m == null ? Tema.T("No instalado", "Not installed") : m == true ? Tema.T("En marcha", "Running") + (_datos.ConWindhawk() ? Tema.T(", junto a Windhawk", ", alongside Windhawk") : "") : Tema.T("Cerrado", "Closed"));
            if (_parado != null) _parado.Visibility = m == false ? Visibility.Visible : Visibility.Collapsed;
            if (_marcha == null) return;
            _marcha.Content = m == true ? Tema.T("Apagar", "Turn off") : Tema.T("Encender", "Turn on");
            _marcha.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible;
        }

        async Task CambiarMarcha()
        {
            bool abrir = _datos.EnMarcha() != true; var b = _marcha;
            b.IsEnabled = false;
            try { await Task.Run(() => Datos.Poner(abrir)); Callar(); }
            catch (Exception e) when (e is InvalidOperationException || e is System.ServiceProcess.TimeoutException || e is System.ComponentModel.Win32Exception)
            { Avisar((abrir ? Tema.T("No se pudo encender: ", "Couldn't turn on: ") : Tema.T("No se pudo apagar: ", "Couldn't turn off: ")) + (e.InnerException ?? e).Message); }
            b.IsEnabled = true; Estado();
        }
    }
}
