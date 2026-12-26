using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MacSuite
{
    // El escritorio en miniatura del instalador y del Inicio de los ajustes: enseña lo que va a pasar y, mientras se instala, por dónde va.
    // De 0 (la barra de Windows) a 1 (la barra de arriba y el Dock). El Dock se amplía de verdad con el ratón.
    class Escena : Grid
    {
        const double Lado = 34, Hueco = 9, Borde = 11, Suelo = 14;
        readonly double Alto;
        readonly Canvas _lienzo = new Canvas { ClipToBounds = true };
        readonly Border _barra, _dock, _windows, _isla;
        readonly TextBlock _aviso;
        readonly Border[] _fichas = new Border[7];
        readonly double[] _crece = new double[7];
        double _raton = double.NaN, _paseo = -1, _fase;
        TimeSpan _antes; bool _moviendo;

        public UIElement Isla => _isla;  // para las fotos
        static Color C(string s) => (Color)ColorConverter.ConvertFromString(s);
        static Brush B(string s) { var b = new SolidColorBrush(C(s)); b.Freeze(); return b; }
        static Brush Luz(double fuerte, double floja) => new LinearGradientBrush(Color.FromArgb((byte)(fuerte * 255), 255, 255, 255), Color.FromArgb((byte)(floja * 255), 255, 255, 255), 60);

        public Escena(double ancho, double sitio = 106, double redondo = 0, double alto = 256)
        {
            Alto = alto;
            if (redondo > 0) _lienzo.Clip = new RectangleGeometry(new Rect(0, 0, ancho, Alto), redondo, redondo);
            Width = ancho; Height = Alto; Children.Add(_lienzo);
            _lienzo.Background = new LinearGradientBrush(C("#1F4A42"), C("#0B1614"), 65);
            // El fondo: hojas de vidrio, una sobre otra, con la luz en el canto.
            foreach (var (x, y, d, a) in new[] { (ancho * .50, -210.0, 560.0, .20), (ancho * .70, -40.0, 470.0, .16), (-150.0, 20.0, 520.0, .13) })
            {
                var hoja = new Ellipse { Width = d, Height = d, StrokeThickness = 1.2, Stroke = Luz(.34, 0),
                    Fill = new LinearGradientBrush(Color.FromArgb((byte)(a * 255), 0x8F, 0xE0, 0xC6), Color.FromArgb(4, 0x8F, 0xE0, 0xC6), 60) };
                Canvas.SetLeft(hoja, x); Canvas.SetTop(hoja, y); _lienzo.Children.Add(hoja);
            }

            // La barra de tareas de siempre.
            var iconos = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 5; i++) iconos.Children.Add(new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(5, 0, 5, 0), Background = B(i == 0 ? "#B8FFFFFF" : "#59FFFFFF") });
            _windows = new Border { Width = ancho, Height = 26, Background = B("#F0151A19"), Child = iconos };
            Poner(_windows, 0, Alto - 26);

            // La de arriba.
            Border Raya(double w, double op) => new Border { Width = w, Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 9, 0), Background = Brushes.White, Opacity = op, VerticalAlignment = VerticalAlignment.Center };
            var izquierda = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0) };
            izquierda.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 10, 0), Background = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            foreach (var w in new[] { 34.0, 20, 24 }) izquierda.Children.Add(Raya(w, izquierda.Children.Count == 1 ? .95 : .55));
            var derecha = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, sitio, 0) };  // el sitio de los botones de la ventana
            foreach (var w in new[] { 10.0, 10, 38 }) derecha.Children.Add(Raya(w, .7));
            var dentro = new Grid(); dentro.Children.Add(izquierda); dentro.Children.Add(derecha);
            _barra = new Border { Width = ancho, Height = 32, Background = B("#24FFFFFF"), BorderBrush = B("#1FFFFFFF"), BorderThickness = new Thickness(0, 0, 0, 1), Child = dentro };
            Poner(_barra, 0, 0);

            // El Dock.
            _dock = new Border { Height = Lado + 2 * Borde, CornerRadius = new CornerRadius(17), Background = B("#2BFFFFFF"), BorderThickness = new Thickness(1.2), BorderBrush = Luz(.62, .10),
                Effect = new DropShadowEffect { BlurRadius = 26, ShadowDepth = 9, Direction = 270, Opacity = .38, Color = Colors.Black } };
            Poner(_dock, 0, Alto - Suelo - Lado - 2 * Borde);
            string[] tonos = { "#F6FBF9", "#8FDDC3", "#2C6F60", "#F1C27B", "#101817", "#CFE9E1", "#5FAE98" };
            for (int i = 0; i < _fichas.Length; i++)
            {
                _fichas[i] = new Border { Background = B(tonos[i]), BorderBrush = Luz(.5, .04), BorderThickness = new Thickness(.8), RenderTransform = new TranslateTransform() };
                _lienzo.Children.Add(_fichas[i]);
            }

            // El aviso, que sale de arriba al terminar.
            _aviso = new TextBlock { Foreground = Brushes.White, FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            var marca = new Path { Data = Geometry.Parse("M0,4.6 L3.6,8.2 L10.4,0.8"), Stroke = B("#8FDDC3"), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var fila = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; fila.Children.Add(marca); fila.Children.Add(_aviso);
            _isla = new Border { Width = 168, Height = 36, CornerRadius = new CornerRadius(18), Background = B("#0A0E0D"), Child = fila, Opacity = 0, RenderTransformOrigin = new Point(.5, 0) };
            Poner(_isla, (ancho - 168) / 2, 42);

            MouseMove += (s, e) => { var p = e.GetPosition(_lienzo); _raton = _fase >= 1 && p.Y > Alto - 120 ? p.X : double.NaN; Mover(); };
            MouseLeave += (s, e) => { _raton = double.NaN; Mover(); };
            Colocar(); Fase(0, 0);
        }

        void Poner(FrameworkElement f, double x, double y) { f.RenderTransform = new TranslateTransform(); Canvas.SetLeft(f, x); Canvas.SetTop(f, y); _lienzo.Children.Add(f); }
        static void Deslizar(UIElement f, double y, int ms) => Tema.Animar(f.RenderTransform, TranslateTransform.YProperty, y, ms);

        public void Fase(double n, int ms = 620)
        {
            bool sale = n >= .2, arriba = n >= .35, abajo = n >= .6;
            _fase = n;
            Deslizar(_windows, sale ? 28 : 0, ms);
            Deslizar(_barra, arriba ? 0 : -36, ms);
            Deslizar(_dock, abajo ? 0 : 92, ms);
            for (int i = 0; i < _fichas.Length; i++) Deslizar(_fichas[i], abajo ? 0 : 92, ms == 0 ? 0 : ms + i * 45);  // en cascada
        }

        // En los ajustes: cada parte, según esté encendida.
        public void Partes(bool barra, bool dock, bool avisos, string aviso, int ms)
        {
            bool nuevo = avisos && _isla.Opacity < .5;
            _fase = dock ? 1 : 0; if (!dock) _raton = double.NaN;
            Deslizar(_windows, dock ? 28 : 0, ms); Deslizar(_barra, barra ? 0 : -36, ms); Deslizar(_dock, dock ? 0 : 92, ms);
            for (int i = 0; i < _fichas.Length; i++) Deslizar(_fichas[i], dock ? 0 : 92, ms == 0 ? 0 : ms + i * 30);
            _aviso.Text = aviso;
            if (nuevo && ms > 0) { _isla.RenderTransform = new ScaleTransform(.9, .9); foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Tema.Animar(_isla.RenderTransform, p, 1, 300); }
            Tema.Animar(_isla, OpacityProperty, avisos ? 1 : 0, ms == 0 ? 0 : 180);
        }

        // Ha terminado: el aviso, y una ola por el Dock.
        public void Avisar(string texto)
        {
            _aviso.Text = texto;
            _isla.RenderTransform = new ScaleTransform(.82, .82);
            foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) Tema.Animar(_isla.RenderTransform, p, 1, 380);
            Tema.Animar(_isla, OpacityProperty, 1, 200);
            if (_fase >= 1 && SystemParameters.ClientAreaAnimation) { _paseo = 0; Mover(); }
        }
        public void SinAviso() => Tema.Animar(_isla, OpacityProperty, 0, 0);

        void Mover()
        {
            if (_moviendo || !SystemParameters.ClientAreaAnimation) return;
            _moviendo = true; _antes = TimeSpan.Zero; CompositionTarget.Rendering += Cuadro;
        }

        void Cuadro(object s, EventArgs e)
        {
            var ahora = ((RenderingEventArgs)e).RenderingTime;
            if (ahora == _antes) return;
            double dt = _antes == TimeSpan.Zero ? 0 : Math.Min(.05, (ahora - _antes).TotalSeconds); _antes = ahora;
            double foco = _raton, ancho = Ancho(0);
            if (_paseo >= 0 && double.IsNaN(_raton))
            {
                _paseo += dt / .95; foco = (Width - ancho) / 2 - 60 + (ancho + 120) * _paseo;
                if (_paseo >= 1) { _paseo = -1; foco = double.NaN; }
            }
            bool quieto = _paseo < 0;
            for (int i = 0; i < _fichas.Length; i++)
            {
                double centro = (Width - ancho) / 2 + Borde + Lado / 2 + i * (Lado + Hueco), d = Math.Abs(foco - centro) / 92;
                double quiere = double.IsNaN(d) || d >= 1 ? 0 : (Math.Cos(d * Math.PI) + 1) / 2;
                _crece[i] += (quiere - _crece[i]) * (1 - Math.Exp(-dt * 15));
                if (Math.Abs(quiere - _crece[i]) < .002) _crece[i] = quiere; else quieto = false;
            }
            Colocar();
            if (quieto) { CompositionTarget.Rendering -= Cuadro; _moviendo = false; }
        }

        double Ancho(double suma) => 2 * Borde + _fichas.Length * Lado + (_fichas.Length - 1) * Hueco + suma;
        void Colocar()
        {
            double suma = 0; foreach (var c in _crece) suma += c * Lado * .62;
            double w = Ancho(suma), x = (Width - w) / 2;
            _dock.Width = w; Canvas.SetLeft(_dock, x); x += Borde;
            for (int i = 0; i < _fichas.Length; i++)
            {
                double l = Lado * (1 + _crece[i] * .62);
                _fichas[i].Width = _fichas[i].Height = l; _fichas[i].CornerRadius = new CornerRadius(l * .26);
                Canvas.SetLeft(_fichas[i], x); Canvas.SetTop(_fichas[i], Alto - Suelo - Borde - l); x += l + Hueco;
            }
        }
    }
}
