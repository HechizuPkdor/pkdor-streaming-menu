// Módulo "Juegos y tiendas": elige qué aparece en Moonlight.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace Pkdor
{
    public class Fila : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged; public Action AlCambiar;
        void Av(string n) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(n)); }
        public Juego J;                 // null si es una entrada de Sunshine creada fuera de esta app
        public string EntradaAjena;     // nombre de esa entrada
        public bool Estaba, CaratulaNueva; bool marcado; ImageSource mini;
        public string Nombre { get; set; } public string Grupo { get; set; } public int Orden;
        public bool Marcado { get { return marcado; } set { marcado = value; Av("Marcado"); Av("Detalle"); if (AlCambiar != null) AlCambiar(); } }
        public ImageSource Miniatura { get { return mini; } set { mini = value; Av("Miniatura"); } }
        public string Detalle { get { return CaratulaNueva && marcado ? "Carátula nueva, sin guardar" : Estaba && marcado ? "En Moonlight" : Estaba ? "Se quitará al guardar" : marcado ? "Se añadirá al guardar" : ""; } }
        public Visibility VerCaratula { get { return J == null ? Visibility.Collapsed : Visibility.Visible; } }
        public string NombreCaratula { get { return "Cambiar carátula de " + Nombre; } }
        public bool Pendiente { get { return marcado != Estaba || (CaratulaNueva && marcado); } }
        public void Repintar() { Av("Detalle"); }
    }

    // Lectura y edición de la lista de aplicaciones de Sunshine.
    public static class ListaSunshine
    {
        static JavaScriptSerializer S() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
        public static Dictionary<string, object> Leer(string json) { return (Dictionary<string, object>)S().DeserializeObject(json); }
        static string T(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? v + "" : ""; }
        public static List<Dictionary<string, object>> Apps(Dictionary<string, object> raiz)
        {
            object v; return raiz.TryGetValue("apps", out v) && v is IEnumerable ? ((IEnumerable)v).OfType<Dictionary<string, object>>().ToList() : new List<Dictionary<string, object>>();
        }
        public static string Nombre(Dictionary<string, object> a) { return T(a, "name"); }

        // Identificador nuestro de una entrada, o null si es ajena. Reconoce también las de Steam y Xbox que ya tenías.
        public static string IdDe(Dictionary<string, object> a)
        {
            string c = T(a, "cmd").Trim(), marca = "Pkdor Lanzador.exe\" \""; int i = c.IndexOf(marca, StringComparison.OrdinalIgnoreCase);
            if (i >= 0) return c.Substring(i + marca.Length).TrimEnd('"');
            if (c.Equals("steam://open/bigpicture", StringComparison.OrdinalIgnoreCase)) return "tienda:steam";
            if (c.Equals("xbox:", StringComparison.OrdinalIgnoreCase)) return "tienda:xbox";
            return null;
        }

        static Dictionary<string, object> Entrada(Juego j, string caratula, string lanzador)
        {
            var d = new Dictionary<string, object> { { "name", j.nombre.Replace("$", "$$") }, { "cmd", "\"" + lanzador + "\" \"" + j.id + "\"" }, { "image-path", caratula }, { "auto-detach", true }, { "wait-all", true }, { "exit-timeout", 5 } };
            if (!string.IsNullOrEmpty(j.alCerrar)) d["prep-cmd"] = new object[] { new Dictionary<string, object> { { "do", "" }, { "undo", j.alCerrar } } };
            return d;
        }

        // Devuelve el JSON con los cambios. Lo que no se menciona queda igual y en el mismo orden.
        public static string Editar(string json, IEnumerable<Juego> poner, IEnumerable<string> quitar, IEnumerable<string> quitarAjenas, Func<string, string> caratula, string lanzador)
        {
            var raiz = Leer(json); var apps = Apps(raiz); var fuera = new HashSet<string>(quitar); var aj = new HashSet<string>(quitarAjenas);
            apps.RemoveAll(a => { var id = IdDe(a); return id != null ? fuera.Contains(id) : aj.Contains(Nombre(a)); });
            foreach (var j in poner)
            {
                int i = apps.FindIndex(a => IdDe(a) == j.id);
                if (i < 0) apps.Add(Entrada(j, caratula(j.id), lanzador));
                else if (T(apps[i], "cmd").IndexOf("Pkdor Lanzador.exe", StringComparison.OrdinalIgnoreCase) < 0) apps[i]["image-path"] = caratula(j.id); // tuya de antes: solo la imagen
                else apps[i] = Entrada(j, caratula(j.id), lanzador);
            }
            raiz["apps"] = apps.Cast<object>().ToArray(); if (!raiz.ContainsKey("env")) raiz["env"] = new Dictionary<string, object>();
            var s = new StringBuilder(); Pintar(raiz, s, 0); return s.Append("\n").ToString();
        }

        static void Pintar(object o, StringBuilder s, int n)
        {
            string sg = new string(' ', (n + 1) * 4), fin = new string(' ', n * 4); var d = o as Dictionary<string, object>; var l = o as Array;
            if (d != null)
            {
                if (d.Count == 0) { s.Append("{}"); return; }
                s.Append("{\n"); int i = 0; foreach (var kv in d) { s.Append(sg).Append(S().Serialize(kv.Key)).Append(": "); Pintar(kv.Value, s, n + 1); s.Append(++i < d.Count ? ",\n" : "\n"); }
                s.Append(fin).Append("}");
            }
            else if (l != null)
            {
                if (l.Length == 0) { s.Append("[]"); return; }
                s.Append("[\n"); for (int i = 0; i < l.Length; i++) { s.Append(sg); Pintar(l.GetValue(i), s, n + 1); s.Append(i + 1 < l.Length ? ",\n" : "\n"); }
                s.Append(fin).Append("]");
            }
            else s.Append(S().Serialize(o));
        }
    }

    public class ModuloJuegos : Modulo
    {
        public override string Nombre { get { return "Juegos y tiendas"; } }
        public override string Descripcion { get { return "Elige qué juegos y tiendas aparecen en Moonlight."; } }
        readonly ObservableCollection<Fila> filas = new ObservableCollection<Fila>(); ICollectionView vista; bool preparado, buscado, lote;

        public override string Resumen()
        {
            try { int n = ListaSunshine.Apps(ListaSunshine.Leer(File.ReadAllText(Rutas.AppsJson))).Count; return n == 1 ? "Moonlight muestra 1 entrada." : "Moonlight muestra " + n + " entradas."; } catch { return ""; }
        }

        protected override FrameworkElement Crear() { return Cargar("Juegos.xaml"); }

        void Preparar()
        {
            preparado = true; vista = CollectionViewSource.GetDefaultView(filas);
            vista.GroupDescriptions.Add(new PropertyGroupDescription("Grupo"));
            vista.Filter = o => ((Fila)o).Nombre.IndexOf(C<TextBox>("Filtro").Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0;
            var l = C<ListBox>("Lista"); l.ItemsSource = vista;
            l.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) => { var b = e.OriginalSource as Button; if (b != null && b.DataContext is Fila) CambiarCaratula((Fila)b.DataContext); }));
            C<TextBox>("Filtro").TextChanged += (s, e) =>
            {
                C<TextBlock>("Pista").Visibility = C<TextBox>("Filtro").Text == "" ? Visibility.Visible : Visibility.Collapsed; vista.Refresh();
                C<TextBlock>("Vacio").Visibility = vista.IsEmpty && filas.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            };
            C<Button>("Buscar").Click += (s, e) => { if (Descartar()) Buscar(); };
            C<Button>("Otro").Click += (s, e) => AnadirPrograma();
            C<Button>("Todos").Click += (s, e) => { lote = true; foreach (var f in filas.Where(f => f.J != null && f.J.tienda != Deteccion.Tiendas)) f.Marcado = true; lote = false; Contar(); };
            C<Button>("Guardar").Click += (s, e) => Guardar();
            Contar();
        }

        public override void AlMostrar() { if (!preparado) Preparar(); if (!buscado) { buscado = true; Buscar(); } }

        bool Descartar()
        {
            return !filas.Any(f => f.Pendiente) || MessageBox.Show(V.W, "Tienes cambios sin guardar en Juegos y tiendas. ¿Quieres descartarlos?", "Cambios sin guardar", MessageBoxButton.YesNo) == MessageBoxResult.Yes;
        }
        public override bool PuedeCerrar() { return Descartar(); }

        // ---- Buscar
        void Buscar()
        {
            List<Fila> r = null;
            V.Hacer("Buscando juegos y tiendas…", () => r = CrearFilas(File.Exists(Rutas.AppsJson) ? File.ReadAllText(Rutas.AppsJson) : "{\"apps\":[],\"env\":{}}"), null, () => Poner(r));
        }

        public void Poner(List<Fila> r)
        {
            if (!preparado) Preparar(); buscado = true;
            filas.Clear(); foreach (var f in r) { f.AlCambiar = Contar; filas.Add(f); } Contar();
        }

        public static List<Juego> Guardados()
        {
            try { return File.Exists(Rutas.Juegos) ? new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Juego>>(File.ReadAllText(Rutas.Juegos)) : new List<Juego>(); }
            catch (Exception e) { Log.Escribir("juegos.json: " + e.Message); return new List<Juego>(); }
        }

        public static List<Fila> CrearFilas(string appsJson)
        {
            var hay = Deteccion.Todo(); var g = Guardados(); var apps = ListaSunshine.Apps(ListaSunshine.Leer(appsJson));
            var enLista = new HashSet<string>(apps.Select(ListaSunshine.IdDe).Where(x => x != null));
            foreach (var j in g.Where(j => j.propio && hay.All(h => h.id != j.id))) hay.Add(j);
            foreach (var j in g.Where(j => enLista.Contains(j.id) && hay.All(h => h.id != j.id))) { j.tienda = "Ya no instalados"; hay.Add(j); }
            var r = new List<Fila>();
            foreach (var j in hay)
            {
                string c = Caratulas.Archivo(j.id); var f = new Fila { J = j, Nombre = j.nombre, Grupo = j.tienda, Estaba = enLista.Contains(j.id), Orden = j.tienda == Deteccion.Tiendas ? 0 : j.tienda == "Steam" ? 1 : j.tienda == "Ya no instalados" ? 9 : j.propio ? 8 : 2 };
                f.Marcado = f.Estaba; f.Miniatura = File.Exists(c) ? Caratulas.Leer(c, 108) : Caratulas.Leer(j.imagen, 108); r.Add(f);
            }
            foreach (var a in apps.Where(a => { var id = ListaSunshine.IdDe(a); return id == null || hay.All(h => h.id != id); }))
            { var n = ListaSunshine.Nombre(a); r.Add(new Fila { EntradaAjena = n, Nombre = n, Grupo = "Otras entradas de Sunshine", Estaba = true, Marcado = true, Orden = 7 }); }
            return r.OrderBy(f => f.Orden).ThenBy(f => f.Grupo).ThenBy(f => f.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        void Contar()
        {
            if (lote || !preparado) return; int n = filas.Count(f => f.Pendiente), m = filas.Count(f => f.Marcado);
            C<TextBlock>("Cambios").Text = n == 0 ? m + " en Moonlight" : n == 1 ? "1 cambio sin guardar" : n + " cambios sin guardar";
            C<Button>("Guardar").IsEnabled = n > 0 && File.Exists(Rutas.AppsJson);
        }

        // ---- Carátulas y programas añadidos a mano
        void CambiarCaratula(Fila f)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Elige la carátula de " + f.Nombre, Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp" };
            if (d.ShowDialog(V.W) != true) return;
            var im = Caratulas.Leer(d.FileName, 108); if (im == null) { V.Decir("No se pudo abrir esa imagen.", true); return; }
            f.J.imagen = d.FileName; f.J.vertical = true; f.CaratulaNueva = true; f.Miniatura = im; f.Repintar(); Contar();
        }

        void AnadirPrograma()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Elige el juego o programa", Filter = "Programas|*.exe" };
            if (d.ShowDialog(V.W) != true) return;
            string nombre = System.Diagnostics.FileVersionInfo.GetVersionInfo(d.FileName).ProductName; if (string.IsNullOrWhiteSpace(nombre)) nombre = Path.GetFileNameWithoutExtension(d.FileName);
            nombre = PedirNombre(nombre.Trim()); if (nombre == null) return;
            var j = new Juego { id = "otro:" + Guid.NewGuid().ToString("N").Substring(0, 10), nombre = nombre, tienda = "Añadidos por ti", abrir = d.FileName, carpeta = Path.GetDirectoryName(d.FileName), imagen = d.FileName, propio = true, ejecutables = { Path.GetFileName(d.FileName) } };
            var f = new Fila { J = j, Nombre = j.nombre, Grupo = j.tienda, Orden = 8, Miniatura = Caratulas.Leer(d.FileName, 108), Marcado = true, AlCambiar = Contar };
            C<TextBox>("Filtro").Text = ""; filas.Add(f); Contar(); C<ListBox>("Lista").ScrollIntoView(f);
        }

        string PedirNombre(string def)
        {
            var t = new TextBox { Text = def, Height = 34, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 16), MaxLength = 80 };
            var b = new Button { Content = "Añadir", IsDefault = true, Style = (Style)Application.Current.Resources["Principal"], HorizontalAlignment = HorizontalAlignment.Left };
            var p = new StackPanel { Margin = new Thickness(24) }; p.Children.Add(new TextBlock { Text = "Nombre que verás en Moonlight" }); p.Children.Add(t); p.Children.Add(b);
            var w = new Window { Title = "Añadir programa", Owner = V.W, Content = p, Width = 420, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = V.W.FontFamily, FontSize = 14 };
            b.Click += (s, e) => { if (t.Text.Trim() != "") w.DialogResult = true; }; w.Loaded += (s, e) => { t.Focus(); t.SelectAll(); };
            return w.ShowDialog() == true ? t.Text.Trim() : null;
        }

        // ---- Guardar
        void Guardar()
        {
            if (!V.PermisoReinicio("Guardar en Moonlight")) return;
            var copia = filas.ToList(); List<Fila> nuevas = null;
            V.Hacer("Guardando carátulas y lista…", () =>
            {
                try { Aplicar(copia, Rutas.AppsJson, Rutas.Juegos, Caratulas.Archivo); Sunshine.ReiniciarServicio(); }
                finally { nuevas = CrearFilas(File.ReadAllText(Rutas.AppsJson)); }
            }, "Guardado. Si Moonlight no muestra los cambios, vuelve a entrar en tu PC desde su lista.", () => Poner(nuevas));
        }

        public static void Aplicar(List<Fila> filas, string apps, string juegos, Func<string, string> caratula)
        {
            if (!File.Exists(Rutas.Lanzador)) throw new Exception("Falta \"Pkdor Lanzador.exe\" junto al programa.");
            var marcados = filas.Where(f => f.J != null && f.Marcado).ToList(); string json = File.ReadAllText(apps);
            foreach (var f in marcados)
            {
                string c = caratula(f.J.id);
                if (f.CaratulaNueva || !File.Exists(c)) Caratulas.Crear(c, f.J.nombre, f.J.imagen, f.J.vertical);
            }
            string n = ListaSunshine.Editar(json, marcados.Select(f => f.J), filas.Where(f => f.J != null && !f.Marcado).Select(f => f.J.id), filas.Where(f => f.J == null && !f.Marcado).Select(f => f.EntradaAjena), caratula, Rutas.Lanzador);
            ListaSunshine.Leer(n); // comprobación: debe volver a leerse bien antes de escribir
            Directory.CreateDirectory(Path.GetDirectoryName(juegos));
            File.WriteAllText(juegos, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(filas.Where(f => f.J != null && (f.Marcado || f.J.propio)).Select(f => f.J).ToList()), new UTF8Encoding(false));
            Rutas.Respaldar(apps); File.WriteAllText(apps, n, new UTF8Encoding(false));
            Log.Escribir("Lista de Moonlight guardada: " + filas.Count(f => f.Marcado) + " entradas");
        }
    }
}
