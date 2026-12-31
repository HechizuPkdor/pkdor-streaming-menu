// Módulo "Rendimiento": cuánto cuesta transmitir, en vivo y durante una partida.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Pkdor
{
    public class ModuloRendimiento : Modulo
    {
        public override string Nombre { get { return "Rendimiento"; } }
        public override string Icono { get { return "\uE9D9"; } }
        public override string Descripcion { get { return "Mira cuántos recursos de tu PC se lleva la transmisión."; } }
        Consumo med; bool tomando; string firma; TextBlock titulo, nota, estado, aviso; Button medir; StackPanel partes, informe; readonly Dictionary<string, Barra> barras = new Dictionary<string, Barra>();

        public override string Resumen()
        {
            var i = Grabacion.Leer(); return i == null || i.muestras == 0 ? "" : "Última partida medida (" + i.fecha + "): impacto " + Consumo.Veredicto(i.media).ToLowerInvariant() + ".";
        }

        // Barra con dos tramos: lo que usa la transmisión y lo que usa todo lo demás.
        class Barra
        {
            public StackPanel Vista = new StackPanel { Margin = new Thickness(0, 16, 0, 0) }; readonly TextBlock der = new TextBlock(); readonly ColumnDefinition[] c = { new ColumnDefinition(), new ColumnDefinition(), new ColumnDefinition() };
            public Barra(string n)
            {
                var d = new DockPanel(); DockPanel.SetDock(der, Dock.Right); d.Children.Add(der); d.Children.Add(new TextBlock { Text = n }); Vista.Children.Add(d);
                var g = new Grid(); foreach (var x in c) g.ColumnDefinitions.Add(x); var a = new Border { Background = Pincel("Acento") }; var b = new Border { Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)) }; Grid.SetColumn(b, 1); g.Children.Add(a); g.Children.Add(b);
                Vista.Children.Add(new Border { Height = 10, CornerRadius = new CornerRadius(5), Background = Pincel("Campo"), Margin = new Thickness(0, 7, 0, 0), Child = g, ClipToBounds = true }); System.Windows.Automation.AutomationProperties.SetName(Vista, n);
            }
            public void Poner(double nuestro, double total, double hay, string texto)
            {
                double p = hay <= 0 ? 0 : Math.Min(1, nuestro / hay), t = hay <= 0 ? 0 : Math.Min(1, Math.Max(nuestro, total) / hay); c[0].Width = new GridLength(p, GridUnitType.Star); c[1].Width = new GridLength(t - p, GridUnitType.Star); c[2].Width = new GridLength(1 - t, GridUnitType.Star); der.Text = texto;
            }
        }

        static Border Bloque(params UIElement[] h) { var s = new StackPanel(); foreach (var x in h) s.Children.Add(x); return new Border { Style = Estilo("Bloque"), Child = s }; }
        static TextBlock Titulo(string t) { return new TextBlock { Text = t, Style = Estilo("Titulo") }; }
        static TextBlock Nota(string t) { return new TextBlock { Text = t, Style = Estilo("Nota"), Margin = new Thickness(0, 6, 0, 0) }; }

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 720 }; p.Children.Add(new TextBlock { Text = Nombre, Style = Estilo("Pagina") });
            titulo = Titulo("Leyendo…"); titulo.FontSize = 20; nota = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) }; p.Children.Add(Bloque(titulo, nota));

            // Monitor sobre el juego
            monModo = new ComboBox { Margin = new Thickness(0, 12, 0, 0) }; monEsq = new ComboBox { Margin = new Thickness(0, 10, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(monModo, "Monitor en pantalla"); System.Windows.Automation.AutomationProperties.SetName(monEsq, "Esquina del monitor");
            foreach (var k in MonitorPantalla.Modos) monModo.Items.Add(new ComboBoxItem { Content = MonitorPantalla.Nombre(k), Tag = k }); foreach (var k in MonitorPantalla.Esquinas) monEsq.Items.Add(new ComboBoxItem { Content = MonitorPantalla.NombreEsquina(k), Tag = k });
            LeerMonitor(); monModo.SelectionChanged += (s, e) => { if (!leyendo) MonitorPantalla.Elegir((string)((ComboBoxItem)monModo.SelectedItem).Tag, null); }; monEsq.SelectionChanged += (s, e) => { if (!leyendo) MonitorPantalla.Elegir(null, (string)((ComboBoxItem)monEsq.SelectedItem).Tag); };
            p.Children.Add(Bloque(Titulo("Monitor sobre el juego"), monModo, monEsq, Nota("Mínimo: una sola fila con FPS, gráfica, VRAM, procesador, RAM, codificador y red. Compacto: añade tirones (1 % más bajo), temperatura y lo que tarda en codificar cada imagen. Completo: además FPS reales y generados con DLSS (si el juego lo indica), reloj, consumo y todo el detalle. Se ve durante la transmisión y también lo cambias desde el menú del juego. No aparece en juegos a pantalla completa exclusiva.")));

            var ley = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; ley.Children.Add(Leyenda(Pincel("Acento"), "Transmisión")); ley.Children.Add(Leyenda(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF)), "Juegos y todo lo demás"));
            var v = new StackPanel(); v.Children.Add(Titulo("Ahora mismo")); v.Children.Add(ley); foreach (var n in new[] { "Gráfica", "Procesador", "Codificador de vídeo", "Memoria de la gráfica", "Memoria RAM" }) { barras[n] = new Barra(n); v.Children.Add(barras[n].Vista); }
            estado = Nota(""); estado.Margin = new Thickness(0, 16, 0, 0); v.Children.Add(estado); p.Children.Add(new Border { Style = Estilo("Bloque"), Child = v });

            medir = new Button { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) }; medir.Click += (s, e) => Medir(); aviso = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) }; informe = new StackPanel();
            p.Children.Add(Bloque(Titulo("Medir una partida"), aviso, medir, informe));
            partes = new StackPanel(); p.Children.Add(Bloque(Titulo("Quién lo usa"), partes));
            p.Children.Add(Bloque(Titulo("Cómo leerlo"), new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), Text = "El codificador es una pieza aparte de la gráfica que los juegos casi no usan: verlo alto no les quita FPS. Lo que sí compite con el juego es la barra Gráfica. Esto mide recursos, no los FPS exactos que pierdes: para saberlos, compara el mismo punto del juego con y sin transmisión." }));
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }
        ComboBox monModo, monEsq; bool leyendo;
        // También se cambia desde el menú del juego y el icono.
        void LeerMonitor()
        {
            if (monModo.IsDropDownOpen || monEsq.IsDropDownOpen) return; string m = MonitorPantalla.Modo, e = MonitorPantalla.Esquina; leyendo = true; foreach (ComboBoxItem i in monModo.Items) if ((string)i.Tag == m) monModo.SelectedItem = i; foreach (ComboBoxItem i in monEsq.Items) if ((string)i.Tag == e) monEsq.SelectedItem = i; monEsq.IsEnabled = m != MonitorPantalla.No; leyendo = false;
        }
        static UIElement Leyenda(System.Windows.Media.Brush b, string t) { var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 20, 0) }; s.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(3), Background = b, Margin = new Thickness(0, 1, 8, 0) }); s.Children.Add(new TextBlock { Text = t, Style = Estilo("Nota") }); return s; }

        static string P(double x) { return (x > 0 && x < 10 ? x.ToString("0.0") : x.ToString("0")) + " %"; }
        static string G(double mb) { return mb >= 1024 ? (mb / 1024).ToString("0.0") + " GB" : mb.ToString("0") + " MB"; }

        public override async void Refrescar()
        {
            if (tomando) return; tomando = true; Muestra m = null; var v = Vista; LeerMonitor(); string error = null;
            try { await Ventana.EnHilo(() => { bool nuevo = med == null; if (nuevo) { med = new Consumo(); System.Threading.Thread.Sleep(700); } m = med.Tomar(); }); } catch (Exception e) { error = e.Message; Log.Escribir("Rendimiento: " + e); }
            tomando = false; if (m == null) { titulo.Text = "No se pudo medir"; nota.Text = error; return; }
            Pintar(m); PintarGrabacion(Grabacion.Leer(), Grabacion.EnMarcha);
        }

        public void Pintar(Muestra m)
        {
            string ve = Consumo.Veredicto(m); titulo.Text = m.activa ? "Impacto " + ve.ToLowerInvariant() : "Sin transmisión en curso"; titulo.Foreground = Pincel(!m.activa ? "Texto" : ve == "Bajo" ? "Bien" : ve == "Medio" ? "Aviso" : "Error"); nota.Text = m.activa ? Consumo.Explicar(m) : "Conéctate con Moonlight para ver cuánto cuesta transmitir. Ahora ves lo que Sunshine usa en reposo.";
            Func<double, double, string> pc = (a, t) => P(a) + " de " + P(t) + " en uso"; barras["Gráfica"].Poner(m.gpu, m.gpuTotal, 100, pc(m.gpu, m.gpuTotal)); barras["Procesador"].Poner(m.cpu, m.cpuTotal, 100, pc(m.cpu, m.cpuTotal)); barras["Codificador de vídeo"].Poner(m.cod, m.codTotal, 100, pc(m.cod, m.codTotal));
            barras["Memoria de la gráfica"].Poner(m.vram, m.vramTotal, m.vramHay, G(m.vram) + (m.vramHay > 0 ? " de " + G(m.vramHay) : "")); barras["Memoria RAM"].Poner(m.ram, m.ramTotal, m.ramHay, G(m.ram) + " de " + G(m.ramHay));
            var d = new List<string>(); if (m.activa && m.latencia > 0) d.Add("Tiempo de codificación: " + m.latencia.ToString("0.0") + " ms por imagen."); if (m.activa) d.Add("Red enviada por este PC: " + m.red.ToString("0.0") + " Mbps."); if (m.vatios > 0) d.Add("Consumo total de la gráfica: " + m.vatios.ToString("0") + " W."); estado.Text = string.Join(" ", d);
            partes.Children.Clear(); foreach (var x in m.partes) partes.Children.Add(Fila(x.nombre, "Gráfica " + P(x.gpu) + ", procesador " + P(x.cpu) + ", RAM " + G(x.ram)));
        }
        static UIElement Fila(string a, string b) { var g = new DockPanel { Margin = new Thickness(0, 10, 0, 0) }; var t = new TextBlock { Text = b, Style = Estilo("Nota"), VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(t, Dock.Right); g.Children.Add(t); g.Children.Add(new TextBlock { Text = a }); return g; }

        public void PintarGrabacion(Informe i, bool enMarcha)
        {
            medir.Content = enMarcha ? "Terminar medición" : "Medir mientras juego"; medir.Style = Estilo(enMarcha ? "Normal" : "Principal");
            aviso.Text = enMarcha ? (i == null || i.muestras == 0 ? "Esperando a que empiece la transmisión. Puedes cerrar esta ventana." : "Midiendo. Puedes cerrar esta ventana y jugar: termina sola al acabar la transmisión.") : "Pulsa el botón y juega con normalidad. Al terminar la transmisión verás aquí el resumen.";
            string f = i == null ? "" : i.fecha + i.muestras + i.enCurso + enMarcha; if (f == firma) return; firma = f; informe.Children.Clear(); if (i == null || i.muestras == 0) return;
            informe.Children.Add(new TextBlock { Text = (enMarcha ? "Hasta ahora: " : "Partida del " + i.fecha + ": ") + "impacto " + Consumo.Veredicto(i.media).ToLowerInvariant(), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 18, 0, 0) }); informe.Children.Add(Nota((i.minutos < 1 ? "Menos de un minuto medido. " : i.minutos.ToString("0") + " min medidos. ") + Consumo.Explicar(i.media)));
            Action<string, string, string> l = (n, a, b) => informe.Children.Add(Fila(n, "media " + a + ", máximo habitual " + b)); l("Gráfica", P(i.media.gpu), P(i.pico.gpu)); l("Procesador", P(i.media.cpu), P(i.pico.cpu)); l("Codificador de vídeo", P(i.media.cod), P(i.pico.cod)); l("Memoria de la gráfica", G(i.media.vram), G(i.pico.vram)); l("Memoria RAM", G(i.media.ram), G(i.pico.ram)); if (i.media.latencia > 0) l("Tiempo de codificación", i.media.latencia.ToString("0.0") + " ms", i.pico.latencia.ToString("0.0") + " ms"); l("Red enviada", i.media.red.ToString("0") + " Mbps", i.pico.red.ToString("0") + " Mbps");
            informe.Children.Add(Fila("Gráfica usada en total", "media " + P(i.media.gpuTotal) + ", máximo habitual " + P(i.pico.gpuTotal)));
        }

        void Medir()
        {
            if (Grabacion.EnMarcha) V.Hacer("Terminando la medición…", () => { Unica.Avisar(Grabacion.Fin); for (int i = 0; i < 25 && Grabacion.EnMarcha; i++) System.Threading.Thread.Sleep(200); }, null);
            else V.Hacer("Empezando a medir…", () => { Process.Start(new ProcessStartInfo(Rutas.Exe, "medir") { UseShellExecute = true }); for (int i = 0; i < 25 && !Grabacion.EnMarcha; i++) System.Threading.Thread.Sleep(200); if (!Grabacion.EnMarcha) throw new Exception("No se pudo iniciar la medición."); }, "Midiendo. Ya puedes jugar.");
        }
    }
}
