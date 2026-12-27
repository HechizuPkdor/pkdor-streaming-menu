// Lee los mandos para abrir y manejar el menú sobre el juego. Entiende los dos que crea Sunshine: Xbox 360 y PlayStation 4.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Pkdor
{
    [Flags]
    public enum Boton { Nada = 0, Arriba = 1, Abajo = 2, Izquierda = 4, Derecha = 8, Start = 0x10, Select = 0x20, L3 = 0x40, R3 = 0x80, L1 = 0x100, R1 = 0x200, L2 = 0x10000, R2 = 0x20000, Aceptar = 0x1000, Volver = 0x2000, X = 0x4000, Y = 0x8000 }

    // Convierte el estado del mando en órdenes: abrir, moverse y elegir. Sin dependencias, para poder comprobarlo.
    public class LectorMando
    {
        public const int Mantener = 600, Espera = 400, Repetir = 130;
        Boton antes; long desde = -1, mov; bool abierto, limpio = true, usada;

        // Con el menú cerrado devuelve "abrir". Abierto: "arriba", "abajo", "aceptar", "volver" o "cerrar".
        public string Paso(Boton b, Boton combo, bool menu, long ms)
        {
            if (menu != abierto) { abierto = menu; limpio = false; desde = -1; }
            Boton previo = antes; antes = b; string r = null;
            bool esta = combo != Boton.Nada && (b & combo) == combo; if (b == Boton.Nada) limpio = true; if (!esta) usada = false;
            // La misma combinación abre y cierra; hay que soltarla para volver a usarla.
            if (esta && !usada) { if (desde < 0) desde = ms; else if (ms - desde >= Mantener) { usada = true; desde = -1; return menu ? "cerrar" : "abrir"; } }
            else desde = -1;
            if (!menu || !limpio) return null;
            // Se elige al soltar, para que el juego no reciba la pulsación al volver a él.
            if ((previo & Boton.Aceptar) != 0 && b == Boton.Nada) return "aceptar";
            if ((previo & Boton.Volver) != 0 && b == Boton.Nada) return "volver";
            Boton d = b & (Boton.Arriba | Boton.Abajo), dp = previo & (Boton.Arriba | Boton.Abajo);
            if (b != d) return null;
            if (d == Boton.Arriba || d == Boton.Abajo) { if (d != dp) { mov = ms + Espera; r = d == Boton.Arriba ? "arriba" : "abajo"; } else if (ms >= mov) { mov = ms + Repetir; r = d == Boton.Arriba ? "arriba" : "abajo"; } }
            return r;
        }
    }

    public class Mandos
    {
        [StructLayout(LayoutKind.Sequential)] struct Estado { public uint paquete; public ushort botones; public byte lt, rt; public short lx, ly, rx, ry; }
        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint i, out Estado e);
        readonly long[] proximo = new long[4]; readonly Stopwatch t = Stopwatch.StartNew(); bool sinXInput;
        Boton ds4; long vistoDs4 = -10000;
        // Si el último mando usado es de PlayStation, los botones se nombran como en él.
        public bool EsPlayStation;

        public static Boton DeXbox(ushort b, short ly, byte lt = 0, byte rt = 0)
        {
            var r = (Boton)(b & 0xF3FF); if (ly > 20000) r |= Boton.Arriba; if (ly < -20000) r |= Boton.Abajo; if (lt > 120) r |= Boton.L2; if (rt > 120) r |= Boton.R2; return r;
        }
        // Informe USB del mando de PlayStation 4, que es el que simula Sunshine.
        public static Boton DePlayStation(byte[] d, int o, int n)
        {
            if (n < 8 || d[o] != 1) return Boton.Nada; var r = Boton.Nada; int h = d[o + 5] & 15, b = d[o + 5], c = d[o + 6];
            if (h == 7 || h == 0 || h == 1 || d[o + 2] < 50) r |= Boton.Arriba; if (h >= 3 && h <= 5 || d[o + 2] > 205) r |= Boton.Abajo; if (h >= 5 && h <= 7) r |= Boton.Izquierda; if (h >= 1 && h <= 3) r |= Boton.Derecha;
            if ((b & 0x10) != 0) r |= Boton.X; if ((b & 0x20) != 0) r |= Boton.Aceptar; if ((b & 0x40) != 0) r |= Boton.Volver; if ((b & 0x80) != 0) r |= Boton.Y;
            if ((c & 1) != 0) r |= Boton.L1; if ((c & 2) != 0) r |= Boton.R1; if ((c & 4) != 0) r |= Boton.L2; if ((c & 8) != 0) r |= Boton.R2; if ((c & 0x10) != 0) r |= Boton.Select; if ((c & 0x20) != 0) r |= Boton.Start; if ((c & 0x40) != 0) r |= Boton.L3; if ((c & 0x80) != 0) r |= Boton.R3;
            return r;
        }

        // Todos los mandos juntos: vale cualquiera.
        public Boton Leer()
        {
            var r = Boton.Nada; long ahora = t.ElapsedMilliseconds;
            if (!sinXInput) try
                {
                    // Preguntar por un mando que no está es lento: solo se mira cada 3 segundos.
                    for (uint i = 0; i < 4; i++) { if (ahora < proximo[i]) continue; Estado e; if (XInputGetState(i, out e) == 0) { var x = DeXbox(e.botones, e.ly, e.lt, e.rt); if (x != Boton.Nada) EsPlayStation = false; r |= x; } else proximo[i] = ahora + 3000; }
                }
                catch (Exception x) { sinXInput = true; Log.Escribir("Mandos: " + x.Message); }
            if (ahora - vistoDs4 < 1000) r |= ds4;
            return r;
        }

        // ---- PlayStation: Windows manda sus informes a la ventana que los pide.
        [StructLayout(LayoutKind.Sequential)] struct Peticion { public ushort pagina, uso; public uint op; public IntPtr hwnd; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(Peticion[] p, uint n, uint tam);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint c, byte[] d, ref uint n, uint cab);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfoW(IntPtr h, uint c, byte[] d, ref uint n);
        readonly Dictionary<IntPtr, bool> esPs = new Dictionary<IntPtr, bool>(); byte[] buf = new byte[256];

        public void Escuchar(IntPtr hwnd)
        {
            var p = new[] { new Peticion { pagina = 1, uso = 5, op = 0x100, hwnd = hwnd } };
            if (!RegisterRawInputDevices(p, 1, (uint)Marshal.SizeOf(typeof(Peticion)))) Log.Escribir("Mandos: no se pueden leer los de PlayStation (" + Marshal.GetLastWin32Error() + ")");
        }
        public void Callar() { RegisterRawInputDevices(new[] { new Peticion { pagina = 1, uso = 5, op = 1 } }, 1, (uint)Marshal.SizeOf(typeof(Peticion))); }
        public void Recibir(IntPtr lParam)
        {
            uint cab = (uint)(8 + 2 * IntPtr.Size), n = 0; GetRawInputData(lParam, 0x10000003, null, ref n, cab); if (n == 0) return; if (buf.Length < n) buf = new byte[n];
            if (GetRawInputData(lParam, 0x10000003, buf, ref n, cab) == uint.MaxValue || BitConverter.ToInt32(buf, 0) != 2) return;
            var disp = (IntPtr)BitConverter.ToInt64(buf, 8); bool ps;
            if (!esPs.TryGetValue(disp, out ps))
            {
                var info = new byte[32]; BitConverter.GetBytes(32).CopyTo(info, 0); uint t0 = 32; GetRawInputDeviceInfoW(disp, 0x2000000B, info, ref t0);
                int vid = BitConverter.ToInt32(info, 8), pid = BitConverter.ToInt32(info, 12); esPs[disp] = ps = vid == 0x054C && (pid == 0x05C4 || pid == 0x09CC);
            }
            if (!ps) return; int tam = BitConverter.ToInt32(buf, (int)cab), o = (int)cab + 8; if (o + tam > n) return;
            ds4 = DePlayStation(buf, o, tam); vistoDs4 = t.ElapsedMilliseconds; if (ds4 != Boton.Nada) EsPlayStation = true;
        }
    }
}
