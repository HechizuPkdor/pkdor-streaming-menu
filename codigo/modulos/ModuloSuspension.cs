// Módulo "Suspensión": dormir el PC y dejarlo listo para que Moonlight lo despierte.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pkdor
{
    public class ModuloSuspension : Modulo
    {
        public override string Nombre { get { return "Suspensión"; } }
        public override string Icono { get { return "\uE708"; } }
        public override string Descripcion { get { return "Suspende el PC cuando no lo uses y despiértalo desde Moonlight."; } }
        readonly Ajustes aj = Ajustes.Comun; StackPanel lista; Button permiso; bool mirando;
        public override string Resumen() { return aj.SuspenderTras == 0 ? "No se suspende solo al terminar de transmitir." : "Se suspende " + aj.SuspenderTras + " min después de transmitir, si nadie lo usa."; }

        static Border Bloque(params UIElement[] h) { var s = new StackPanel(); foreach (var x in h) s.Children.Add(x); return new Border { Style = Estilo("Bloque"), Child = s }; }
        static TextBlock Titulo(string t) { return new TextBlock { Text = t, Style = Estilo("Titulo") }; }
        static TextBlock Nota(string t) { return new TextBlock { Text = t, Style = Estilo("Nota"), Margin = new Thickness(0, 6, 0, 0) }; }
        static TextBlock Texto(string t) { return new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) }; }

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 720 }; p.Children.Add(new TextBlock { Text = Nombre, Style = Estilo("Pagina") });
            lista = new StackPanel(); permiso = new Button { Content = "Dar permiso a la tarjeta de red", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0), Visibility = Visibility.Collapsed };
            permiso.Click += (s, e) => V.Hacer("Cambiando…", Energia.DarPermiso, "La tarjeta de red ya puede despertar el PC.");
            p.Children.Add(Bloque(Titulo("¿Se podrá despertar?"), lista, permiso));

            var tras = new ComboBox { Margin = new Thickness(0, 12, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(tras, "Suspender al terminar");
            foreach (int m in new[] { 0, 5, 10, 15, 30, 60 }.Concat(new[] { aj.SuspenderTras }).Distinct().OrderBy(x => x)) tras.Items.Add(new ComboBoxItem { Content = m == 0 ? "Nunca" : m + " minutos después", Tag = m });
            tras.SelectedItem = tras.Items.Cast<ComboBoxItem>().First(x => (int)x.Tag == aj.SuspenderTras);
            tras.SelectionChanged += (s, e) => { aj.SuspenderTras = (int)((ComboBoxItem)tras.SelectedItem).Tag; aj.Guardar(); Unica.Avisar(Compania.Cambio); };
            p.Children.Add(Bloque(Titulo("Suspender al terminar de transmitir"), tras, Nota("Avisa un minuto antes. No se suspende si alguien usa el PC, si hay una descarga que lo impida o si falta algo de la lista de arriba.")));

            var ya = new Button { Content = "Suspender ahora", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) }; ya.Click += (s, e) => Ahora();
            p.Children.Add(Bloque(Titulo("Suspender ahora"), Nota("La primera vez, pruébalo estando delante del PC."), ya));
            p.Children.Add(Bloque(Titulo("Cómo despertarlo"), Texto("En Moonlight, el PC aparecerá sin conexión. Mantén pulsado su icono, o haz clic derecho, y elige la opción de despertarlo. Al volver, Windows puede pedirte el PIN."),
                Nota("Antes, conéctate una vez desde ese dispositivo con el PC encendido. Desde fuera de casa depende del router: pruébalo antes de contar con ello. Si el PC no despierta, busca en la BIOS el encendido por red (Wake on LAN o Resume by PCI-E) y desactiva ErP.")));
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        void Ahora()
        {
            bool lista = false; try { lista = Energia.Lista; } catch (Exception e) { Log.Escribir("Suspensión: " + e.Message); }
            if (Dialogo.Preguntar(V.W, "¿Suspender el PC?", (lista ? "Podrás despertarlo desde Moonlight o con el teclado." : "Falta algo para despertarlo desde Moonlight. Si no estás delante, no podrás volver a entrar.") + (Sesion.Viva ? " La transmisión en curso se cortará." : ""), "Suspender")) V.Hacer("Suspendiendo…", () => Energia.Suspender("desde la ventana"), "El PC ha vuelto de la suspensión.");
        }

        public override async void Refrescar()
        {
            if (mirando) return; mirando = true; var v = Vista; List<Requisito> r = null; bool falta = false;
            try { await Ventana.EnHilo(() => { r = Energia.Revisar(); falta = Energia.FaltaPermiso; }); } catch (Exception e) { Log.Escribir("Suspensión: " + e); }
            mirando = false; if (r != null) Pintar(r, falta);
        }
        public void Pintar(List<Requisito> r, bool falta)
        {
            lista.Children.Clear(); permiso.Visibility = falta ? Visibility.Visible : Visibility.Collapsed;
            foreach (var x in r)
            {
                var g = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; var i = new TextBlock { Text = x.Bien ? "\uE73E" : "\uE7BA", FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["Iconos"], Foreground = Pincel(x.Bien ? "Bien" : "Error"), Width = 30, Margin = new Thickness(0, 3, 0, 0) };
                DockPanel.SetDock(i, Dock.Left); g.Children.Add(i); var t = new StackPanel(); t.Children.Add(new TextBlock { Text = x.Nombre }); var n = Nota(x.Texto); n.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(n); g.Children.Add(t); lista.Children.Add(g);
            }
        }
    }
}
