using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace MacSuite
{
    // Lo común a la ventana de ajustes y al instalador: idioma, colores y marco de la ventana.
    static class Tema
    {
        public static readonly bool Es = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
        public static string T(string es, string en) => Es ? es : en;
        public static bool Oscuro { get; private set; }
        public static bool? Forzado;  // --prueba --claro / --oscuro
        public static bool? Elegido;  // el tema de Inicio; null: el de Windows

        public static readonly FontFamily Signos = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        // vidrio: la ventana deja pasar, desenfocado, lo que tiene detrás (si Windows sabe hacerlo).
        public static void Aplicar(ResourceDictionary r, bool vidrio = false)
        {
            vidrio &= Vidrio;
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                Oscuro = k?.GetValue("AppsUseLightTheme") is int claro && claro == 0;
            Oscuro = Forzado ?? Elegido ?? Oscuro;
            void C(string n, string oscuro, string claro) => r[n] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Oscuro ? oscuro : claro));
            // Los del icono: el verde del canto del vidrio. Son también los del instalador.
            C("Fondo", vidrio ? "#00000000" : "#161A1A", vidrio ? "#00FFFFFF" : "#FAFBFB");
            C("Hoja", vidrio ? "#DB131817" : "#161A1A", vidrio ? "#E8F8FAF9" : "#FAFBFB"); C("Tarjeta", vidrio ? "#14FFFFFF" : "#1F2525", vidrio ? "#D9FFFFFF" : "#F0F4F3");
            C("Elegido", "#3B4846", "#FFFFFF"); C("Muelle", vidrio ? "#17FFFFFF" : "#222928", "#FFFFFF");
            C("Texto", "#F1F5F4", "#141A19"); C("Tenue", "#A9B5B2", "#53605D"); C("Borde", "#26FFFFFF", "#24102A24");
            C("Campo", "#0F1312", "#FFFFFF"); C("BotonFondo", "#262D2D", "#FFFFFF"); C("Menu", "#232A29", "#FFFFFF");
            C("Apagado", "#4A5553", "#B4C0BD"); C("Encima", "#14FFFFFF", "#0F0B2A23"); C("Acento", "#8FDDC3", "#136B57"); C("SobreAcento", "#0C1714", "#FFFFFF");
            C("Foco", "#C9F3E5", "#0B4A3C"); C("Linea", "#17FFFFFF", "#1A0B2A23");
        }

        static bool Vidrio
        {
            get
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    return !SystemParameters.HighContrast && int.TryParse(k?.GetValue("CurrentBuildNumber") as string, out int n) && n >= 22621;
            }
        }

        public static void Repintar(Window w)
        {
            bool antes = Oscuro; Aplicar(Application.Current.Resources, true); if (antes == Oscuro) return;
            var h = new WindowInteropHelper(w).Handle; int v = Oscuro ? 1 : 0; if (h != IntPtr.Zero) DwmSetWindowAttribute(h, 20, ref v, 4);
        }

        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

        // Sin barra de título: el contenido llega arriba, con las esquinas de Windows 11.
        public static void Marco(Window w, bool vidrio = false)
        {
            w.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            w.FontSize = 13; w.SetResourceReference(Control.ForegroundProperty, "Texto");
            w.SetResourceReference(Control.BackgroundProperty, "Fondo");
            System.Windows.Shell.WindowChrome.SetWindowChrome(w, new System.Windows.Shell.WindowChrome
            { CaptionHeight = 0, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(w.ResizeMode == ResizeMode.CanResize ? 6 : 0), UseAeroCaptionButtons = false });
            w.SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(w).Handle;
                int oscuro = Oscuro ? 1 : 0, redondas = 2, acrilico = 3;
                DwmSetWindowAttribute(h, 20, ref oscuro, 4);
                DwmSetWindowAttribute(h, 33, ref redondas, 4);
                if (!vidrio) return;
                SetWindowLong(h, -16, GetWindowLong(h, -16) & ~0x80000);  // WS_SYSMENU: con el vidrio se verían detrás los botones de Windows
                if (Vidrio) { HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = Colors.Transparent; DwmSetWindowAttribute(h, 38, ref acrilico, 4); }
                // Windows cambió entre claro y oscuro.
                UserPreferenceChangedEventHandler cambio = (o, x) =>
                {
                    if (x.Category == UserPreferenceCategory.General) w.Dispatcher.BeginInvoke(new Action(() => Repintar(w)));
                };
                SystemEvents.UserPreferenceChanged += cambio; w.Closed += (o, x) => SystemEvents.UserPreferenceChanged -= cambio;
            };
        }

        // Minimizar y cerrar, como los de Windows. Van arriba a la derecha, pegados a la esquina.
        public static Panel Controles(Window w)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
            void Control(string estilo, string signo, string nombre, Action hacer)
            {
                var b = new Button { Content = signo, ToolTip = nombre };
                b.SetResourceReference(FrameworkElement.StyleProperty, estilo);
                System.Windows.Automation.AutomationProperties.SetName(b, nombre);
                b.Click += (s, e) => hacer();
                p.Children.Add(b);
            }
            Control("Control", "\uE921", T("Minimizar", "Minimize"), () => w.WindowState = WindowState.Minimized);
            Control("ControlCerrar", "\uE8BB", T("Cerrar", "Close"), w.Close);
            return p;
        }

        // Los tres botones de macOS.
        public static Panel Semaforo(Window w)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 0, 0) };
            void Punto(string color, string signo, string nombre, Action hacer)
            {
                var g = new Grid { Width = 13, Height = 13, Margin = new Thickness(0, 0, 8, 0), Background = Brushes.Transparent, ToolTip = nombre };
                System.Windows.Automation.AutomationProperties.SetName(g, nombre);
                g.Children.Add(new Ellipse { Fill = (Brush)new BrushConverter().ConvertFromString(hacer == null ? "#8E8E93" : color) });
                var t = new TextBlock { Text = signo, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 7, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Hidden };
                g.Children.Add(t);
                if (hacer != null)
                {
                    p.MouseEnter += (s, e) => t.Visibility = Visibility.Visible;
                    p.MouseLeave += (s, e) => t.Visibility = Visibility.Hidden;
                    g.MouseLeftButtonDown += (s, e) => e.Handled = true;
                    g.MouseLeftButtonUp += (s, e) => hacer();
                }
                p.Children.Add(g);
            }
            Punto("#FF5F57", "\uE8BB", T("Cerrar", "Close"), w.Close);
            Punto("#FEBC2E", "\uE921", T("Minimizar", "Minimize"), () => w.WindowState = WindowState.Minimized);
            Punto("#28C840", "\uE922", T("Agrandar", "Zoom"), w.ResizeMode == ResizeMode.NoResize ? (Action)null : () => w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            return p;
        }

        // ---- Movimiento: corto, y nada si Windows tiene las animaciones apagadas ----

        static readonly IEasingFunction Frena = new QuinticEase { EasingMode = EasingMode.EaseOut };

        public static void Animar(DependencyObject o, DependencyProperty p, double a, int ms, Action fin = null)
        {
            var que = (IAnimatable)o;
            if (ms == 0 || !SystemParameters.ClientAreaAnimation) { que.BeginAnimation(p, null); o.SetValue(p, a); fin?.Invoke(); return; }
            var m = new DoubleAnimation(a, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Frena };
            if (fin != null) m.Completed += (s, e) => fin();
            que.BeginAnimation(p, m);
        }

        public static void Aparecer(FrameworkElement f) { Animar(f, UIElement.OpacityProperty, 0.35, 0); Animar(f, UIElement.OpacityProperty, 1, 130); }

        // Lleva algo hacia arriba en la zona que se desplaza, a medida que haya sitio.
        static readonly DependencyProperty Sitio = DependencyProperty.RegisterAttached("Sitio", typeof(double), typeof(Tema), new PropertyMetadata(0.0, (o, e) => ((ScrollViewer)o).ScrollToVerticalOffset((double)e.NewValue)));
        public static void Subir(ScrollViewer zona, FrameworkElement f, double hueco)
        {
            zona.BeginAnimation(Sitio, null); zona.SetValue(Sitio, zona.VerticalOffset);
            Animar(zona, Sitio, zona.VerticalOffset + Math.Max(0, f.TransformToAncestor(zona).Transform(new Point()).Y - hueco), 260, () => { var v = zona.VerticalOffset; zona.BeginAnimation(Sitio, null); zona.SetValue(Sitio, v); });
        }

        // Abre o cierra algo empujando lo de abajo. Se puede cambiar de idea a la mitad.
        static readonly DependencyProperty Meta = DependencyProperty.RegisterAttached("Meta", typeof(object), typeof(Tema));
        public static void Desplegar(FrameworkElement f, bool ver)
        {
            var esta = new object(); f.SetValue(Meta, esta);
            double desde = f.Visibility == Visibility.Visible ? f.ActualHeight : 0;
            f.BeginAnimation(FrameworkElement.HeightProperty, null); f.Height = double.NaN; f.Visibility = Visibility.Visible;
            double hasta = 0;
            if (ver)
            {
                var ancho = (f.Parent as FrameworkElement)?.ActualWidth ?? 0; ancho = Math.Min(ancho > 0 ? ancho : 720, f.MaxWidth + f.Margin.Left + f.Margin.Right);
                f.Measure(new Size(ancho, double.PositiveInfinity)); hasta = Math.Max(0, f.DesiredSize.Height - f.Margin.Top - f.Margin.Bottom);
                if (desde == 0) f.Opacity = 0;
            }
            f.ClipToBounds = true; f.Height = desde;
            Animar(f, UIElement.OpacityProperty, ver ? 1 : 0, ver ? 200 : 130);
            Animar(f, FrameworkElement.HeightProperty, hasta, ver ? 200 : 150, () =>
            {
                if (f.GetValue(Meta) != esta) return;
                f.BeginAnimation(FrameworkElement.HeightProperty, null); f.Height = double.NaN; f.Visibility = ver ? Visibility.Visible : Visibility.Collapsed;
            });
        }

        public static void Arrastrable(UIElement zona, Window w) => zona.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) w.DragMove();
        };

        public static TextBlock Texto(string t, double tam = 13, string color = "Texto", bool fuerte = false)
        {
            var b = new TextBlock { Text = t, FontSize = tam, TextWrapping = TextWrapping.Wrap };
            if (fuerte) b.FontWeight = FontWeights.SemiBold;
            b.SetResourceReference(TextBlock.ForegroundProperty, color);
            return b;
        }
    }
}
