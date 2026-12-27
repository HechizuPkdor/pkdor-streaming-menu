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
        readonly Dictionary<string, RadioButton> modos = new Dictionary<string, RadioButton>(); ComboBox salida; TextBlock estado; bool leyendo; string firma, situ = "";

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

            salida = new ComboBox { Margin = new Thickness(0, 12, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(salida, "Salida de sonido de Windows");
            salida.SelectionChanged += (s, e) => { if (leyendo || salida.SelectedItem == null) return; var it = (ComboBoxItem)salida.SelectedItem; string id = (string)it.Tag, n = (string)it.Content; firma = null; V.Hacer("Cambiando la salida…", () => Sonido.ElegirSalida(id), "Este PC suena por " + n + "."); };
            p.Children.Add(Bloque(Titulo("Salida de sonido de Windows"), salida, Nota("Es la misma que en la configuración de Windows. Si la cambias durante una transmisión, el sonido de este PC pasa a ella al momento.")));
            p.Children.Add(Bloque(Titulo("Cambiar sin salir del juego"), new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), Text = "Durante una transmisión, pulsa Ctrl + Alt + Mayús + F9 para pasar de una opción a la siguiente. También puedes hacerlo desde el icono junto al reloj." }));
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        bool viendo;
        public override async void Refrescar()
        {
            if (viendo) return; viendo = true; var v = Vista; List<SalidaAudio> l = null; bool activa = false;
            try { await Ventana.EnHilo(() => { l = Sonido.Salidas(); activa = Sonido.Transmitiendo(); situ = Sonido.Situacion(l, activa); }); } catch (Exception e) { Log.Escribir("Sonido: " + e.Message); }
            viendo = false; if (l != null) Pintar(l, activa);
        }

        public void Pintar(List<SalidaAudio> l, bool activa)
        {
            string m = Sonido.Modo; modos[m].IsChecked = true; estado.Text = situ;
            var reales = l.Where(x => !x.Virtual).ToList(); string el = Sonido.SalidaActual(l), f = el + "|" + string.Join("|", reales.Select(x => x.Id + x.Nombre)); if (f == firma || salida.IsDropDownOpen) return; firma = f;
            leyendo = true; salida.Items.Clear(); foreach (var x in reales) salida.Items.Add(new ComboBoxItem { Content = x.Nombre, Tag = x.Id });
            salida.SelectedItem = salida.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == el); leyendo = false;
        }
    }
}
