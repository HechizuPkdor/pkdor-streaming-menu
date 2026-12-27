// Detiene el juego mientras el menú está abierto, para que no reciba el mando. Muchos juegos lo leen aunque no estén delante, y Windows no permite quitárselo.
//
// Se usa el "cambio de estado" de Windows 11: pertenece a este proceso, así que si fallara, Windows reanuda el juego solo.
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Pkdor
{
    public static class Pausa
    {
        [DllImport("ntdll.dll")] static extern int NtCreateProcessStateChange(out IntPtr h, uint acceso, IntPtr atributos, IntPtr proceso, uint reservado);
        [DllImport("ntdll.dll")] static extern int NtChangeProcessState(IntPtr h, IntPtr proceso, int cambio, IntPtr extra, IntPtr tam, uint reservado);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint a, bool h, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int l, t, r, b; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);

        static IntPtr cambio, proceso; static readonly object cerrojo = new object();
        public static bool Puesta { get { return cambio != IntPtr.Zero; } }

        // Los juegos en línea protegidos podrían tomarlo por una trampa: a esos no se les toca.
        static readonly string[] Vigilantes = { "EasyAntiCheat", "EasyAntiCheat_EOS", "BEService", "BEService_x64" }, Nunca = { "explorer", "sunshine", "dwm", "claude", "valorant-win64-shipping", "league of legends" };
        // Por qué no se detiene, o null si se puede.
        public static string Impide(IntPtr ventana, out int pid)
        {
            pid = Ventanas.Proceso(ventana); RECT r; GetWindowRect(ventana, out r); var p = Screen.FromHandle(ventana).Bounds; if (r.l > p.Left || r.t > p.Top || r.r < p.Right || r.b < p.Bottom) return "no ocupa toda la pantalla";
            string n; try { using (var x = Process.GetProcessById(pid)) n = x.ProcessName; } catch (ArgumentException) { return "ya no existe"; }
            if (pid < 5 || pid == Process.GetCurrentProcess().Id || Nunca.Contains(n.ToLowerInvariant())) return "no es un juego que se deba detener";
            foreach (var v in Vigilantes) { var l = Process.GetProcessesByName(v); foreach (var x in l) x.Dispose(); if (l.Length > 0) return "hay un sistema antitrampas en marcha"; } return null;
        }
        public static void Poner(IntPtr ventana)
        {
            int pid; string no = Impide(ventana, out pid); if (no != null) { Log.Escribir("El juego sigue en marcha con el menú abierto: " + no); return; } string e = Poner(pid); if (e != null) Log.Escribir("El juego sigue en marcha con el menú abierto: " + e);
        }
        // Devuelve el motivo si no se pudo.
        public static string Poner(int pid)
        {
            lock (cerrojo)
            {
                Soltar(); proceso = OpenProcess(0x0800 | 0x0200, false, pid); if (proceso == IntPtr.Zero) return "Windows no da acceso (" + Marshal.GetLastWin32Error() + ")";
                int r; try { r = NtCreateProcessStateChange(out cambio, 0x1F0001, IntPtr.Zero, proceso, 0); if (r == 0) r = NtChangeProcessState(cambio, proceso, 0, IntPtr.Zero, IntPtr.Zero, 0); } catch (EntryPointNotFoundException) { r = -1; } // Windows 10
                if (r == 0) return null; Soltar(); return "Windows no lo permite (0x" + r.ToString("X8") + ")";
            }
        }
        public static void Soltar()
        {
            lock (cerrojo) { if (cambio != IntPtr.Zero) { NtChangeProcessState(cambio, proceso, 1, IntPtr.Zero, IntPtr.Zero, 0); CloseHandle(cambio); cambio = IntPtr.Zero; } if (proceso != IntPtr.Zero) { CloseHandle(proceso); proceso = IntPtr.Zero; } }
        }
    }
}
