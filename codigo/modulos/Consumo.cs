// Mide cuántos recursos usa la transmisión, con los contadores de Windows y, si la hay, la gráfica NVIDIA. Solo lee.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Pkdor
{
    public class Parte { public string nombre; public double cpu, gpu, ram; }
    // Porcentajes sobre el total del PC; memorias en MB; red en Mbps; latencia en ms.
    public class Muestra
    {
        public bool activa; public double cpu, cpuTotal, gpu, gpuTotal, cod, codTotal, ram, ramTotal, ramHay, vram, vramTotal, vramHay, red, latencia, fps, vatios;
        public List<Parte> partes = new List<Parte>();
    }
    public class Informe { public string fecha; public double minutos; public bool enCurso; public int muestras; public Muestra media, pico; }

    public class Consumo : IDisposable
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string s, IntPtr u, out IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr q, string p, IntPtr u, out IntPtr c);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(IntPtr c, uint f, ref uint t, out uint n, IntPtr b);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr q);
        // Solo desde System32, para no cargar por error otra biblioteca con el mismo nombre.
        const DllImportSearchPath Sis = DllImportSearchPath.System32;
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(Sis)] static extern int nvmlInit_v2();
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(Sis)] static extern int nvmlShutdown();
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(Sis)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(Sis)] static extern int nvmlDeviceGetEncoderStats(IntPtr d, out uint sesiones, out uint fps, out uint us);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(Sis)] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
        [StructLayout(LayoutKind.Sequential)] struct MEMNV { public ulong total, libre, uso; }
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(Sis)] static extern int nvmlDeviceGetMemoryInfo(IntPtr d, out MEMNV m);
        [StructLayout(LayoutKind.Sequential)] struct MEM { public uint tam, carga; public ulong total, libre, a, b, c, d, e; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);

        readonly IntPtr q; readonly Dictionary<string, IntPtr> cs = new Dictionary<string, IntPtr>(); IntPtr nv; readonly bool hayNv; readonly double vramHay; int hostVirtual = -1; DateTime proximaBusqueda = DateTime.MinValue;

        public Consumo()
        {
            if (PdhOpenQueryW(null, IntPtr.Zero, out q) != 0) throw new Exception("Windows no permite leer los contadores de rendimiento.");
            foreach (var p in new[] { @"\GPU Engine(*)\Utilization Percentage", @"\GPU Process Memory(*)\Dedicated Usage", @"\GPU Adapter Memory(*)\Dedicated Usage", @"\Processor Information(_Total)\% Processor Time", @"\Network Interface(*)\Bytes Sent/sec" }
                .Concat(new[] { "sunshine", "Pkdor", "PantallaVirtual", "WUDFHost" }.SelectMany(n => new[] { "ID Process", "% Processor Time", "Working Set - Private" }.Select(k => @"\Process(" + n + @"*)\" + k))))
            { IntPtr c; if (PdhAddEnglishCounterW(q, p, IntPtr.Zero, out c) == 0) cs[p] = c; }
            PdhCollectQueryData(q);
            try { MEMNV m; hayNv = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out nv) == 0; if (hayNv && nvmlDeviceGetMemoryInfo(nv, out m) == 0) vramHay = m.total / 1048576.0; } catch (Exception) { hayNv = false; } // sin gráfica NVIDIA
            if (vramHay == 0) vramHay = VramRegistro();
        }
        public void Dispose() { PdhCloseQuery(q); if (hayNv) try { nvmlShutdown(); } catch { } }

        static double VramRegistro()
        {
            double r = 0; try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) foreach (var n in k.GetSubKeyNames().Where(x => x.Length == 4 && x.All(char.IsDigit))) using (var s = k.OpenSubKey(n)) { var v = s.GetValue("HardwareInformation.qwMemorySize"); if (v is long) r = Math.Max(r, (long)v / 1048576.0); } } catch { } return r;
        }

        List<KeyValuePair<string, double>> Leer(string p)
        {
            var r = new List<KeyValuePair<string, double>>(); IntPtr c; if (!cs.TryGetValue(p, out c)) return r; uint t = 0, n; if (PdhGetFormattedCounterArrayW(c, 0x8200, ref t, out n, IntPtr.Zero) != 0x800007D2) return r;
            var b = Marshal.AllocHGlobal((int)t);
            try { if (PdhGetFormattedCounterArrayW(c, 0x8200, ref t, out n, b) == 0) for (int i = 0; i < n; i++) { var x = b + i * 24; uint st = (uint)Marshal.ReadInt32(x, 8); r.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(x)), st > 1 ? 0 : BitConverter.Int64BitsToDouble(Marshal.ReadInt64(x, 16)))); } }
            finally { Marshal.FreeHGlobal(b); }
            return r;
        }

        class Proc { public int id; public double cpu, ram; }
        List<Proc> Procesos(string n)
        {
            var a = Leer(@"\Process(" + n + @"*)\ID Process"); var b = Leer(@"\Process(" + n + @"*)\% Processor Time"); var c = Leer(@"\Process(" + n + @"*)\Working Set - Private"); var r = new List<Proc>();
            for (int i = 0; i < Math.Min(a.Count, Math.Min(b.Count, c.Count)); i++) r.Add(new Proc { id = (int)a[i].Value, cpu = b[i].Value / Environment.ProcessorCount, ram = c[i].Value / 1048576 });
            return r;
        }

        // El driver de pantalla vive en un proceso genérico de Windows: se reconoce por la biblioteca que tiene cargada.
        int HostVirtual(List<Proc> hosts)
        {
            if (hosts.Any(h => h.id == hostVirtual)) return hostVirtual; if (DateTime.Now < proximaBusqueda) return -1; proximaBusqueda = DateTime.Now.AddSeconds(20);
            foreach (var h in hosts) try { using (var p = Process.GetProcessById(h.id)) if (p.Modules.Cast<ProcessModule>().Any(m => m.ModuleName.Equals("MttVDD.dll", StringComparison.OrdinalIgnoreCase))) return hostVirtual = h.id; } catch { }
            return -1;
        }

        static int Pid(string n) { int f = n.IndexOf('_', 4), id; return n.StartsWith("pid_") && f > 4 && int.TryParse(n.Substring(4, f - 4), out id) ? id : -1; }
        static string Motor(string n) { int i = n.IndexOf("luid_"); return i < 0 ? n : n.Substring(i); }

        // Llamar cada uno o dos segundos: los porcentajes son la media desde la lectura anterior.
        public Muestra Tomar()
        {
            PdhCollectQueryData(q); int yo = Process.GetCurrentProcess().Id; var m = new Muestra { vramHay = vramHay };
            var su = Procesos("sunshine"); var pk = Procesos("Pkdor").Concat(Procesos("PantallaVirtual")).Where(p => p.id != yo).ToList(); var ho = Procesos("WUDFHost"); int hv = HostVirtual(ho); var vi = ho.Where(h => h.id == hv).ToList();
            var gr = new[] { new { n = "Sunshine", p = su }, new { n = "Pantalla virtual", p = vi }, new { n = "Esta aplicación", p = pk } }; var ids = new HashSet<int>(gr.SelectMany(g => g.p).Select(p => p.id));

            var mo = Leer(@"\GPU Engine(*)\Utilization Percentage").GroupBy(x => Motor(x.Key)).ToList();
            // Motor gráfico: el más usado de tipo 3D. Codificador: igual, entre los de vídeo.
            var g3 = mo.Where(g => g.Key.EndsWith("engtype_3D")).OrderByDescending(g => g.Sum(x => x.Value)).FirstOrDefault(); var gc = mo.Where(g => g.Key.Contains("VideoEncode") || g.Key.Contains("Video Codec")).OrderByDescending(g => g.Where(x => ids.Contains(Pid(x.Key))).Sum(x => x.Value)).ThenByDescending(g => g.Sum(x => x.Value)).FirstOrDefault();
            if (g3 != null) m.gpuTotal = g3.Sum(x => x.Value); if (gc != null) { m.codTotal = gc.Sum(x => x.Value); m.cod = gc.Where(x => ids.Contains(Pid(x.Key))).Sum(x => x.Value); }
            foreach (var g in gr)
            {
                var ii = new HashSet<int>(g.p.Select(p => p.id)); var pa = new Parte { nombre = g.n, cpu = g.p.Sum(p => p.cpu), ram = g.p.Sum(p => p.ram), gpu = g3 == null ? 0 : g3.Where(x => ii.Contains(Pid(x.Key))).Sum(x => x.Value) };
                m.cpu += pa.cpu; m.ram += pa.ram; m.gpu += pa.gpu; m.partes.Add(pa);
            }
            m.cpuTotal = Leer(@"\Processor Information(_Total)\% Processor Time").Select(x => x.Value).FirstOrDefault(); m.vram = Leer(@"\GPU Process Memory(*)\Dedicated Usage").Where(x => ids.Contains(Pid(x.Key))).Sum(x => x.Value) / 1048576; m.vramTotal = Leer(@"\GPU Adapter Memory(*)\Dedicated Usage").Select(x => x.Value).DefaultIfEmpty(0).Max() / 1048576;
            m.red = Leer(@"\Network Interface(*)\Bytes Sent/sec").Select(x => x.Value).DefaultIfEmpty(0).Max() * 8 / 1e6;
            var k = new MEM { tam = 64 }; if (GlobalMemoryStatusEx(ref k)) { m.ramHay = k.total / 1048576.0; m.ramTotal = (k.total - k.libre) / 1048576.0; }
            uint a, f, us; if (hayNv) try { if (nvmlDeviceGetEncoderStats(nv, out a, out f, out us) == 0 && a > 0) { m.latencia = us / 1000.0; m.fps = f; } if (nvmlDeviceGetPowerUsage(nv, out a) == 0) m.vatios = a / 1000.0; } catch (EntryPointNotFoundException) { }
            m.cpuTotal = Tope(Math.Max(m.cpuTotal, m.cpu)); m.gpuTotal = Tope(Math.Max(m.gpuTotal, m.gpu)); m.codTotal = Tope(Math.Max(m.codTotal, m.cod)); m.vramTotal = Math.Max(m.vramTotal, m.vram); m.activa = m.cod > 0.1 || (File.Exists(Rutas.Estado) && m.red > 1); return m;
        }
        static double Tope(double x) { return Math.Min(100, x); }

        // ---- Resumen de muchas muestras
        static readonly System.Reflection.FieldInfo[] Campos = typeof(Muestra).GetFields().Where(f => f.FieldType == typeof(double)).ToArray();
        public static Informe Resumir(List<Muestra> l, DateTime inicio, bool enCurso)
        {
            var r = new Informe { fecha = inicio.ToString("dd/MM/yyyy HH:mm"), minutos = l.Count * 2 / 60.0, enCurso = enCurso, muestras = l.Count, media = new Muestra(), pico = new Muestra() }; if (l.Count == 0) return r;
            // El "pico" es el valor que solo se supera el 5 % del tiempo: descarta los picos sueltos de un instante.
            foreach (var f in Campos) { var v = l.Select(x => (double)f.GetValue(x)).OrderBy(x => x).ToList(); f.SetValue(r.media, v.Average()); f.SetValue(r.pico, v[(int)Math.Ceiling((v.Count - 1) * 0.95)]); }
            foreach (var g in l.SelectMany(x => x.partes).GroupBy(p => p.nombre)) r.media.partes.Add(new Parte { nombre = g.Key, cpu = g.Average(p => p.cpu), gpu = g.Average(p => p.gpu), ram = g.Average(p => p.ram) });
            return r;
        }

        public static string Veredicto(Muestra m) { return m.gpu < 6 && m.cpu < 5 ? "Bajo" : m.gpu < 14 && m.cpu < 10 ? "Medio" : "Alto"; }
        public static string Explicar(Muestra m)
        {
            string v = Veredicto(m); if (v == "Bajo") return "La transmisión apenas quita recursos a tus juegos."; string q = m.gpu >= m.cpu ? "gráfica" : "procesador";
            return v == "Medio" ? "La transmisión usa una parte apreciable de " + (q == "gráfica" ? "la gráfica" : "el procesador") + ". En juegos exigentes podrías notar algunos FPS menos." : "La transmisión usa bastante " + (q == "gráfica" ? "gráfica" : "procesador") + ". Baja la resolución o los FPS en Moonlight, o el preset de NVENC en Sunshine.";
        }
    }

    // Graba el consumo mientras juegas, en un proceso mínimo que no necesita la ventana abierta.
    public static class Grabacion
    {
        public const string Fin = "PkdorStreaming.FinMedida", Turno = "PkdorStreaming.Medida"; static readonly string Archivo = Path.Combine(Rutas.Datos, "rendimiento.json");
        public static bool EnMarcha { get { EventWaitHandle e; if (!EventWaitHandle.TryOpenExisting(Fin, out e)) return false; e.Dispose(); return true; } }
        public static Informe Leer() { try { return File.Exists(Archivo) ? new JavaScriptSerializer().Deserialize<Informe>(File.ReadAllText(Archivo)) : null; } catch (Exception) { return null; } }
        static void Guardar(Informe i) { try { Directory.CreateDirectory(Rutas.Datos); string t = Archivo + ".tmp"; File.WriteAllText(t, new JavaScriptSerializer().Serialize(i), new UTF8Encoding(false)); if (File.Exists(Archivo)) File.Replace(t, Archivo, null); else File.Move(t, Archivo); } catch (IOException e) { Log.Escribir("Rendimiento: " + e.Message); } }

        // Espera a que haya transmisión, mide mientras dura y termina sola 30 segundos después, o a las 4 horas.
        public static int Ejecutar()
        {
            Mutex m; if (!Unica.Tomar(Turno, 0, out m)) return 0; var l = new List<Muestra>(); var ini = DateTime.Now; DateTime? parada = null; int n = 0;
            using (var fin = new EventWaitHandle(false, EventResetMode.AutoReset, Fin)) using (var c = new Consumo())
            {
                Guardar(new Informe { fecha = ini.ToString("dd/MM/yyyy HH:mm"), enCurso = true, media = new Muestra(), pico = new Muestra() });
                while (!fin.WaitOne(2000) && DateTime.Now - ini < TimeSpan.FromHours(4))
                {
                    var x = c.Tomar(); if (x.activa) { l.Add(x); parada = null; } else if (l.Count > 0) { if (parada == null) parada = DateTime.Now; if (DateTime.Now - parada > TimeSpan.FromSeconds(30)) break; }
                    if (++n % 15 == 0) Guardar(Consumo.Resumir(l, ini, true));
                }
            }
            Guardar(Consumo.Resumir(l, ini, false)); GC.KeepAlive(m); return 0;
        }
    }
}
