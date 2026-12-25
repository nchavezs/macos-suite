using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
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

        public static void Aplicar(ResourceDictionary r)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                Oscuro = k?.GetValue("AppsUseLightTheme") is int claro && claro == 0;
            void C(string n, string oscuro, string claro) => r[n] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Oscuro ? oscuro : claro));
            C("Fondo", "#1E1E1E", "#F5F5F7"); C("Lateral", "#2A2A2C", "#E8E8EB"); C("Tarjeta", "#2A2A2C", "#FFFFFF");
            C("Texto", "#F2F2F4", "#1D1D1F"); C("Tenue", "#A0A0A6", "#6E6E73"); C("Borde", "#26FFFFFF", "#1F000000");
            C("Campo", "#1A1A1C", "#FFFFFF"); C("BotonFondo", "#3A3A3D", "#FFFFFF"); C("Menu", "#323234", "#FFFFFF");
            C("Apagado", "#55555A", "#C7C7CC"); C("Encima", "#14FFFFFF", "#0F000000"); C("Acento", "#0A84FF", "#0071E3");
            C("Foco", "#66B5FF", "#66A9F0"); C("Linea", "#14FFFFFF", "#14000000");
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

        // Sin barra de título: el contenido llega arriba, con las esquinas de Windows 11.
        public static void Marco(Window w)
        {
            w.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            w.SetResourceReference(Control.BackgroundProperty, "Fondo");
            System.Windows.Shell.WindowChrome.SetWindowChrome(w, new System.Windows.Shell.WindowChrome
            { CaptionHeight = 0, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(-1), ResizeBorderThickness = new Thickness(w.ResizeMode == ResizeMode.NoResize ? 0 : 6), UseAeroCaptionButtons = false });
            w.SourceInitialized += (s, e) =>
            {
                var h = new WindowInteropHelper(w).Handle;
                int oscuro = Oscuro ? 1 : 0, redondas = 2;
                DwmSetWindowAttribute(h, 20, ref oscuro, 4);
                DwmSetWindowAttribute(h, 33, ref redondas, 4);
            };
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
