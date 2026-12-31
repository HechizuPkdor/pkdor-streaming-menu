// Monitor de rendimiento sobre el juego, en una esquina. Los clics lo atraviesan y nunca toma el foco.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Pkdor
{
    public class MonitorPantalla : Cristal
    {
        public const string No = "no", Minimo = "minimo", Compacto = "compacto", Completo = "completo", Cambio = Unica.P + "MonitorCambio";
        public static readonly string[] Modos = { No, Minimo, Compacto, Completo }, Esquinas = { "arriba_izquierda", "arriba_derecha", "abajo_izquierda", "abajo_derecha" };
        public static string Nombre(string m) { return m == Minimo ? "Mínimo" : m == Compacto ? "Compacto" : m == Completo ? "Completo" : "Desactivado"; }
        public static string NombreEsquina(string e) { return e == "arriba_derecha" ? "Arriba a la derecha" : e == "abajo_izquierda" ? "Abajo a la izquierda" : e == "abajo_derecha" ? "Abajo a la derecha" : "Arriba a la izquierda"; }

        // ---- Preferencias. Archivo propio, porque las cambian el menú, el icono y la ventana.
        static readonly string Archivo = Path.Combine(Rutas.Datos, "monitor.txt");
        static string Valor(string k, string[] validos)
        {
            try { if (File.Exists(Archivo)) foreach (var l in File.ReadAllLines(Archivo)) if (l.StartsWith(k + "=") && validos.Contains(l.Substring(k.Length + 1))) return l.Substring(k.Length + 1); } catch (IOException) { } return validos[0];
        }
        public static string Modo { get { return Valor("modo", Modos); } }
        public static string Esquina { get { return Valor("esquina", Esquinas); } }
        public static void Elegir(string modo, string esquina)
        {
            string m = modo ?? Modo, e = esquina ?? Esquina; Directory.CreateDirectory(Rutas.Datos); File.WriteAllLines(Archivo, new[] { "modo=" + m, "esquina=" + e });
            Log.Escribir("Monitor: " + Nombre(m).ToLowerInvariant() + ", " + NombreEsquina(e).ToLowerInvariant()); Unica.Avisar(Cambio);
        }

        // ---- Qué se enseña. Null en el valor: título de sección.
        public class Linea { public string N, V; public bool Grande, Titulo; public Linea(string n, string v) { N = n; V = v; } }
        public class Datos { public Muestra M; public double Fps, Bajo, Reales; public float[] Tiempos = new float[0]; public LecturaGrafica G; public bool HayFps; }
        static string Pc(double x) { return (x > 0 && x < 10 ? x.ToString("0.0") : x.ToString("0")) + " %"; }
        static string G(double mb) { return mb >= 1024 ? (mb / 1024).ToString("0.0") + " GB" : mb.ToString("0") + " MB"; }
        static string De(double a, double b) { return b > 0 ? (a / 1024).ToString("0.0") + " / " + (b / 1024).ToString("0") + " GB" : G(a); }

        public static List<Linea> Lineas(Datos d, bool todo)
        {
            var l = new List<Linea>(); var m = d.M; Action<string, string> f = (n, v) => l.Add(new Linea(n, v)); Action<string> t = n => l.Add(new Linea(n, "") { Titulo = true }); Func<double, bool> hay = x => !double.IsNaN(x) && x > 0;
            string fps = !d.HayFps ? "no disponible" : d.Fps > 0 ? d.Fps.ToString("0") : "–"; l.Add(new Linea("FPS", fps) { Grande = d.HayFps });
            // Generadas: las que llegan a pantalla y el juego no ha calculado. Con menos de un 30 % de más es solo variación entre lecturas.
            bool genera = d.Reales > 0 && d.Fps > d.Reales * 1.3; if (genera) f("Reales", d.Reales.ToString("0") + "  (×" + Math.Round(d.Fps / d.Reales).ToString("0") + ")");
            if (!todo)
            {
                if (d.HayFps) f("1 % más bajo", d.Bajo > 0 ? d.Bajo.ToString("0") + " FPS" : "–");
                f("Gráfica", Pc(m.gpuTotal) + (hay(d.G.temperatura) ? "  " + d.G.temperatura.ToString("0") + " °C" : "")); f("VRAM", De(m.vramTotal, m.vramHay)); f("Procesador", Pc(m.cpuTotal)); f("RAM", De(m.ramTotal, m.ramHay));
                if (!m.activa) { f("Transmisión", "parada"); return l; }
                t("Transmisión"); f("Codificador", Pc(m.cod) + (m.latencia > 0 ? "  " + m.latencia.ToString("0.0") + " ms" : "")); f("Red enviada", m.red.ToString("0.0") + " Mbps"); return l;
            }
            if (d.Fps > 0) { f("Generados", genera ? (d.Fps - d.Reales).ToString("0") : d.Reales > 0 ? "0" : "el juego no lo indica"); f("1 % más bajo", d.Bajo > 0 ? d.Bajo.ToString("0") + " FPS" : "–"); f("Tiempo por imagen", (1000 / d.Fps).ToString("0.0") + " ms"); }
            t("Gráfica"); f("Uso", Pc(m.gpuTotal)); f("VRAM", De(m.vramTotal, m.vramHay)); if (hay(d.G.temperatura)) f("Temperatura", d.G.temperatura.ToString("0") + " °C"); if (hay(d.G.relojNucleo)) f("Reloj", d.G.relojNucleo.ToString("0") + " MHz"); if (hay(m.vatios)) f("Consumo", m.vatios.ToString("0") + " W"); else if (hay(d.G.potencia)) f("Consumo", d.G.potencia.ToString("0") + " % del límite"); if (hay(d.G.ventilador)) f("Ventilador", d.G.ventilador.ToString("0") + " rpm");
            t("PC"); f("Procesador", Pc(m.cpuTotal)); f("RAM", De(m.ramTotal, m.ramHay));
            t("Transmisión"); if (!m.activa) f("Estado", "parada"); f("Gráfica", Pc(m.gpu)); f("Procesador", Pc(m.cpu)); f("Codificador", Pc(m.cod)); if (m.latencia > 0) f("Codificar cada imagen", m.latencia.ToString("0.0") + " ms"); if (m.fps > 0) f("FPS enviados", m.fps.ToString("0")); f("VRAM", G(m.vram)); f("RAM", G(m.ram)); f("Red enviada", m.red.ToString("0.0") + " Mbps");
            return l;
        }

        // Mínimo: una sola fila. El hueco reservado evita que el recuadro cambie de ancho con cada lectura.
        static readonly string[] Huecos = { "888", "100 %", "88,8 GB", "100 %", "88,8 GB", "100 %", "88,8 Mbps" };
        public static List<Linea> Minimas(Datos d)
        {
            return new List<Linea> { new Linea("FPS", d.HayFps && d.Fps > 0 ? d.Fps.ToString("0") : "–"), new Linea("GPU", d.M.gpuTotal.ToString("0") + " %"), new Linea("VRAM", G(d.M.vramTotal)), new Linea("CPU", d.M.cpuTotal.ToString("0") + " %"), new Linea("RAM", G(d.M.ramTotal)), new Linea("Codif.", d.M.cod.ToString("0") + " %"), new Linea("Red", d.M.red.ToString(d.M.red < 100 ? "0.0" : "0") + " Mbps") };
        }

        // ---- Ventana
        readonly Thread hilo; volatile bool fin; readonly AutoResetEvent ya = new AutoResetEvent(false); string modo, esquina; Datos ultimo; List<Linea> lineas = new List<Linea>(); int[] anchos; int pid; bool avisado;

        public MonitorPantalla() : base(Screen.PrimaryScreen.Bounds)
        {
            Leer(); hilo = new Thread(Medir) { IsBackground = true, Name = "Monitor" }; hilo.SetApartmentState(ApartmentState.MTA); var h = Handle; hilo.Start();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000020; return c; } }
        public void Leer() { modo = Modo; esquina = Esquina; if (ultimo != null) Pintar(ultimo); ya.Set(); }
        public void AlDia() { if (modo != Modo || esquina != Esquina) Leer(); }
        protected override void OnFormClosed(FormClosedEventArgs e) { fin = true; ya.Set(); base.OnFormClosed(e); }

        // Lee en otro hilo una vez por segundo: abrir los contadores tarda y no debe frenar el menú.
        void Medir()
        {
            try
            {
                using (var c = new Consumo()) using (var f = new ContadorFps())
                {
                    if (!f.Disponible) Log.Escribir("Monitor: sin FPS. " + f.Error); bool visto = false; ya.WaitOne(700);
                    while (!fin)
                    {
                        // El juego es la ventana de delante; con el menú abierto o el escritorio delante, sigue contando el último.
                        IntPtr v = Ventanas.GetForegroundWindow(); int p = Ventanas.EsEscritorio(v) ? 0 : Ventanas.Proceso(v); if (p != 0 && p != yo) pid = p;
                        var d = new Datos { M = c.Tomar(), HayFps = f.Disponible, G = Grafica.Leer() }; if (pid != 0 && f.Disponible) { d.Fps = f.Fps(pid); d.Bajo = f.Bajo1(pid); d.Reales = f.Reales(pid); d.Tiempos = f.Tiempos(pid, 120); }
                        if (!visto && d.Fps > 0) { visto = true; Log.Escribir("Monitor: midiendo FPS (" + d.Fps.ToString("0") + ")"); } // para saber, si algo falla, hasta dónde llegó
                        var zona = p != 0 ? Screen.FromHandle(v).Bounds : Zona; if (fin) return;
                        try { BeginInvoke(new Action(() => { Zona = zona; Pintar(d); })); } catch (InvalidOperationException) { return; }
                        ya.WaitOne(1000);
                    }
                }
            }
            catch (Exception e) { if (!avisado) { avisado = true; Log.Escribir("Monitor: " + e); } }
        }
        static readonly int yo = System.Diagnostics.Process.GetCurrentProcess().Id;

        const int Fila = 25, Alta = 40, Borde = 12, Curva = 46, Franja = 34, Hueco = 11;
        void Pintar(Datos d) { if (IsDisposed) return; var r = Colocar(d); Presentar(r, 0.92f, g => Dibujar(g, r.Size)); if (!Visible) Show(); Delante(); }
        Rectangle Colocar(Datos d)
        {
            ultimo = d; bool todo = modo == Completo; lineas = Lineas(d, todo); Medir(Zona);
            bool fila = modo == Minimo; if (fila) { lineas = Minimas(d); using (var a = Letra(14)) using (var b = Letra(16, true)) anchos = lineas.Select((l, i) => (int)Math.Ceiling(Medida(l.N, a) + P(6) + Math.Max(Medida(l.V, b), Medida(Huecos[i], b)))).ToArray(); }
            int an = fila ? anchos.Sum() + 2 * P(Borde) + 2 * P(Hueco) * (anchos.Length - 1) : P(todo ? 300 : 270), al = fila ? P(Franja) : P(2 * Borde + lineas.Sum(l => l.Grande ? Alta : Fila) + (todo && d.Tiempos.Length > 1 ? Curva : 0)), m = P(14);
            int x = esquina.EndsWith("izquierda") ? Zona.X + m : Zona.Right - an - m, y = esquina.StartsWith("arriba") ? Zona.Y + m : Zona.Bottom - al - m;
            return new Rectangle(x, y, an, al);
        }
        void Dibujar(Graphics g, Size s)
        {
            Placa(g, new RectangleF(1, 1, s.Width - 2, s.Height - 2), P(modo == Minimo ? 11 : 14), null, Point.Empty, 1.2f, false); if (modo == Minimo) { Fila1(g, s); return; } int m = P(Borde + 2), an = s.Width - 2 * m, y = P(Borde);
            using (var fn = Letra(17)) using (var ff = Letra(17, true)) using (var fg = Letra(30, true))
                foreach (var l in lineas)
                {
                    int al = P(l.Grande ? Alta : Fila); var r = new Rectangle(m, y, an, al); y += al;
                    Escribir(g, l.N, l.Titulo ? ff : fn, r, l.Titulo ? Acento : Suave); if (!l.Titulo) Escribir(g, l.V, l.Grande ? fg : ff, r, Texto, true);
                }
            if (modo == Completo && ultimo != null && ultimo.Tiempos.Length > 1) Grafico(g, new Rectangle(m, y + P(8), an, P(Curva - 10)), ultimo.Tiempos);
        }
        void Fila1(Graphics g, Size s)
        {
            int x = P(Borde), al = s.Height; using (var fn = Letra(14)) using (var fv = Letra(16, true)) using (var raya = new Pen(Color.FromArgb(56, 255, 255, 255), Math.Max(1f, U)))
                for (int i = 0; i < lineas.Count; i++)
                {
                    var r = new Rectangle(x, 0, anchos[i], al - P(1)); Escribir(g, lineas[i].N, fn, r, Suave); Escribir(g, lineas[i].V, fv, r, i == 0 ? Acento : Texto, true); x += anchos[i] + P(Hueco);
                    if (i < lineas.Count - 1) g.DrawLine(raya, x, al * 0.28f, x, al * 0.72f); x += P(Hueco);
                }
        }
#if PRUEBA
        // Lo dibuja en un archivo, sin enseñarlo.
        public static void Foto(string archivo, string modo, Datos d, Size pantalla)
        {
            using (var f = new MonitorPantalla(true) { modo = modo, esquina = Esquinas[0], Zona = new Rectangle(Point.Empty, pantalla) }) { var r = f.Colocar(d); using (var b = new Bitmap(r.Width, r.Height)) { using (var g = Graphics.FromImage(b)) { g.Clear(Color.FromArgb(70, 90, 60)); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; f.Dibujar(g, r.Size); } b.Save(archivo); } }
        }
        MonitorPantalla(bool quieto) : base(Screen.PrimaryScreen.Bounds) { }
#endif
        // Tiempo de cada imagen: una línea plana es fluidez, los picos son tirones.
        static void Grafico(Graphics g, Rectangle r, float[] t)
        {
            float tope = Math.Max(20f, Math.Min(100f, t.Max() * 1.15f)); var p = new PointF[t.Length]; for (int i = 0; i < t.Length; i++) p[i] = new PointF(r.X + r.Width * i / (float)(t.Length - 1), r.Bottom - r.Height * Math.Min(tope, t[i]) / tope);
            using (var b = new Pen(Color.FromArgb(60, 255, 255, 255))) g.DrawLine(b, r.X, r.Bottom, r.Right, r.Bottom); using (var b = new Pen(Acento, 1.6f)) g.DrawLines(b, p);
        }
    }
}
