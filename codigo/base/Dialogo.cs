// Cuadros de diálogo con el mismo aspecto que la aplicación.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Pkdor
{
    public static class Dialogo
    {
        static T R<T>(string n) { return (T)Application.Current.Resources[n]; }

        static Window Crear(Window dueno, string titulo, string texto, out StackPanel cuerpo, out TextBlock mensaje, string si, string no)
        {
            var w = new Window { Title = titulo, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.Height, Width = 480, ShowInTaskbar = dueno == null, FontFamily = new FontFamily("Segoe UI"), FontSize = 14, Foreground = R<Brush>("Texto") };
            if (dueno != null && dueno.IsVisible) { w.Owner = dueno; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; } else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            cuerpo = new StackPanel(); cuerpo.Children.Add(new TextBlock { Text = titulo, Style = R<Style>("Titulo"), FontSize = 19 });
            mensaje = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Visibility = texto == "" ? Visibility.Collapsed : Visibility.Visible }; cuerpo.Children.Add(mensaje);
            var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
            if (no != null) { var n = new Button { Content = no, IsCancel = true, Margin = new Thickness(0, 0, 10, 0) }; botones.Children.Add(n); }
            var s = new Button { Content = si, IsDefault = true, Style = R<Style>("Principal") }; s.Click += (o, e) => w.DialogResult = true; botones.Children.Add(s);
            var todo = new StackPanel(); todo.Children.Add(cuerpo); todo.Children.Add(botones);
            var b = new Border { Background = R<Brush>("Cristal"), CornerRadius = new CornerRadius(18), BorderBrush = R<Brush>("Borde"), BorderThickness = new Thickness(1), Padding = new Thickness(26, 22, 26, 22), Child = todo };
            var fondo = new Border { Background = R<Brush>("Fondo"), CornerRadius = new CornerRadius(18), Margin = new Thickness(8), Child = b, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1) };
            fondo.MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) w.DragMove(); };
            w.Content = fondo;
            if (Ventana.Animar) w.Loaded += (o, e) =>
            {
                w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
                var a = new DoubleAnimation(0.94, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                fondo.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, a); fondo.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            };
            return w;
        }

        public static bool Preguntar(Window dueno, string titulo, string texto, string si, string no = "Cancelar")
        {
            StackPanel c; TextBlock m; return Crear(dueno, titulo, texto, out c, out m, si, no).ShowDialog() == true;
        }

        // Pide un texto. Null si se cancela.
        public static string Texto(Window dueno, string titulo, string etiqueta, string inicial, string si)
        {
            StackPanel c; TextBlock m; var w = Crear(dueno, titulo, etiqueta, out c, out m, si, "Cancelar");
            var t = new TextBox { Text = inicial, MaxLength = 80, Margin = new Thickness(0, 8, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(t, etiqueta); c.Children.Add(t);
            w.Loaded += (s, e) => { t.Focus(); t.SelectAll(); };
            return w.ShowDialog() == true && t.Text.Trim() != "" ? t.Text.Trim() : null;
        }

        // Espera una combinación. "paso" se llama 50 veces por segundo y devuelve lo pulsado y por qué no vale (null si vale; "" mientras se pulsa).
        public static bool Grabar(Window dueno, string titulo, string texto, Func<Tuple<string, string>> paso, Action<Window> alAbrir = null)
        {
            StackPanel c; TextBlock m; var w = Crear(dueno, titulo, texto, out c, out m, "Guardar", "Cancelar"); var bs = ((StackPanel)c.Parent).Children.OfType<StackPanel>().Last().Children.OfType<Button>().ToList(); var si = bs.Last(); si.IsEnabled = false;
            var ver = new TextBlock { FontSize = 20, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 20, 0, 0), MinHeight = 30 }; var nota = new TextBlock { Style = R<Style>("Nota"), TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 0), MinHeight = 40 }; c.Children.Add(ver); c.Children.Add(nota);
            // Las teclas son lo que se graba: ni Intro guarda, ni Esc cancela, ni Alt + F4 cierra. Se guarda con el ratón.
            foreach (var b in bs) { b.IsDefault = b.IsCancel = false; b.Focusable = false; } w.PreviewKeyDown += (s, e) => e.Handled = true; w.PreviewKeyUp += (s, e) => e.Handled = true; bs.First().Click += (s, e) => w.DialogResult = false;
            var k = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(20) }; k.Tick += (s, e) => { var r = paso(); ver.Text = r.Item1; nota.Text = r.Item2 ?? "Pulsa Guardar, o graba otra."; nota.Foreground = R<Brush>(string.IsNullOrEmpty(r.Item2) ? "Suave" : "Aviso"); si.IsEnabled = r.Item2 == null; };
            if (alAbrir != null) w.SourceInitialized += (s, e) => alAbrir(w); k.Start(); try { return w.ShowDialog() == true; } finally { k.Stop(); }
        }

        // Se cierra sola con "false" si nadie responde a tiempo.
        public static bool CuentaAtras(string titulo, Func<int, string> texto, int segundos, string si)
        {
            StackPanel c; TextBlock m; var w = Crear(null, titulo, texto(segundos), out c, out m, si, null); w.Topmost = true;
            var k = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; k.Tick += (s, e) => { if (--segundos <= 0) w.Close(); else m.Text = texto(segundos); };
            k.Start(); bool r = w.ShowDialog() == true; k.Stop(); return r;
        }
    }
}
