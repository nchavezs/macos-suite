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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MacSuite
{
    class Ventana : Window
    {
        const string Donar = "https://buymeacoffee.com/nchavezs";
        static readonly Dictionary<string, (string glifo, string color)> Iconos = new Dictionary<string, (string, string)>
        {
            ["general"] = ("\uE713", "#8E8E93"), ["topbar"] = ("\uE737", "#5E5CE6"), ["dock"] = ("\uE90E", "#0A84FF"),
            ["magnification"] = ("\uE71E", "#30B0C7"), ["styleMac"] = ("\uE790", "#FF2D55"), ["items"] = ("\uE74D", "#8E8E93"),
            ["behavior"] = ("\uE7C9", "#34C759"), ["launchpad"] = ("\uE80A", "#FF9F0A"), ["minimize"] = ("\uE73F", "#BF5AF2"), ["notify"] = ("\uEA8F", "#FF3B30"), ["apps"] = ("\uE71D", "#1E9BF0"),
        };
        readonly Datos _datos;
        readonly StackPanel _lista = new StackPanel(), _contenido = new StackPanel { Margin = new Thickness(26, 4, 26, 26) };
        readonly TextBlock _titulo = Tema.Texto("", 20, fuerte: true), _estado = Tema.Texto("", 12, "Tenue"), _aviso = Tema.Texto("", 12, "Tenue");
        readonly Button _marcha = new Button(), _restablecer = new Button { Content = Tema.T("Restablecer sección", "Reset section") };
        readonly TextBox _buscar = new TextBox { Height = 28 };
        readonly ScrollViewer _zona = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        readonly Dictionary<string, DispatcherTimer> _esperas = new Dictionary<string, DispatcherTimer>();
        readonly Dictionary<string, Action> _pendientes = new Dictionary<string, Action>();
        readonly Border _novedad = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Margin = new Thickness(26, 0, 26, 14), Padding = new Thickness(16, 12, 14, 12), Visibility = Visibility.Collapsed };
        readonly Button _version = new Button();
        Mod _mod; Seccion _seccion;

        public Ventana(Datos datos)
        {
            _datos = datos;
            Title = Tema.T("Ajustes de macOS Suite", "macOS Suite Settings");
            Width = 860; Height = 640; MinWidth = 700; MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/icono.png"));
            Tema.Marco(this);

            var raiz = new Grid();
            raiz.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(228) });
            raiz.ColumnDefinitions.Add(new ColumnDefinition());
            var lateral = new DockPanel { Margin = new Thickness(12) };
            var arriba = new StackPanel();
            arriba.Children.Add(Tema.Semaforo(this));
            var campo = new Grid { Margin = new Thickness(0, 16, 0, 10) };
            var pista = Tema.Texto(Tema.T("Buscar", "Search"), 13, "Tenue"); pista.Margin = new Thickness(11, 5, 0, 0); pista.IsHitTestVisible = false;
            AutomationProperties.SetName(_buscar, pista.Text);
            _buscar.TextChanged += (s, e) => { pista.Visibility = _buscar.Text == "" ? Visibility.Visible : Visibility.Hidden; Mostrar(); };
            campo.Children.Add(_buscar); campo.Children.Add(pista); arriba.Children.Add(campo);
            DockPanel.SetDock(arriba, Dock.Top); lateral.Children.Add(arriba);
            var pie = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            _marcha.SetResourceReference(StyleProperty, "Boton"); _marcha.Margin = new Thickness(0, 6, 0, 0); _marcha.Click += async (s, e) => await CambiarMarcha();
            var cafe = new Button { Content = Tema.T("Invítame un café ☕", "Buy me a coffee ☕"), Margin = new Thickness(0, 6, 0, 0) };
            cafe.SetResourceReference(StyleProperty, "Boton"); cafe.Click += (s, e) => Process.Start(new ProcessStartInfo(Donar) { UseShellExecute = true });
            _version.SetResourceReference(StyleProperty, "Boton"); _version.Margin = new Thickness(0, 6, 0, 0); _version.Click += async (s, e) => await Buscar(true);
            _version.Content = Tema.T("Buscar actualizaciones", "Check for updates");
            pie.Children.Add(_estado); pie.Children.Add(_marcha); pie.Children.Add(_version); pie.Children.Add(cafe);
            DockPanel.SetDock(pie, Dock.Bottom); lateral.Children.Add(pie);
            lateral.Children.Add(new ScrollViewer { Content = _lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            var fondo = new Border { Child = lateral }; fondo.SetResourceReference(Border.BackgroundProperty, "Lateral"); Tema.Arrastrable(fondo, this);
            raiz.Children.Add(fondo);

            var derecha = new DockPanel();
            var cabeza = new DockPanel { Margin = new Thickness(26, 18, 26, 12), Background = Brushes.Transparent };
            _restablecer.SetResourceReference(StyleProperty, "Boton"); _restablecer.Click += (s, e) => Restablecer();
            DockPanel.SetDock(_restablecer, Dock.Right); cabeza.Children.Add(_restablecer); cabeza.Children.Add(_titulo);
            var tira = new Border { Child = cabeza, Background = Brushes.Transparent }; Tema.Arrastrable(tira, this);
            DockPanel.SetDock(tira, Dock.Top); derecha.Children.Add(tira);
            _aviso.Margin = new Thickness(28, 0, 26, 10); _aviso.Visibility = Visibility.Collapsed; DockPanel.SetDock(_aviso, Dock.Top); derecha.Children.Add(_aviso);
            _novedad.SetResourceReference(Border.BackgroundProperty, "Tarjeta"); _novedad.SetResourceReference(Border.BorderBrushProperty, "Acento");
            DockPanel.SetDock(_novedad, Dock.Top); derecha.Children.Add(_novedad);
            _zona.Content = _contenido; derecha.Children.Add(_zona);
            Grid.SetColumn(derecha, 1); raiz.Children.Add(derecha);
            Content = raiz;

            foreach (var mod in _datos.Lista)
            {
                if (_datos.Lista.Count > 1) { var t = Tema.Texto(Tema.T(mod.es, mod.en), 11, "Tenue", true); t.Margin = new Thickness(8, 10, 0, 4); _lista.Children.Add(t); }
                foreach (var s in mod.secciones) _lista.Children.Add(Boton(mod, s));
            }
            _lista.Children.Add(Boton(null, new Seccion { clave = "apps", es = "Apps recomendadas", en = "Recommended apps", ajustes = new List<Ajuste>() }));
            _lista.Children.OfType<RadioButton>().First().IsChecked = true;
            var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; reloj.Tick += (s, e) => Estado(); reloj.Start(); Estado();
            KeyDown += (s, e) => { if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) _buscar.Focus(); else if (e.Key == Key.W && Keyboard.Modifiers == ModifierKeys.Control) Close(); };
            Closing += (s, e) => { foreach (var p in _pendientes.Values.ToList()) p(); };
            if (Actualizar.Fuente != null || (!_datos.Prueba && Actualizar.Automatico)) Loaded += async (s, e) => await Buscar(false);
        }

        async Task Buscar(bool pedido)
        {
            _version.IsEnabled = false; if (pedido) _version.Content = Tema.T("Buscando…", "Checking…");
            Novedad n = null; Exception mal = null;
            await Task.Run(() => { try { n = Actualizar.Buscar(); } catch (Exception e) { mal = e; } });
            _version.IsEnabled = true;
            _version.Content = n != null || mal != null || !pedido ? Tema.T("Buscar actualizaciones", "Check for updates") : Tema.T("Está al día", "Up to date");
            if (mal != null) { if (pedido || mal is System.IO.InvalidDataException) Avisar(Tema.T("No se pudo buscar: ", "Couldn't check: ") + mal.Message); return; }
            if (pedido) _aviso.Visibility = Visibility.Collapsed;
            if (n != null) Ofrecer(n);
        }

        void Ofrecer(Novedad n)
        {
            var g = new DockPanel();
            var b = new Button { Content = Tema.T("Actualizar", "Update"), MinWidth = 104, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            b.SetResourceReference(StyleProperty, "Principal"); DockPanel.SetDock(b, Dock.Right); g.Children.Add(b);
            var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            p.Children.Add(Tema.Texto(Tema.T("Hay una versión nueva: ", "A new version is available: ") + n.version, 13, fuerte: true));
            var notas = Tema.Texto(Tema.T(n.notas, string.IsNullOrEmpty(n.notasEn) ? n.notas : n.notasEn) ?? "", 11.5, "Tenue"); notas.Margin = new Thickness(0, 3, 0, 0); p.Children.Add(notas);
            g.Children.Add(p);
            _novedad.Child = g; _novedad.Visibility = Visibility.Visible;
            b.Click += async (s, e) =>
            {
                b.IsEnabled = false; _aviso.Visibility = Visibility.Collapsed;
                Exception mal = null;
                await Task.Run(() => { try { Actualizar.Instalar(n, v => Dispatcher.BeginInvoke(new Action(() => b.Content = $"{v * 100:0} %"))); } catch (Exception x) { mal = x; } });
                if (mal == null) { Close(); return; }  // sigue el instalador
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
                b.IsEnabled = true; b.Content = Tema.T("Actualizar", "Update");
                if (!(mal is System.ComponentModel.Win32Exception w && w.NativeErrorCode == 1223)) Avisar(Tema.T("No se pudo actualizar: ", "Couldn't update: ") + mal.Message);  // 1223: dijo que no
            };
        }

        RadioButton Boton(Mod mod, Seccion s)
        {
            var fila = new StackPanel { Orientation = Orientation.Horizontal };
            var (glifo, color) = Iconos.TryGetValue(s.clave, out var i) ? i : ("\uE713", "#8E8E93");
            fila.Children.Add(new Border
            {
                Width = 21, Height = 21, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 9, 0), Background = (Brush)new BrushConverter().ConvertFromString(color),
                Child = new TextBlock { Text = glifo, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 12, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            var texto = new TextBlock { Text = s.Titulo, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
            var b = new RadioButton { Content = fila, GroupName = "secciones" };
            texto.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = b });
            fila.Children.Add(texto);
            b.SetResourceReference(StyleProperty, "Seccion"); AutomationProperties.SetName(b, s.Titulo);
            b.Checked += (o, e) => { _mod = mod; _seccion = s; if (_buscar.Text != "") _buscar.Text = ""; else Mostrar(); };
            return b;
        }

        static string Plano(string t) => new string((t ?? "").Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

        void Mostrar()
        {
            if (_seccion == null) return;
            _contenido.Children.Clear(); _zona.ScrollToTop();
            var busca = Plano(_buscar.Text.Trim());
            _restablecer.Visibility = busca == "" && _mod != null ? Visibility.Visible : Visibility.Hidden;
            _titulo.Text = busca == "" ? _seccion.Titulo : Tema.T("Resultados", "Results");
            if (busca == "") { _contenido.Children.Add(_mod == null ? Arke() : Tarjeta(_mod, _seccion.ajustes)); return; }
            bool hay = false;
            foreach (var mod in _datos.Lista) foreach (var s in mod.secciones)
                {
                    var ok = s.ajustes.Where(a => busca.Split(' ').All(p => Plano(a.Nombre + " " + a.Ayuda + " " + s.Titulo).Contains(p))).ToList();
                    if (ok.Count == 0) continue;
                    hay = true;
                    var t = Tema.Texto(s.Titulo, 12, "Tenue", true); t.Margin = new Thickness(4, 6, 0, 6); _contenido.Children.Add(t); _contenido.Children.Add(Tarjeta(mod, ok));
                }
            if (!hay) _contenido.Children.Add(Tema.Texto(Tema.T("Ningún ajuste coincide.", "No setting matches."), 13, "Tenue"));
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
            var g = new DockPanel { Margin = new Thickness(16, 14, 14, 14) };
            var boton = new Button { Content = donde != null ? Tema.T("Abrir", "Open") : Tema.T("Descargar", "Download"), MinWidth = 104, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            boton.SetResourceReference(StyleProperty, donde != null ? "Boton" : "Principal"); DockPanel.SetDock(boton, Dock.Right); g.Children.Add(boton);
            AutomationProperties.SetName(boton, boton.Content + " Arke");
            boton.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(donde ?? "https://github.com/Koimsurai/Arke") { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception x) { Avisar(x.Message); }
            };
            var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            p.Children.Add(Tema.Texto("Arke", 13, fuerte: true));
            var d = Tema.Texto(Tema.T("Explorador de archivos rápido, con pestañas y vistas previas. Es gratis, de código abierto y de otro proyecto: se descarga desde su página de GitHub.",
                "Fast file explorer with tabs and previews. It is free, open source and from another project: you get it from its GitHub page."), 11.5, "Tenue");
            d.Margin = new Thickness(0, 3, 0, 0); p.Children.Add(d); g.Children.Add(p);
            var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Child = g };
            b.SetResourceReference(Border.BackgroundProperty, "Tarjeta"); b.SetResourceReference(Border.BorderBrushProperty, "Linea");
            return b;
        }

        Border Tarjeta(Mod mod, List<Ajuste> ajustes)
        {
            var filas = new StackPanel();
            foreach (var a in ajustes)
            {
                if (filas.Children.Count > 0) { var l = new Border { Height = 1, Margin = new Thickness(16, 0, 0, 0) }; l.SetResourceReference(Border.BackgroundProperty, "Linea"); filas.Children.Add(l); }
                filas.Children.Add(Fila(mod, a));
            }
            var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Child = filas, Margin = new Thickness(0, 0, 0, 14) };
            b.SetResourceReference(Border.BackgroundProperty, "Tarjeta"); b.SetResourceReference(Border.BorderBrushProperty, "Linea");
            return b;
        }

        UIElement Fila(Mod mod, Ajuste a)
        {
            var g = new Grid { Margin = new Thickness(16, 11, 14, 11) };
            var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
            textos.Children.Add(Tema.Texto(a.Nombre));
            if (!string.IsNullOrEmpty(a.Ayuda)) { var d = Tema.Texto(a.Ayuda, 11.5, "Tenue"); d.Margin = new Thickness(0, 2, 0, 0); textos.Children.Add(d); }
            var control = Control(mod, a);
            AutomationProperties.SetName(control, a.Nombre);
            if (a.tipo == "lista" || (a.tipo == "texto" && a.clave.EndsWith(".hiddenApps")))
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
            return g;
        }

        FrameworkElement Control(Mod mod, Ajuste a)
        {
            var valor = _datos.Leer(mod, a);
            if (a.tipo == "si")
            {
                var c = new CheckBox { IsChecked = (bool)valor }; c.SetResourceReference(StyleProperty, "Interruptor");
                c.Click += (s, e) => { if (!Guardar(mod, a, c.IsChecked == true)) c.IsChecked = !(c.IsChecked == true); };
                return c;
            }
            if (a.opciones != null && a.opciones.Count > 0)
            {
                var c = new ComboBox { ItemsSource = a.opciones, MinWidth = 150, MaxWidth = 280, Height = 30 };
                c.SelectedItem = a.opciones.FirstOrDefault(o => o.valor == valor.ToString()) ?? a.opciones[0];
                c.SelectionChanged += (s, e) => Guardar(mod, a, ((Opcion)c.SelectedItem).valor);
                c.PreviewMouseWheel += (s, e) => { if (!c.IsDropDownOpen) { e.Handled = true; _zona.ScrollToVerticalOffset(_zona.VerticalOffset - e.Delta / 2.0); } };
                return c;
            }
            if (a.tipo == "numero")
            {
                var caja = new TextBox { Text = valor.ToString(), Width = 64, Height = 28, TextAlignment = TextAlignment.Right };
                bool hayMargen = a.Margen(out int min, out int max), propio = false;
                Slider barra = null;
                void Poner(int n) { propio = true; caja.Text = n.ToString(); if (barra != null) barra.Value = n; propio = false; }
                void DeCaja()
                {
                    if (!int.TryParse(caja.Text, out int n) || n < 0 || n > 100000) { Poner((int)_datos.Leer(mod, a)); return; }
                    if (hayMargen) n = Math.Max(min, Math.Min(max, n));
                    Poner(n);
                    if (n != (int)_datos.Leer(mod, a)) Guardar(mod, a, n);
                }
                caja.LostKeyboardFocus += (s, e) => DeCaja();
                caja.KeyDown += (s, e) => { if (e.Key == Key.Enter) DeCaja(); };
                caja.PreviewTextInput += (s, e) => e.Handled = !e.Text.All(char.IsDigit);
                AutomationProperties.SetName(caja, a.Nombre);
                if (!hayMargen) return caja;
                barra = new Slider { Minimum = min, Maximum = max, Value = (int)valor, Width = 150, Margin = new Thickness(0, 0, 10, 0), SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(barra, a.Nombre);
                barra.ValueChanged += (s, e) => { if (propio) return; int n = (int)Math.Round(barra.Value); caja.Text = n.ToString(); Luego(mod, a, () => n); };
                var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(barra); p.Children.Add(caja);
                return p;
            }
            if (a.clave.EndsWith(".aiKey"))
            {
                var c = new PasswordBox { Password = valor.ToString(), Width = 220, Height = 28 };
                c.PasswordChanged += (s, e) => Luego(mod, a, () => c.Password.Trim());
                return c;
            }
            bool largo = a.tipo == "lista" || a.clave.EndsWith(".hiddenApps"), color = System.Text.RegularExpressions.Regex.IsMatch(a.defecto?.ToString() ?? "", "^#[0-9A-Fa-f]{6}$");
            var t = new TextBox { Text = valor.ToString(), Width = largo ? double.NaN : color ? 96 : 220, Height = largo ? 84 : 28, AcceptsReturn = a.tipo == "lista", TextWrapping = largo ? TextWrapping.Wrap : TextWrapping.NoWrap, VerticalScrollBarVisibility = largo ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden };
            AutomationProperties.SetName(t, a.Nombre);
            if (!color) { t.TextChanged += (s, e) => Luego(mod, a, () => t.Text); return t; }
            var muestra = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 8, 0), BorderThickness = new Thickness(1) };
            muestra.SetResourceReference(Border.BorderBrushProperty, "Borde");
            bool Pintar() { try { muestra.Background = (Brush)new BrushConverter().ConvertFromString(t.Text.Trim()); return t.Text.Trim().StartsWith("#"); } catch (FormatException) { return false; } }
            Pintar(); t.TextChanged += (s, e) => { if (Pintar()) Luego(mod, a, () => t.Text.Trim()); };
            var fila = new StackPanel { Orientation = Orientation.Horizontal }; fila.Children.Add(muestra); fila.Children.Add(t);
            return fila;
        }

        // Mientras se arrastra o se escribe, se guarda al parar.
        void Luego(Mod mod, Ajuste a, Func<object> valor)
        {
            var id = mod.id + a.clave;
            if (_esperas.TryGetValue(id, out var viejo)) viejo.Stop();
            var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            void Ya() { reloj.Stop(); _esperas.Remove(id); _pendientes.Remove(id); Guardar(mod, a, valor()); }
            _pendientes[id] = Ya; reloj.Tick += (s, e) => Ya(); _esperas[id] = reloj; reloj.Start();
        }

        bool Guardar(Mod mod, Ajuste a, object valor)
        {
            try { _datos.Guardar(mod, a, valor); _aviso.Visibility = Visibility.Collapsed; return true; }
            catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is System.IO.IOException)
            { Avisar(Tema.T("No se pudo guardar: ", "Couldn't save: ") + e.Message); return false; }
        }
        void Avisar(string t) { _aviso.Text = t; _aviso.Visibility = Visibility.Visible; }

        void Restablecer()
        {
            foreach (var a in _seccion.ajustes) if (!Guardar(_mod, a, _datos.Defecto(a))) return;
            Mostrar();
        }

        void Estado()
        {
            var m = _datos.EnMarcha();
            _estado.Text = $"{Actualizar.Texto} · " + (m == null ? Tema.T("No instalado", "Not installed") : m == true ? Tema.T("En marcha", "Running") + (_datos.ConWindhawk() ? Tema.T(" · con Windhawk", " · with Windhawk") : "") : Tema.T("Cerrado", "Closed"));
            _marcha.Content = m == true ? Tema.T("Salir de macOS Suite", "Quit macOS Suite") : Tema.T("Abrir macOS Suite", "Open macOS Suite");
            _marcha.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible;
        }

        async Task CambiarMarcha()
        {
            bool abrir = _datos.EnMarcha() != true;
            _marcha.IsEnabled = false;
            try { await Task.Run(() => Datos.Poner(abrir)); _aviso.Visibility = Visibility.Collapsed; }
            catch (Exception e) when (e is InvalidOperationException || e is System.ServiceProcess.TimeoutException || e is System.ComponentModel.Win32Exception)
            { Avisar((abrir ? Tema.T("No se pudo abrir: ", "Couldn't open: ") : Tema.T("No se pudo salir: ", "Couldn't quit: ")) + (e.InnerException ?? e).Message); }
            _marcha.IsEnabled = true; Estado();
        }
    }
}
