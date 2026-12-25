// Pkdor Lanzador: lo ejecuta Sunshine al elegir un juego en Moonlight.
// Abre el juego, espera a que se cierre y termina; Sunshine entonces acaba la sesión.
// Se ejecuta con los permisos normales del usuario, nunca como administrador.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

[assembly: AssemblyTitle("Pkdor Lanzador")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace Pkdor
{
    public class Ficha
    {
        public string id, nombre, abrir, argumentos, carpeta, paquete;
        public List<string> vigilar = new List<string>(), ejecutables = new List<string>();
    }

    public static class Lanzador
    {
        static readonly string Dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        static void Log(string t)
        {
            try
            {
                string f = Path.Combine(Dir, @"datos\lanzador.log"); Directory.CreateDirectory(Path.GetDirectoryName(f));
                if (File.Exists(f) && new FileInfo(f).Length > 500000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + t + "\r\n");
            }
            catch { }
        }

        [STAThread]
        public static int Main(string[] a)
        {
            try
            {
                if (a.Length == 0) return 1;
                var l = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Ficha>>(File.ReadAllText(Path.Combine(Dir, @"datos\juegos.json")));
                var j = l.FirstOrDefault(x => x.id == a[0]); if (j == null) { Log("No encuentro " + a[0]); return 1; }
                Log("Abriendo " + j.nombre + " (" + j.id + ")");
                Abrir(j);
                if (j.vigilar.Count == 0 && j.ejecutables.Count == 0) return 0; // tiendas: la sesión sigue hasta que la cierres en Moonlight
                Esperar(j);
                Log("Cerrado " + j.nombre);
                return 0;
            }
            catch (Exception e) { Log("ERROR: " + e); return 1; }
        }

        // Pide al escritorio de Windows que abra el juego. Así no depende de Sunshine:
        // terminar la sesión no cierra a la fuerza Steam ni el juego.
        static void Abrir(Ficha j)
        {
            try
            {
                dynamic ventanas = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
                object vacio = 0, raiz = null; int hwnd;
                dynamic escritorio = ((IShellWindows)ventanas).FindWindowSW(ref vacio, ref raiz, 8, out hwnd, 1);
                escritorio.Document.Application.ShellExecute(j.abrir, j.argumentos ?? "", j.carpeta ?? "", "open", 1);
            }
            catch (Exception e)
            {
                Log("Apertura directa (" + e.Message + ")");
                Process.Start(new ProcessStartInfo(j.abrir, j.argumentos ?? "") { UseShellExecute = true, WorkingDirectory = j.carpeta ?? "" });
            }
        }

        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
        interface IShellWindows
        {
            [DispId(0x60020008)] [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW([MarshalAs(UnmanagedType.Struct)] ref object loc, [MarshalAs(UnmanagedType.Struct)] ref object raiz, int clase, out int hwnd, int opciones);
        }

        static readonly Regex Ayudantes = new Regex("crash|redist|setup|unins|gamelaunchhelper|errorreport", RegexOptions.IgnoreCase);

        public static bool Coincide(Ficha j, string ruta, string exe, HashSet<string> nombres)
        {
            if (Ayudantes.IsMatch(exe)) return false;
            if (ruta != null)
            {
                foreach (var d in j.vigilar) if (ruta.StartsWith(d.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true;
                if (!string.IsNullOrEmpty(j.paquete) && ruta.IndexOf(@"\WindowsApps\" + j.paquete + "_", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                // Programa añadido a mano: basta con que sea el mismo archivo.
                return j.vigilar.Count == 0 && string.Equals(ruta, j.abrir, StringComparison.OrdinalIgnoreCase);
            }
            return nombres.Contains(exe); // Windows no deja ver la ruta (antitrampas, administrador)
        }

        static HashSet<string> Nombres(Ficha j)
        {
            var n = new HashSet<string>(j.ejecutables ?? new List<string>(), StringComparer.OrdinalIgnoreCase); var tope = Stopwatch.StartNew(); var cola = new Queue<string>(j.vigilar);
            while (cola.Count > 0 && tope.ElapsedMilliseconds < 10000)
                try { string d = cola.Dequeue(); foreach (var f in Directory.GetFiles(d, "*.exe")) if (!Ayudantes.IsMatch(Path.GetFileName(f))) n.Add(Path.GetFileName(f)); foreach (var s in Directory.GetDirectories(d)) cola.Enqueue(s); } catch { }
            return n;
        }

        static bool EnMarcha(Ficha j, HashSet<string> nombres)
        {
            int yo = Process.GetCurrentProcess().SessionId; bool si = false;
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    if (si || p.Id < 5) continue;
                    try { if (p.SessionId != yo) continue; } catch { continue; }
                    si = Coincide(j, Ruta(p.Id), p.ProcessName + ".exe", nombres);
                }
            return si;
        }

        static string Ruta(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null;
            try { var s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageNameW(h, 0, s, ref n) ? s.ToString() : null; } finally { CloseHandle(h); }
        }
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acc, bool inh, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, int f, StringBuilder s, ref int n);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        static void Esperar(Ficha j)
        {
            var nombres = Nombres(j); Stopwatch visto = null, ausente = null;
            // Sin límite para aparecer: Steam puede estar actualizando el juego. La sesión se cierra desde Moonlight si hace falta.
            while (true)
            {
                Thread.Sleep(2000);
                if (EnMarcha(j, nombres)) { if (visto == null) { visto = Stopwatch.StartNew(); Log("En marcha"); } ausente = null; continue; }
                if (visto == null) continue;
                if (ausente == null) ausente = Stopwatch.StartNew();
                // Al principio muchos juegos pasan por un lanzador que se cierra antes de abrir el juego real.
                int margen = visto.Elapsed.TotalSeconds - ausente.Elapsed.TotalSeconds < 90 ? 60 : 8;
                if (ausente.Elapsed.TotalSeconds >= margen) return;
            }
        }
    }
}
