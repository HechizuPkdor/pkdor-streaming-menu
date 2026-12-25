// Módulo "Sunshine": dispositivos, PIN, UPnP, codificador y ajustes, sin pasar por la web.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pkdor
{
    public class ModuloSunshine : Modulo
    {
        public override string Nombre { get { return "Sunshine"; } }
        public override string Icono { get { return "\uE713"; } }
        public override string Descripcion { get { return "Añade dispositivos con PIN y ajusta el codificador, UPnP y lo demás."; } }
        ApiSunshine api; bool preparado, consultando, poniendo; string firma, firmaPin; List<Peticion> peticiones = new List<Peticion>();
        Dictionary<string, string> conf = new Dictionary<string, string>(); readonly Dictionary<OpcionSunshine, Control> campos = new Dictionary<OpcionSunshine, Control>();

        protected override FrameworkElement Crear() { return Cargar("AjustesSunshine.xaml"); }

        void Preparar()
        {
            preparado = true; Construir();
            Action entrar = () => Entrar(C<TextBox>("Usuario").Text.Trim(), C<PasswordBox>("Clave").Password);
            C<Button>("Conectar").Click += (s, e) => entrar(); C<PasswordBox>("Clave").KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) entrar(); };
            C<Button>("Guardar").Click += (s, e) => Guardar(); C<Button>("Descartar").Click += (s, e) => Poner(conf);
            C<Button>("Upnp").Click += (s, e) => CambiarUpnp(); C<Button>("Emparejar").Click += (s, e) => Emparejar();
            C<Button>("Salir").Click += (s, e) => { if (!PuedeCerrar()) return; api = null; firma = firmaPin = null; Poner(conf); Ver(); V.Decir("Sesión cerrada."); };
            C<Button>("Web").Click += (s, e) => Process.Start("explorer.exe", ApiSunshine.Web);
            C<Button>("Reiniciar").Click += (s, e) => { if (V.PermisoReinicio("Reiniciar Sunshine")) V.Hacer("Reiniciando Sunshine…", Sunshine.ReiniciarServicio, "Sunshine está en marcha."); };
        }

        // Crea un control por cada opción de la lista.
        void Construir()
        {
            foreach (var o0 in OpcionesSunshine.Todas)
            {
                var o = o0; var p = C<StackPanel>(o.Grupo); Control k;
                if (o.Tipo == 's') { var c = new CheckBox { Content = o.Nombre, Margin = new Thickness(0, 16, 0, 0) }; c.Checked += (s, e) => Revisar(); c.Unchecked += (s, e) => Revisar(); k = c; }
                else
                {
                    p.Children.Add(new TextBlock { Text = o.Nombre, Style = Estilo("Etiqueta") });
                    if (o.Tipo == 'l') { var c = new ComboBox(); for (int i = 0; i < o.Valores.Length; i += 2) c.Items.Add(new ComboBoxItem { Tag = o.Valores[i], Content = o.Valores[i + 1] }); c.SelectionChanged += (s, e) => { if (poniendo) return; if (o.Clave == "encoder") VerGrupo(); Revisar(); }; k = c; }
                    else { var t = new TextBox { MaxLength = o.Tipo == 'n' ? 4 : 60 }; if (o.Tipo == 'n') { t.Width = 140; t.HorizontalAlignment = HorizontalAlignment.Left; } t.TextChanged += (s, e) => Revisar(); k = t; }
                }
                System.Windows.Automation.AutomationProperties.SetName(k, o.Nombre); campos[o] = k; p.Children.Add(k);
                if (o.Nota != "") p.Children.Add(new TextBlock { Text = o.Nota, Style = Estilo("Nota"), Margin = new Thickness(o.Tipo == 's' ? 54 : 0, o.Tipo == 's' ? 2 : 6, 0, 0) });
            }
        }

        string Valor(OpcionSunshine o)
        {
            var k = campos[o]; if (k is CheckBox) return ((CheckBox)k).IsChecked == true ? "enabled" : "disabled"; if (k is TextBox) return ((TextBox)k).Text.Trim();
            var i = ((ComboBox)k).SelectedItem as ComboBoxItem; return i == null ? o.Defecto : (string)i.Tag;
        }

        void Poner(Dictionary<string, string> c)
        {
            conf = c; poniendo = true;
            foreach (var q in campos)
            {
                string v = OpcionesSunshine.Leer(q.Key, c);
                if (q.Value is CheckBox) ((CheckBox)q.Value).IsChecked = v == "enabled";
                else if (q.Value is TextBox) ((TextBox)q.Value).Text = v;
                else
                {
                    // Un valor que no está en la lista se añade para no perderlo.
                    var l = (ComboBox)q.Value; var it = l.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == v); if (it == null) { it = new ComboBoxItem { Tag = v, Content = "Personalizado (" + v + ")" }; l.Items.Add(it); }
                    l.SelectedItem = it;
                }
            }
            poniendo = false; VerGrupo(); Revisar(); PintarUpnp();
        }

        void VerGrupo()
        {
            string g = OpcionesSunshine.GrupoDe(Valor(OpcionesSunshine.Todas.First(o => o.Clave == "encoder")));
            foreach (var x in new[] { "nvidia", "amd", "intel", "cpu" }) C<StackPanel>(x).Visibility = x == g ? Visibility.Visible : Visibility.Collapsed;
            C<TextBlock>("TituloGrupo").Text = g == "nvidia" ? "NVIDIA NVENC" : g == "amd" ? "AMD AMF" : g == "intel" ? "Intel QuickSync" : "Codificación por procesador";
        }

        List<OpcionSunshine> Cambiadas() { return campos.Keys.Where(o => Valor(o) != OpcionesSunshine.Leer(o, conf)).ToList(); }
        void Revisar()
        {
            if (poniendo) return; int n = api == null ? 0 : Cambiadas().Count; C<Border>("Barra").Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; C<TextBlock>("Cuantos").Text = n == 1 ? "1 cambio sin guardar" : n + " cambios sin guardar";
        }
        public override bool PuedeCerrar() { return !preparado || api == null || Cambiadas().Count == 0 || Dialogo.Preguntar(V.W, "Cambios sin guardar", "Tienes cambios sin guardar en Sunshine. Si continúas, se perderán.", "Descartar", "Volver"); }

        // ---- Entrar
        public override void AlMostrar()
        {
            if (!preparado) Preparar(); Ver();
        }
        void Entrar(string u, string c)
        {
            if (u == "" || c == "") { V.Decir("Escribe el usuario y la clave.", true); return; }
            var a = new ApiSunshine(u, c); Dictionary<string, string> cf = null;
            V.Hacer("Entrando en Sunshine…", () => { cf = a.Config(); }, null, () => { C<PasswordBox>("Clave").Clear(); C<TextBox>("Usuario").Clear(); Conectado(a, cf); });
        }
        public void Conectado(ApiSunshine a, Dictionary<string, string> c) { if (!preparado) Preparar(); api = a; firma = firmaPin = null; Poner(c); Ver(); Consultar(); }
        void Ver() { C<Border>("Entrar").Visibility = api == null ? Visibility.Visible : Visibility.Collapsed; C<StackPanel>("Dentro").Visibility = api == null ? Visibility.Collapsed : Visibility.Visible; Revisar(); }

        // ---- Guardar
        void Guardar()
        {
            var ch = Cambiadas(); foreach (var o in ch) { string er = OpcionesSunshine.Error(o, Valor(o)); if (er != null) { V.Decir(er, true); return; } }
            if (ch.Any(o => o.Clave == "origin_web_ui_allowed" && Valor(o) == "wan") && !Dialogo.Preguntar(V.W, "Panel abierto a internet", "Cualquiera que conozca tu dirección podría intentar entrar en el panel de Sunshine, desde el que se controla este PC. No lo necesitas para jugar fuera de casa.", "Abrirlo igualmente")) return;
            if (V.PermisoReinicio("Guardar cambios")) Enviar(ch.ToDictionary(o => o.Clave, o => OpcionesSunshine.Escribir(o, Valor(o))), "Cambios guardados.", true);
        }
        // Con "todo" en falso se respetan los demás cambios que el usuario aún no ha guardado.
        void Enviar(Dictionary<string, string> c, string listo, bool todo)
        {
            var a = api; Dictionary<string, string> cf = null;
            V.Hacer("Guardando y reiniciando Sunshine…", () => { Rutas.Respaldar(Rutas.SunshineConf); a.Guardar(c); cf = a.Config(); Sunshine.ReiniciarServicio(); }, listo, () => { if (todo) Poner(cf); else { conf = cf; PintarUpnp(); Revisar(); } });
        }

        // ---- UPnP: se aplica al momento, sin esperar a los demás cambios
        bool UpnpActivo { get { string v; return conf.TryGetValue("upnp", out v) && OpcionesSunshine.EsSi(v); } }
        void PintarUpnp()
        {
            bool si = UpnpActivo; C<TextBlock>("UpnpTitulo").Text = si ? "UPnP activado" : "UPnP desactivado"; var b = C<Button>("Upnp"); b.Content = si ? "Desactivar UPnP" : "Activar UPnP"; b.Style = Estilo(si ? "Normal" : "Principal");
            C<TextBlock>("UpnpNota").Text = si ? "Sunshine abre sus puertos en el router para que puedas jugar fuera de casa." : "Desde fuera de casa solo podrás conectarte con una VPN o abriendo los puertos a mano.";
        }
        void CambiarUpnp()
        {
            bool si = !UpnpActivo; string t = "Hay que reiniciar Sunshine: si hay una transmisión en curso, incluida la tuya, se cortará.";
            if (!Dialogo.Preguntar(V.W, si ? "Activar UPnP" : "Desactivar UPnP", (si ? "Sunshine abrirá sus puertos en el router. Serán visibles desde internet, aunque solo entran los dispositivos emparejados. " : "Si ahora estás fuera de casa sin VPN, no podrás volver a conectarte hasta que alguien lo active desde este PC. ") + t, si ? "Activar" : "Desactivar")) return;
            Enviar(new Dictionary<string, string> { { "upnp", si ? "enabled" : null } }, si ? "UPnP activado." : "UPnP desactivado.", false);
        }

        // ---- Dispositivos y PIN
        public override void Refrescar() { if (preparado && api != null) Consultar(); }
        async void Consultar()
        {
            if (consultando) return; consultando = true; var a = api; List<Dispositivo> d = null; List<Peticion> p = null;
            try { await Ventana.EnHilo(() => { d = a.Dispositivos(); p = a.Peticiones(); }); if (a == api) { PintarPeticiones(p); PintarDispositivos(d); } }
            catch (UnauthorizedAccessException) { if (a == api) { api = null; Ver(); V.Decir("La clave de Sunshine ha cambiado. Entra de nuevo.", true); } }
            catch (Exception) { } // Sunshine reiniciándose: se reintenta en 2 segundos
            finally { consultando = false; }
        }

        void PintarPeticiones(List<Peticion> ps)
        {
            string f = string.Join("|", ps.Select(p => p.Id)); if (f == firmaPin) return; firmaPin = f; peticiones = ps; var c = C<ComboBox>("Cual"); c.Items.Clear();
            foreach (var p in ps) c.Items.Add((p.Nombre == "" ? "" : p.Nombre + ", ") + p.Direccion); if (ps.Count > 0) c.SelectedIndex = 0;
            C<StackPanel>("CualCaja").Visibility = ps.Count > 1 ? Visibility.Visible : Visibility.Collapsed; var e = C<TextBlock>("Espera"); e.Foreground = Pincel(ps.Count > 0 ? "Acento" : "Suave");
            e.Text = ps.Count == 0 ? "Esperando la petición de Moonlight…" : ps.Count == 1 ? "Petición recibida desde " + ps[0].Direccion + ". Acéptala solo si acabas de hacerla tú." : "Hay " + ps.Count + " peticiones. Elige la tuya y acepta solo si acabas de hacerla.";
        }

        void Emparejar()
        {
            string k = C<TextBox>("Pin").Text.Trim(), n = C<TextBox>("Nuevo").Text.Trim(); int i = C<ComboBox>("Cual").SelectedIndex;
            if (peticiones.Count == 0 || i < 0) { V.Decir("Todavía no hay ninguna petición. En el dispositivo nuevo, abre Moonlight y elige este PC.", true); return; }
            if (k.Length != 4 || !k.All(x => x >= '0' && x <= '9')) { V.Decir("El PIN son los 4 números que muestra Moonlight.", true); return; }
            if (n == "") { V.Decir("Ponle un nombre al dispositivo para reconocerlo después.", true); return; }
            var a = api; var p = peticiones[i]; V.Hacer("Emparejando…", () => a.Emparejar(p.Id, k, n), n + " ya puede conectarse.", () => { C<TextBox>("Pin").Clear(); C<TextBox>("Nuevo").Clear(); firma = firmaPin = null; });
        }

        void PintarDispositivos(List<Dispositivo> ds)
        {
            string f = string.Join("|", ds.Select(d => d.Id + d.Nombre + d.Activo)); if (f == firma) return; firma = f; var l = C<StackPanel>("Dispositivos"); l.Children.Clear();
            if (ds.Count == 0) l.Children.Add(new TextBlock { Text = "Aún no hay ninguno.", Margin = new Thickness(0, 6, 0, 0) });
            foreach (var d0 in ds)
            {
                var d = d0; var g = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; string nom = d.Nombre == "" ? "Sin nombre" : d.Nombre;
                var q = new Button { Content = "Quitar" }; System.Windows.Automation.AutomationProperties.SetName(q, "Quitar " + nom); DockPanel.SetDock(q, Dock.Right);
                q.Click += (s, e) => { if (Dialogo.Preguntar(V.W, "Quitar " + nom, "Dejará de poder conectarse. Para volver a usarlo tendrás que emparejarlo con un PIN.", "Quitar")) { var a = api; V.Hacer("Quitando…", () => a.Quitar(d.Id), nom + " ya no puede conectarse."); } };
                var c = new CheckBox { Content = nom, IsChecked = d.Activo, Margin = new Thickness(0), ToolTip = "Permitir que se conecte" };
                c.Click += (s, e) =>
                {
                    bool si = c.IsChecked == true; if (!si && !Dialogo.Preguntar(V.W, "Bloquear " + nom, "Si está transmitiendo, se cortará. Podrás volver a permitirlo aquí.", "Bloquear")) { c.IsChecked = true; return; }
                    var a = api; firma = null; V.Hacer("Aplicando…", () => a.Permitir(d.Id, si), si ? nom + " puede conectarse." : nom + " está bloqueado.");
                };
                g.Children.Add(q); g.Children.Add(c); l.Children.Add(g);
            }
        }
    }
}
