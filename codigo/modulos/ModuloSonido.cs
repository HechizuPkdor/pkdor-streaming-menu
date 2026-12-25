// Módulo "Sonido": elegir en vivo dónde suena el PC durante la transmisión.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pkdor
{
    public class ModuloSonido : Modulo
    {
        public override string Nombre { get { return "Sonido"; } }
        public override string Icono { get { return "\uE767"; } }
        public override string Descripcion { get { return "Elige si el sonido sale en Moonlight, en este PC o en los dos."; } }
        public override string Resumen() { return "Ahora: " + Sonido.Nombre(Sonido.Modo).ToLowerInvariant() + "."; }
        readonly Dictionary<string, RadioButton> modos = new Dictionary<string, RadioButton>(); ComboBox salida; TextBlock estado; bool leyendo; string firma;

        static Border Bloque(params UIElement[] h) { var s = new StackPanel(); foreach (var x in h) s.Children.Add(x); return new Border { Style = Estilo("Bloque"), Child = s }; }
        static TextBlock Titulo(string t) { return new TextBlock { Text = t, Style = Estilo("Titulo") }; }
        static TextBlock Nota(string t, double izq = 0) { return new TextBlock { Text = t, Style = Estilo("Nota"), Margin = new Thickness(izq, 4, 0, 0) }; }

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 720 }; p.Children.Add(new TextBlock { Text = Nombre, Style = Estilo("Pagina") });
            estado = Nota(""); var b = new StackPanel(); b.Children.Add(Titulo("Durante la transmisión, el sonido sale")); b.Children.Add(estado);
            var notas = new Dictionary<string, string> { { Sonido.Moonlight, "Este PC se queda en silencio." }, { Sonido.Ambos, "En este PC puede oírse unas centésimas de segundo después que el juego." }, { Sonido.Pc, "El dispositivo con Moonlight se queda en silencio." } };
            foreach (var m0 in Sonido.Modos)
            {
                var m = m0; var r = new RadioButton { Content = Sonido.Nombre(m), GroupName = "sonido", Margin = new Thickness(0, 16, 0, 0) }; modos[m] = r; b.Children.Add(r); b.Children.Add(Nota(notas[m], 32));
                r.Click += (s, e) => V.Hacer("Cambiando el sonido…", () => Sonido.Elegir(m), "Sonido: " + Sonido.Nombre(m).ToLowerInvariant() + ".");
            }
            p.Children.Add(new Border { Style = Estilo("Bloque"), Child = b });

            salida = new ComboBox { Margin = new Thickness(0, 12, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(salida, "Salida de este PC");
            salida.SelectionChanged += (s, e) => { if (leyendo || salida.SelectedItem == null) return; string id = (string)((ComboBoxItem)salida.SelectedItem).Tag; V.Hacer("Cambiando la salida…", () => Sonido.ElegirSalida(id), "Salida guardada."); };
            p.Children.Add(Bloque(Titulo("Altavoces o auriculares de este PC"), salida, Nota("Se usa cuando el sonido sale aquí.")));
            p.Children.Add(Bloque(Titulo("Cambiar sin salir del juego"), new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), Text = "Durante una transmisión, pulsa Ctrl + Alt + Mayús + F9 para pasar de una opción a la siguiente. También puedes hacerlo desde el icono junto al reloj." }));
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        bool viendo;
        public override async void Refrescar()
        {
            if (viendo) return; viendo = true; var v = Vista; List<SalidaAudio> l = null; bool activa = false;
            try { await Ventana.EnHilo(() => { l = Sonido.Salidas(); activa = Sonido.Transmitiendo(); }); } catch (Exception e) { Log.Escribir("Sonido: " + e.Message); }
            viendo = false; if (l != null) Pintar(l, activa);
        }

        public void Pintar(List<SalidaAudio> l, bool activa)
        {
            string m = Sonido.Modo; modos[m].IsChecked = true; estado.Text = activa ? "Hay una transmisión en curso: el cambio se oye al momento, sin cortarla." : "Se aplicará en la próxima transmisión.";
            var reales = l.Where(x => !x.Virtual).ToList(); string el = Sonido.SalidaElegida, f = el + "|" + string.Join("|", reales.Select(x => x.Id + x.Nombre)); if (f == firma || salida.IsDropDownOpen) return; firma = f;
            leyendo = true; salida.Items.Clear(); salida.Items.Add(new ComboBoxItem { Content = "La que usa Windows normalmente", Tag = "" }); foreach (var x in reales) salida.Items.Add(new ComboBoxItem { Content = x.Nombre, Tag = x.Id });
            if (el != "" && reales.All(x => x.Id != el)) salida.Items.Add(new ComboBoxItem { Content = "La elegida no está conectada", Tag = el });
            salida.SelectedItem = salida.Items.Cast<ComboBoxItem>().First(x => (string)x.Tag == el); leyendo = false;
        }
    }
}
