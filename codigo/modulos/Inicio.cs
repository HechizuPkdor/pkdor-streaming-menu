// Página de inicio: estado de Sunshine, actualizaciones y acceso a cada módulo.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pkdor
{
    public class ModuloInicio : Modulo
    {
        public override string Nombre { get { return "Inicio"; } }
        public override string Icono { get { return "\uE80F"; } }
        public override string Descripcion { get { return ""; } }
        TextBlock estado, version, notas; Button servicio, actualizar; Lanzamiento nueva; bool buscado;
        readonly List<TextBlock> resumenes = new List<TextBlock>();

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 720 };
            p.Children.Add(new TextBlock { Text = "Inicio", Style = Estilo("Pagina") });
            estado = new TextBlock { Style = Estilo("Titulo") };
            servicio = new Button { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) }; estado.VerticalAlignment = VerticalAlignment.Center;
            servicio.Click += (s, e) =>
            {
                if (!Sunshine.EnMarcha()) V.Hacer("Iniciando Sunshine…", Sunshine.Arrancar, "Sunshine está en marcha.");
                else if (Dialogo.Preguntar(V.W, "Detener Sunshine", Sunshine.AvisoDetener, "Detener")) V.Hacer("Deteniendo Sunshine…", Sunshine.Detener, "Sunshine está detenido.");
            };
            var fs = new DockPanel(); DockPanel.SetDock(servicio, Dock.Right); fs.Children.Add(servicio); fs.Children.Add(estado); p.Children.Add(Bloque(fs));

            foreach (var m0 in V.Modulos.Where(m => m != this))
            {
                var m = m0; var g = new DockPanel();
                var b = new Button { Content = "Abrir", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(b, "Abrir " + m.Nombre);
                b.Click += (s, e) => V.Ir(m); DockPanel.SetDock(b, Dock.Right); g.Children.Add(b);
                var i = new TextBlock { Text = m.Icono, FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["Iconos"], FontSize = 24, Width = 44, VerticalAlignment = VerticalAlignment.Center, Foreground = Pincel("Acento") }; DockPanel.SetDock(i, Dock.Left); g.Children.Add(i);
                var r = new TextBlock { Style = Estilo("Nota"), Margin = new Thickness(0, 4, 0, 0), Tag = m }; resumenes.Add(r);
                var t = new StackPanel(); t.Children.Add(new TextBlock { Text = m.Nombre, Style = Estilo("Titulo") }); t.Children.Add(new TextBlock { Text = m.Descripcion, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) }); t.Children.Add(r); g.Children.Add(t);
                p.Children.Add(Bloque(g));
            }

            var aj = Ajustes.Comun;
            version = new TextBlock { Style = Estilo("Titulo"), Text = "Versión " + Actualizador.Texto(Actualizador.Actual) };
            notas = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            actualizar = new Button { Content = "Actualizar ahora", Style = Estilo("Principal"), Margin = new Thickness(0, 0, 10, 0), Visibility = Visibility.Collapsed }; actualizar.Click += (s, e) => Instalar();
            var buscar = new Button { Content = "Buscar actualizaciones" };
            buscar.Click += (s, e) => { Lanzamiento l = null; V.Hacer("Consultando GitHub…", () => l = Actualizador.Buscar(aj.VersionesPrueba), null, () => { Poner(l); V.Decir(l == null ? "Tienes la versión más reciente." : "Hay una versión nueva: " + Actualizador.Texto(l.Version) + "."); }); };
            var fila = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) }; fila.Children.Add(actualizar); fila.Children.Add(buscar);
            var auto = new CheckBox { Content = "Buscar al abrir la aplicación", IsChecked = aj.BuscarAlAbrir }; auto.Click += (s, e) => { aj.BuscarAlAbrir = auto.IsChecked == true; aj.Guardar(); };
            var pre = new CheckBox { Content = "Avisar también de versiones de prueba", IsChecked = aj.VersionesPrueba }; pre.Click += (s, e) => { aj.VersionesPrueba = pre.IsChecked == true; aj.Guardar(); };
            p.Children.Add(Bloque(version, notas, fila, auto, pre));
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        static Border Bloque(params UIElement[] h)
        {
            var s = new StackPanel(); foreach (var x in h) s.Children.Add(x);
            return new Border { Style = Estilo("Bloque"), Child = s };
        }

        public override void AlMostrar() { if (!buscado && V.W.IsLoaded) BuscarSolo(); else if (!buscado) V.W.Loaded += (s, e) => BuscarSolo(); }

        // Al abrir: en segundo plano y sin molestar si no hay conexión.
        async void BuscarSolo()
        {
            if (buscado) return; buscado = true; if (!Ajustes.Comun.BuscarAlAbrir) return;
            Lanzamiento l = null;
            try { await Ventana.EnHilo(() => l = Actualizador.Buscar(Ajustes.Comun.VersionesPrueba)); } catch (Exception e) { Log.Escribir("Actualizaciones: " + e.Message); return; }
            Poner(l); if (l != null && !V.Ocupado) V.Decir("Hay una versión nueva, la " + Actualizador.Texto(l.Version) + ". Puedes instalarla al final de la página Inicio.");
        }

        public void Poner(Lanzamiento l)
        {
            var v = Vista; nueva = l; version.Text = l == null ? "Versión " + Actualizador.Texto(Actualizador.Actual) : "Versión " + Actualizador.Texto(l.Version) + " disponible" + (l.Prueba ? " (prueba)" : "");
            string n = l == null ? "" : l.Notas.Trim(); if (n.Length > 900) n = n.Substring(0, 900).TrimEnd() + "…";
            notas.Text = l == null ? "" : "Tienes la " + Actualizador.Texto(Actualizador.Actual) + ".\n\n" + n; notas.Visibility = actualizar.Visibility = l == null ? Visibility.Collapsed : Visibility.Visible;
        }

        void Instalar()
        {
            if (V.Modulos.Any(m => !m.PuedeCerrar())) return;
            if (!Dialogo.Preguntar(V.W, "Actualizar a la " + Actualizador.Texto(nueva.Version), "Se descargará de GitHub y la aplicación se volverá a abrir. No se reinicia Sunshine ni se corta la transmisión. La versión actual se guarda por si algo falla.", "Actualizar")) return;
            var l = nueva; V.Hacer("Descargando e instalando…", () => Actualizador.Instalar(l), "Actualizado. Abriendo la versión nueva…", () => { Process.Start(new ProcessStartInfo(Rutas.Exe, "reabrir") { UseShellExecute = true }); V.CerrarYa(); });
        }

        public override void Refrescar()
        {
            var v = Vista; bool hay = Sunshine.Existe, on = hay && Sunshine.EnMarcha();
            estado.Text = !hay ? "No encuentro Sunshine en este PC" : on ? "Sunshine está en marcha" : "Sunshine está detenido";
            servicio.Visibility = hay ? Visibility.Visible : Visibility.Collapsed; servicio.Content = on ? "Detener Sunshine" : "Iniciar Sunshine"; servicio.Style = Estilo(on ? "Normal" : "Principal");
            foreach (var r in resumenes) { r.Text = ((Modulo)r.Tag).Resumen(); r.Visibility = r.Text == "" ? Visibility.Collapsed : Visibility.Visible; }
        }
    }
}
