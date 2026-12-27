// Módulo "Menú del juego": con qué se abre el menú que aparece sobre el juego. Las combinaciones se graban pulsándolas.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Pkdor
{
    public class ModuloMenu : Modulo
    {
        public override string Nombre { get { return "Menú del juego"; } }
        public override string Icono { get { return "\uE7C4"; } }
        public override string Descripcion { get { return "Cierra o minimiza el juego y cambia de ventana desde Moonlight, también con el mando."; } }
        readonly Ajustes aj = Ajustes.Comun; TextBlock teclado, mando; Button grabaT, grabaM, sinMando; static bool ps;
        public override string Resumen() { return !aj.MenuJuego ? "Desactivado." : "Ábrelo con " + Teclas.Nombre(aj.MenuTeclas) + (aj.MenuMando == Boton.Nada ? "." : ", o con " + Botones.Nombre(aj.MenuMando, ps) + " en el mando."); }

        static Border Bloque(params UIElement[] h) { var s = new StackPanel(); foreach (var x in h) s.Children.Add(x); return new Border { Style = Estilo("Bloque"), Child = s }; }
        static TextBlock Titulo(string t) { return new TextBlock { Text = t, Style = Estilo("Titulo") }; }
        static TextBlock Nota(string t) { return new TextBlock { Text = t, Style = Estilo("Nota"), Margin = new Thickness(0, 6, 0, 0) }; }
        static TextBlock Texto(string t) { return new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) }; }
        static TextBlock Actual() { return new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) }; }
        static WrapPanel Fila(params Button[] b) { var w = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; foreach (var x in b) { x.Margin = new Thickness(0, 0, 10, 0); w.Children.Add(x); } return w; }
        void Guardar(string aviso) { aj.Guardar(); Unica.Avisar(Compania.Cambio); Pintar(); if (aviso != null) V.Decir(aviso); }

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 720 }; p.Children.Add(new TextBlock { Text = Nombre, Style = Estilo("Pagina") });
            var si = new CheckBox { Content = "Usar el menú", IsChecked = aj.MenuJuego }; si.Click += (s, e) => { aj.MenuJuego = si.IsChecked == true; Guardar(null); };
            var pausa = new CheckBox { Content = "Detener el juego mientras el menú está abierto", IsChecked = aj.MenuPausa }; pausa.Click += (s, e) => { aj.MenuPausa = pausa.IsChecked == true; Guardar(null); };
            p.Children.Add(Bloque(Titulo("Menú sobre el juego"), Texto("Sirve para volver al juego, minimizarlo, cerrarlo, cambiar de ventana, abrir el administrador de tareas, ver el rendimiento, cambiar el sonido, terminar la transmisión o suspender el PC."), si, pausa, Nota("Muchos juegos leen el mando aunque no estén delante, y el menú de pausa se movería a la vez. Detenerlo lo evita. En partidas en línea, no tardes: podrías desconectarte. A los juegos con antitrampas no se les detiene.")));

            teclado = Actual(); grabaT = new Button { Content = "Grabar combinación" }; grabaT.Click += (s, e) => GrabarTeclado(); var de = new Button { Content = "La de siempre" }; de.Click += (s, e) => { aj.MenuTeclas = Teclas.PorDefecto; Guardar("Combinación: " + Teclas.Nombre(aj.MenuTeclas) + "."); };
            p.Children.Add(Bloque(Titulo("Con el teclado"), teclado, Fila(grabaT, de), Nota("Funciona aunque Moonlight no envíe Alt + Tab ni Alt + F4. Si no responde, prueba otra: algunos portátiles y juegos se quedan con las teclas F.")));
            mando = Actual(); grabaM = new Button { Content = "Grabar con el mando" }; grabaM.Click += (s, e) => GrabarMando(); sinMando = new Button { Content = "No usar el mando" }; sinMando.Click += (s, e) => { aj.MenuMando = aj.MenuMando == Boton.Nada ? Botones.PorDefecto : Boton.Nada; Guardar(null); };
            p.Children.Add(Bloque(Titulo("Con el mando"), mando, Fila(grabaM, sinMando), Nota("Mantén pulsada la combinación medio segundo durante la transmisión. La misma lo cierra. Vale con mandos de Xbox y de PlayStation.")));

            var probar = new Button { Content = "Abrir el menú", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) }; probar.Click += (s, e) => { if (!Bandeja.EnMarcha) { Bandeja.Asegurar(); V.Decir("Preparando el menú. Pulsa otra vez en un momento."); return; } V.W.WindowState = WindowState.Minimized; Unica.Avisar(Compania.AbrirMenu); };
            p.Children.Add(Bloque(Titulo("Probarlo"), Nota("Se abre sobre la ventana que tengas detrás de esta. Las opciones funcionan de verdad."), probar));
            p.Children.Add(Bloque(Titulo("Ten en cuenta"), Texto("Si el juego usa pantalla completa exclusiva, se minimiza para poder mostrar el menú. Con \"ventana sin bordes\" no hace falta.")));
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        public override void Refrescar() { var v = Vista; Pintar(); }
        void Pintar()
        {
            teclado.Text = Teclas.Nombre(aj.MenuTeclas); mando.Text = Botones.Nombre(aj.MenuMando, ps); sinMando.Content = aj.MenuMando == Boton.Nada ? "Volver a usar el mando" : "No usar el mando"; grabaT.IsEnabled = grabaM.IsEnabled = aj.MenuJuego;
        }

        void GrabarTeclado()
        {
            var g = new Grabador<int[]>(new int[0], t => t.Length); bool si;
            using (Grabando.Empezar()) si = Dialogo.Grabar(V.W, "Grabar combinación de teclas", "Pulsa a la vez las teclas que quieras y suéltalas.", () => { g.Paso(Teclas.Pulsadas()); return Tuple.Create(g.Mejor.Length == 0 ? "…" : Teclas.Nombre(g.Mejor), g.Terminado ? Teclas.Problema(g.Mejor) : ""); });
            if (si) { aj.MenuTeclas = g.Mejor; Guardar("Combinación guardada: " + Teclas.Nombre(aj.MenuTeclas) + "."); }
        }

        void GrabarMando()
        {
            var g = new Grabador<Boton>(Boton.Nada, Botones.Cuantos); var m = new Mandos(); bool si;
            // Los de PlayStation llegan como mensajes a la ventana; los de Xbox se preguntan.
            Action<Window> oir = w => { var h = HwndSource.FromHwnd(new WindowInteropHelper(w).Handle); HwndSourceHook f = (IntPtr a, int b, IntPtr c, IntPtr d, ref bool e) => { if (b == 0xFF) m.Recibir(d); return IntPtr.Zero; }; h.AddHook(f); m.Escuchar(h.Handle); };
            using (Grabando.Empezar()) si = Dialogo.Grabar(V.W, "Grabar con el mando", "Pulsa a la vez los botones que quieras y suéltalos. Después guarda con el ratón.", () => { g.Paso(m.Leer()); return Tuple.Create(g.Mejor == Boton.Nada ? "…" : Botones.Nombre(g.Mejor, m.EsPlayStation), g.Terminado ? Botones.Problema(g.Mejor) : ""); }, oir);
            m.Callar(); if (si) { ps = m.EsPlayStation; aj.MenuMando = g.Mejor; Guardar("Combinación guardada: " + Botones.Nombre(aj.MenuMando, ps) + "."); }
        }
    }
}
