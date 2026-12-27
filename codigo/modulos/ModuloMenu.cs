// Módulo "Menú del juego": cómo se abre el menú que aparece sobre el juego.
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pkdor
{
    public class ModuloMenu : Modulo
    {
        public override string Nombre { get { return "Menú del juego"; } }
        public override string Icono { get { return "\uE7C4"; } }
        public override string Descripcion { get { return "Cierra o minimiza el juego y cambia de ventana desde Moonlight, también con el mando."; } }
        readonly Ajustes aj = Ajustes.Comun;
        public override string Resumen() { return !aj.MenuJuego ? "Desactivado." : "Ábrelo con " + (aj.MenuMando == "no" ? "" : Combinacion.Nombre(aj.MenuMando).Split('(')[0].Trim() + " en el mando o ") + "Ctrl + Alt + Mayús + F11."; }

        static Border Bloque(params UIElement[] h) { var s = new StackPanel(); foreach (var x in h) s.Children.Add(x); return new Border { Style = Estilo("Bloque"), Child = s }; }
        static TextBlock Titulo(string t) { return new TextBlock { Text = t, Style = Estilo("Titulo") }; }
        static TextBlock Nota(string t) { return new TextBlock { Text = t, Style = Estilo("Nota"), Margin = new Thickness(0, 6, 0, 0) }; }
        static TextBlock Texto(string t) { return new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) }; }
        void Guardar() { aj.Guardar(); Unica.Avisar(Compania.Cambio); }

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 720 }; p.Children.Add(new TextBlock { Text = Nombre, Style = Estilo("Pagina") });
            var si = new CheckBox { Content = "Usar el menú durante la transmisión", IsChecked = aj.MenuJuego };
            var combo = new ComboBox { Margin = new Thickness(0, 12, 0, 0), IsEnabled = aj.MenuJuego }; System.Windows.Automation.AutomationProperties.SetName(combo, "Botones del mando");
            foreach (var k in Combinacion.Claves) combo.Items.Add(new ComboBoxItem { Content = Combinacion.Nombre(k), Tag = k });
            combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().First(x => (string)x.Tag == aj.MenuMando);
            combo.SelectionChanged += (s, e) => { aj.MenuMando = (string)((ComboBoxItem)combo.SelectedItem).Tag; Guardar(); };
            si.Click += (s, e) => { combo.IsEnabled = aj.MenuJuego = si.IsChecked == true; Guardar(); };
            p.Children.Add(Bloque(Titulo("Menú sobre el juego"), Texto("Sirve para volver al juego, minimizarlo, cerrarlo, cambiar de ventana, abrir el administrador de tareas, cambiar el sonido, terminar la transmisión o suspender el PC."), si, Nota("Si lo cambias durante una transmisión, se aplica en la siguiente.")));
            p.Children.Add(Bloque(Titulo("Con el mando"), Nota("Mantén pulsada la combinación medio segundo. La misma lo cierra."), combo));
            p.Children.Add(Bloque(Titulo("Con el teclado"), Texto("Ctrl + Alt + Mayús + F11. Funciona aunque Moonlight no envíe Alt + Tab ni Alt + F4.")));
            var probar = new Button { Content = "Ver el menú", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) }; probar.Click += (s, e) => { V.W.WindowState = WindowState.Minimized; MenuJuego.Abrir(false); };
            p.Children.Add(Bloque(Titulo("Probarlo"), Nota("Se abre sobre la ventana que tengas detrás de esta. Las opciones funcionan de verdad."), probar));
            p.Children.Add(Bloque(Titulo("Ten en cuenta"), Texto("Si el juego usa pantalla completa exclusiva, se minimiza para poder mostrar el menú. Con \"ventana sin bordes\" no hace falta. Algunos juegos también reciben los botones del mando mientras el menú está abierto.")));
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }
    }
}
