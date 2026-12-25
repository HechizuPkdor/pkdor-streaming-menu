// Módulo "Windows": ajustes recomendados para transmitir y modo de proyectar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pkdor
{
    public class ModuloWindows : Modulo
    {
        public override string Nombre { get { return "Windows"; } }
        public override string Icono { get { return "\uE770"; } }
        public override string Descripcion { get { return "Evita que el PC se suspenda y prepáralo para transmitir. Todo se puede revertir."; } }
        readonly Ajustes aj = Ajustes.Comun; Config previa; TextBlock notaPro; Button volverPro; readonly List<Button> botonesPro = new List<Button>(); Button todos, revertir;
        class Fila { public AjusteWindows A; public TextBlock Estado; public Button Boton; }
        readonly List<Fila> filas = new List<Fila>();

        public override string Resumen()
        {
            try { int n = AjustesWindows.Todos.Count(a => a.Disponible), si = AjustesWindows.Todos.Count(a => a.Disponible && a.Aplicado()); return si + " de " + n + " ajustes recomendados aplicados." + (aj.WindowsAuto ? " Se aplican solos al transmitir." : ""); } catch { return ""; }
        }

        static TextBlock Titulo(string t) { return new TextBlock { Text = t, Style = Estilo("Titulo") }; }
        static TextBlock Nota(string t) { return new TextBlock { Text = t, Style = Estilo("Nota"), Margin = new Thickness(0, 4, 0, 0) }; }
        static Border Bloque(params UIElement[] h) { var s = new StackPanel(); foreach (var x in h) s.Children.Add(x); return new Border { Style = Estilo("Bloque"), Child = s }; }

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 720 }; p.Children.Add(new TextBlock { Text = Nombre, Style = Estilo("Pagina") });

            // Solo durante la transmisión
            var lista = new StackPanel { Margin = new Thickness(54, 4, 0, 0), Visibility = aj.WindowsAuto ? Visibility.Visible : Visibility.Collapsed };
            var auto = new CheckBox { Content = "Aplicarlos al empezar a transmitir y revertirlos al terminar", IsChecked = aj.WindowsAuto };
            foreach (var a0 in AjustesWindows.Todos) { var a = a0; var c = new CheckBox { Content = a.Nombre, IsChecked = !aj.WindowsSin.Contains(a.Clave) }; c.Click += (s, e) => { if (c.IsChecked == true) aj.WindowsSin.Remove(a.Clave); else aj.WindowsSin.Add(a.Clave); aj.Guardar(); }; lista.Children.Add(c); }
            auto.Click += (s, e) =>
            {
                bool si = auto.IsChecked == true; aj.WindowsAuto = si; aj.Guardar(); lista.Visibility = si ? Visibility.Visible : Visibility.Collapsed;
                if (Sesion.Viva) V.Hacer("Aplicando…", si ? (Action)AjustesWindows.AlIniciar : AjustesWindows.AlTerminar, si ? "Aplicados. Se revertirán al terminar esta transmisión." : "Ajustes de Windows como antes de transmitir.");
            };
            p.Children.Add(Bloque(Titulo("Automático"), auto, lista, Nota("Requiere tener activada la opción \"Adaptar la pantalla al dispositivo que se conecta\" en Pantalla virtual.")));

            // Uno a uno
            var b = new StackPanel(); b.Children.Add(Titulo("Ajustes recomendados")); b.Children.Add(Nota("Se guardan los valores que tenías para poder volver a ellos."));
            todos = new Button { Content = "Aplicar todos", Style = Estilo("Principal"), Margin = new Thickness(0, 0, 10, 0) }; revertir = new Button { Content = "Volver todo a lo original" };
            todos.Click += (s, e) => V.Hacer("Aplicando…", () => AjustesWindows.Aplicar(AjustesWindows.Todos.ToArray()), "Ajustes aplicados."); revertir.Click += (s, e) => V.Hacer("Revirtiendo…", () => AjustesWindows.Revertir(AjustesWindows.Todos.ToArray()), "Windows está como antes.");
            var bs = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; bs.Children.Add(todos); bs.Children.Add(revertir); b.Children.Add(bs);
            foreach (var a0 in AjustesWindows.Todos)
            {
                var f = new Fila { A = a0, Estado = Nota(""), Boton = new Button { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0), MinWidth = 100 } }; filas.Add(f); f.Estado.Margin = new Thickness(0, 2, 0, 0);
                f.Boton.Click += (s, e) => { var a = f.A; if (Guardado(a)) V.Hacer("Revirtiendo…", () => AjustesWindows.Revertir(a), a.Nombre + ": como antes."); else V.Hacer("Aplicando…", () => AjustesWindows.Aplicar(a), a.Nombre + ": aplicado."); };
                var g = new DockPanel { Margin = new Thickness(0, 20, 0, 0) }; DockPanel.SetDock(f.Boton, Dock.Right); g.Children.Add(f.Boton); var t = new StackPanel(); t.Children.Add(new TextBlock { Text = a0.Nombre, TextWrapping = TextWrapping.Wrap }); var no = Nota(a0.Nota); no.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(no); t.Children.Add(f.Estado); g.Children.Add(t); b.Children.Add(g);
            }
            p.Children.Add(new Border { Style = Estilo("Bloque"), Child = b });

            // Proyectar
            var w = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var x0 in new[] { new { T = "Solo pantalla del PC", M = 1u }, new { T = "Duplicado", M = 2u }, new { T = "Ampliar", M = 4u }, new { T = "Solo segunda pantalla", M = 8u } })
            { var x = x0; var q = new Button { Content = x.T, Margin = new Thickness(0, 8, 10, 0) }; q.Click += (s, e) => Proyectar(x.M, x.T); botonesPro.Add(q); w.Children.Add(q); }
            volverPro = new Button { Content = "Volver a como estaba", Margin = new Thickness(0, 8, 10, 0), Visibility = Visibility.Collapsed }; volverPro.Click += (s, e) => { var c = previa; V.Hacer("Volviendo…", () => Pantallas.Poner(c), "Pantallas como antes.", () => previa = null); }; w.Children.Add(volverPro);
            notaPro = Nota(""); p.Children.Add(Bloque(Titulo("Modo de proyectar"), notaPro, w));
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        static bool Guardado(AjusteWindows a) { return a.Aplicado() && (AjustesWindows.Original.Tiene(a.Clave) || AjustesWindows.DeSesion.Tiene(a.Clave)); }

        void Proyectar(uint modo, string nombre)
        {
            Config antes = null;
            V.Hacer("Cambiando de pantalla…", () => { antes = Pantallas.Actual(); Pantallas.Proyectar(modo); }, "Modo de proyectar: " + nombre.ToLowerInvariant() + ".", () =>
            {
                // Si nadie confirma es que la imagen se fue a una pantalla que no se ve.
                if (Dialogo.CuentaAtras("¿Ves esta ventana?", n => "Si no respondes, las pantallas volverán a como estaban en " + n + " s.", 15, "Mantener")) { if (previa == null) previa = antes; }
                else V.Hacer("Volviendo…", () => Pantallas.Poner(antes), "Pantallas como antes.");
            });
        }

        public override void Refrescar()
        {
            var v = Vista; int faltan = 0;
            foreach (var f in filas)
                try
                {
                    bool hay = f.A.Disponible, si = hay && f.A.Aplicado(), suyo = si && Guardado(f.A); if (hay && !si) faltan++;
                    f.Estado.Text = !hay ? "No disponible en este PC" : !si ? "Sin aplicar" : AjustesWindows.DeSesion.Tiene(f.A.Clave) ? "Aplicado hasta que termine la transmisión" : suyo ? "Aplicado" : "Ya lo tenías así"; f.Estado.Foreground = Pincel(si ? "Bien" : "Suave");
                    f.Boton.Visibility = hay && (!si || suyo) ? Visibility.Visible : Visibility.Collapsed; f.Boton.Content = si ? "Revertir" : "Aplicar"; System.Windows.Automation.AutomationProperties.SetName(f.Boton, f.Boton.Content + ": " + f.A.Nombre);
                }
                catch (Exception e) { f.Estado.Text = e.Message; f.Boton.Visibility = Visibility.Collapsed; }
            todos.IsEnabled = faltan > 0; revertir.IsEnabled = AjustesWindows.Original.Hay || AjustesWindows.DeSesion.Hay;

            int n = 0; try { n = Pantallas.Conectadas(); } catch { } bool sesion = Sesion.Viva; if (n < 2) previa = null;
            notaPro.Text = sesion ? "Durante la transmisión, la pantalla la gestiona Pantalla virtual." : n < 2 ? "Solo hay una pantalla conectada." : "Como Windows + P. La pantalla virtual en espera cuenta como segunda pantalla.";
            foreach (var q in botonesPro) q.IsEnabled = !sesion && n > 1; volverPro.Visibility = previa != null && !sesion ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
