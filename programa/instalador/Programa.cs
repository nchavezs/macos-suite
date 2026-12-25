using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
                catch (Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "macOS-Suite-error.txt"), e.ToString()); return 1; }
            }
            var app = new Application();
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Estilo.xaml") });
            Tema.Aplicar(app.Resources);
            return app.Run(new Ventana(quitar, args.Contains("--actualizar") && Instalacion.Instalado));
        }
    }

    class Ventana : Window
    {
        readonly bool _quitar;
        readonly StackPanel _cuerpo = new StackPanel { Margin = new Thickness(44, 0, 44, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly StackPanel _pie = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 28) };
        bool _trabajando;

        public Ventana(bool quitar, bool ya)
        {
            _quitar = quitar;
            Title = quitar ? Tema.T("Desinstalar macOS Suite", "Uninstall macOS Suite") : Tema.T("Instalar macOS Suite", "Install macOS Suite");
            Width = 520; Height = 560; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Icon = BitmapFrame.Create(new Uri("pack://application:,,,/icono.png"));
            Tema.Marco(this);
            var raiz = new Grid { Background = Brushes.Transparent };
            Tema.Arrastrable(raiz, this);
            var semaforo = Tema.Semaforo(this); semaforo.Margin = new Thickness(16, 14, 0, 0); semaforo.VerticalAlignment = VerticalAlignment.Top; semaforo.HorizontalAlignment = HorizontalAlignment.Left;
            _pie.VerticalAlignment = VerticalAlignment.Bottom;
            var centro = new Grid { Margin = new Thickness(0, 36, 0, 84) }; centro.Children.Add(_cuerpo);
            raiz.Children.Add(centro); raiz.Children.Add(_pie); raiz.Children.Add(semaforo);
            Content = raiz;
            Closing += (s, e) => e.Cancel = _trabajando;
            // Con la ventana ya en marcha: antes, lo que sigue al trabajo volvía por otro hilo y el instalador se cerraba.
            if (ya && Instalacion.Impedimento() == null) Loaded += (s, e) => Trabajar(p => Instalacion.Instalar(false, p)); else Inicio();
        }

        void Cabeza(string titulo, string texto)
        {
            _cuerpo.Children.Clear(); _pie.Children.Clear();
            _cuerpo.Children.Add(new Image { Source = new BitmapImage(new Uri("pack://application:,,,/icono.png")), Width = 116, Height = 116, Margin = new Thickness(0, 0, 0, 12) });
            var t = Tema.Texto(titulo, 24, fuerte: true); t.TextAlignment = TextAlignment.Center; _cuerpo.Children.Add(t);
            var d = Tema.Texto(texto, 13, "Tenue"); d.TextAlignment = TextAlignment.Center; d.Margin = new Thickness(0, 8, 0, 18); _cuerpo.Children.Add(d);
        }
        Button Boton(string texto, bool principal, Action hacer)
        {
            var b = new Button { Content = texto, MinWidth = 128, Height = 34, Margin = new Thickness(5, 0, 5, 0), IsDefault = principal };
            b.SetResourceReference(StyleProperty, principal ? "Principal" : "Boton"); b.Click += (s, e) => hacer(); _pie.Children.Add(b); return b;
        }
        CheckBox Opcion(StackPanel en, string texto, string ayuda, bool si)
        {
            var c = new CheckBox { IsChecked = si, VerticalAlignment = VerticalAlignment.Center }; c.SetResourceReference(StyleProperty, "Interruptor");
            System.Windows.Automation.AutomationProperties.SetName(c, texto);
            var g = new DockPanel { Margin = new Thickness(16, 11, 14, 11) }; DockPanel.SetDock(c, Dock.Right); g.Children.Add(c);
            var p = new StackPanel { Margin = new Thickness(0, 0, 14, 0) }; p.Children.Add(Tema.Texto(texto)); if (ayuda != null) p.Children.Add(Tema.Texto(ayuda, 11.5, "Tenue")); g.Children.Add(p);
            en.Children.Add(g); return c;
        }
        StackPanel Tarjeta()
        {
            var p = new StackPanel(); var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Child = p };
            b.SetResourceReference(Border.BackgroundProperty, "Tarjeta"); b.SetResourceReference(Border.BorderBrushProperty, "Linea"); _cuerpo.Children.Add(b); return p;
        }

        void Inicio()
        {
            if (_quitar)
            {
                Cabeza(Tema.T("Desinstalar macOS Suite", "Uninstall macOS Suite"), Tema.T("Windows volverá a su aspecto de siempre.", "Windows will go back to its usual look."));
                var borrar = Opcion(Tarjeta(), Tema.T("Borrar también mis ajustes e iconos", "Also delete my settings and icons"), null, false);
                Boton(Tema.T("Cancelar", "Cancel"), false, Close);
                Boton(Tema.T("Desinstalar", "Uninstall"), true, () => { bool todo = borrar.IsChecked == true; Trabajar(p => Instalacion.Desinstalar(todo, p)); });
                return;
            }
            bool hay = Instalacion.Instalado;
            Cabeza("macOS Suite", Tema.T("Barra de menús, Dock, Launchpad, animación Genie y notificaciones tipo isla para Windows 10 y 11.", "Menu bar, Dock, Launchpad, Genie animation and island notifications for Windows 10 and 11."));
            var no = Instalacion.Impedimento();
            if (no != null) { _cuerpo.Children.Add(Tema.Texto(no, 13, fuerte: true)); Boton(Tema.T("Cerrar", "Close"), true, Close); return; }
            CheckBox traer = null;
            bool activo = Instalacion.ActivosEnWindhawk().Count > 0;
            if (activo || Instalacion.AjustesPorTraer())
                traer = Opcion(Tarjeta(), Tema.T("Traer mis ajustes de Windhawk", "Bring my settings from Windhawk"),
                    activo ? Tema.T("Lo tienes activo en Windhawk: se apagará allí para que no choquen. Tus otros mods no cambian.", "It is on in Windhawk: it will be turned off there so they don't clash. Your other mods don't change.")
                           : Tema.T("Los que tenías puestos allí para este mod.", "The ones you had there for this mod."), Instalacion.AjustesPorTraer());
            Boton(Tema.T("Cancelar", "Cancel"), false, Close);
            Boton(hay ? Tema.T("Actualizar", "Update") : Tema.T("Instalar", "Install"), true, () => { bool si = traer?.IsChecked == true; Trabajar(p => Instalacion.Instalar(si, p)); });
        }

        async void Trabajar(Action<Action<string, double>> tarea)
        {
            _trabajando = true;
            Cabeza(Title, "");
            var texto = (TextBlock)_cuerpo.Children[2];
            var via = new Grid { Height = 6, Width = 300 };
            var fondo = new Border { CornerRadius = new CornerRadius(3) }; fondo.SetResourceReference(Border.BackgroundProperty, "Apagado");
            var barra = new Border { CornerRadius = new CornerRadius(3), Width = 0, HorizontalAlignment = HorizontalAlignment.Left }; barra.SetResourceReference(Border.BackgroundProperty, "Acento");
            via.Children.Add(fondo); via.Children.Add(barra); _cuerpo.Children.Add(via);
            void Paso(string t, double n) => Dispatcher.Invoke(() => { texto.Text = t; barra.BeginAnimation(WidthProperty, new DoubleAnimation(300 * n, TimeSpan.FromMilliseconds(400)) { EasingFunction = new CubicEase() }); });
            Exception mal = null;
            await Task.Run(() => { try { tarea(Paso); } catch (Exception e) { mal = e; } });
            _trabajando = false;
            if (mal != null)
            {
                Cabeza(Tema.T("No se pudo terminar", "Couldn't finish"), (mal.InnerException ?? mal).Message);
                Boton(Tema.T("Cerrar", "Close"), false, Close); Boton(Tema.T("Reintentar", "Try again"), true, Inicio); return;
            }
            if (_quitar) { Cabeza(Tema.T("Desinstalado", "Uninstalled"), Tema.T("Si algún archivo estaba en uso, se borrará al reiniciar.", "Any file that was in use is deleted when you restart.")); Boton(Tema.T("Cerrar", "Close"), true, Close); return; }
            Cabeza(Tema.T("Listo", "All set"), Tema.T("Los ajustes están en el menú de la manzana y en Inicio.", "The settings are in the apple menu and in Start."));
            Boton(Tema.T("Cerrar", "Close"), false, Close);
            Boton(Tema.T("Abrir ajustes", "Open settings"), true, () => { Instalacion.AbrirAjustes(); Close(); });
        }
    }
}
