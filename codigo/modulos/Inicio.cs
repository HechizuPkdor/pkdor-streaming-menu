// Página de inicio: estado de Sunshine y acceso a cada módulo.
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Pkdor
{
    public class ModuloInicio : Modulo
    {
        public override string Nombre { get { return "Inicio"; } }
        public override string Descripcion { get { return ""; } }
        TextBlock estado; Button arrancar;

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 640, HorizontalAlignment = HorizontalAlignment.Left };
            p.Children.Add(new TextBlock { Text = "Inicio", Style = E("Pagina") });
            estado = new TextBlock { Style = E("Titulo") };
            arrancar = new Button { Content = "Iniciar Sunshine", Style = E("Principal"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
            arrancar.Click += (s, e) => V.Hacer("Iniciando Sunshine…", Sunshine.Arrancar, "Sunshine está en marcha.");
            p.Children.Add(Bloque(estado, arrancar));
            foreach (var m0 in V.Modulos.Where(m => m != this))
            {
                var m = m0;
                var r = new TextBlock { Style = E("Nota"), Margin = new Thickness(0, 8, 0, 0), Tag = m };
                var b = new Button { Content = "Abrir", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
                System.Windows.Automation.AutomationProperties.SetName(b, "Abrir " + m.Nombre);
                b.Click += (s, e) => V.Ir(m);
                p.Children.Add(Bloque(new TextBlock { Text = m.Nombre, Style = E("Titulo") }, new TextBlock { Text = m.Descripcion, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) }, r, b));
                resumenes.Add(r);
            }
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }
        readonly System.Collections.Generic.List<TextBlock> resumenes = new System.Collections.Generic.List<TextBlock>();

        static Style E(string n) { return (Style)Application.Current.Resources[n]; }
        static Border Bloque(params UIElement[] h)
        {
            var s = new StackPanel(); foreach (var x in h) s.Children.Add(x);
            return new Border { Style = E("Bloque"), Child = s };
        }

        public override void Refrescar()
        {
            var v = Vista; bool hay = Sunshine.Existe, on = hay && Sunshine.EnMarcha();
            estado.Text = !hay ? "No encuentro Sunshine en este PC" : on ? "Sunshine está en marcha" : "Sunshine está detenido";
            arrancar.Visibility = hay && !on ? Visibility.Visible : Visibility.Collapsed;
            foreach (var r in resumenes) r.Text = ((Modulo)r.Tag).Resumen();
        }
    }
}
