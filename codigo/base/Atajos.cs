// Combinaciones de teclas y de botones que abren el menú: nombres, reglas y grabación.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Pkdor
{
    public static class Teclas
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int v);
        [DllImport("user32.dll")] static extern uint MapVirtualKeyW(uint c, uint t);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetKeyNameTextW(int l, StringBuilder s, int n);
        public const int Mayus = 0x10, Ctrl = 0x11, Alt = 0x12, Win = 0x5B; static readonly int[] Orden = { Ctrl, Alt, Mayus, Win };
        public static readonly int[] PorDefecto = { Ctrl, Alt, Mayus, 0x7A };

        static bool Abajo(int v) { return (GetAsyncKeyState(v) & 0x8000) != 0; }
        static bool Modificador(int v) { return Orden.Contains(v); }
        static int[] Ordenar(IEnumerable<int> t) { return t.Distinct().OrderBy(v => Modificador(v) ? Array.IndexOf(Orden, v) : 10 + v).ToArray(); }

        // Las que están pulsadas ahora. Izquierda y derecha cuentan como la misma; el ratón no cuenta.
        public static int[] Pulsadas()
        {
            var r = new List<int>(); for (int v = 8; v < 0xE5; v++) { if (v >= 0xA0 && v <= 0xA5 || v == 0x5C || !Abajo(v)) continue; r.Add(v); } if (Abajo(0x5C)) r.Add(Win); return Ordenar(r);
        }
        // Justo esa combinación: con otro modificador pulsado sería otra distinta.
        public static bool Estan(int[] t) { return t.Length > 0 && t.All(v => Abajo(v) || v == Win && Abajo(0x5C)) && !Orden.Any(v => !t.Contains(v) && (Abajo(v) || v == Win && Abajo(0x5C))); }

        public static string Nombre(int v)
        {
            switch (v) { case Ctrl: return "Ctrl"; case Alt: return "Alt"; case Mayus: return "Mayús"; case Win: return "Windows"; case 0x13: return "Pausa"; case 0x2C: return "Impr Pant"; case 0x20: return "Espacio"; }
            if (v >= 0x70 && v <= 0x87) return "F" + (v - 0x6F); if (v >= 0x60 && v <= 0x69) return "Núm " + (v - 0x60);
            // Estas comparten código con el teclado numérico: hay que decir que son las otras.
            bool ext = v >= 0x21 && v <= 0x2E || v == 0x6F || v == 0x90; var s = new StringBuilder(64); int n = GetKeyNameTextW((int)(MapVirtualKeyW((uint)v, 0) << 16) | (ext ? 1 << 24 : 0), s, 64);
            return n > 0 ? s.ToString() : "Tecla " + v;
        }
        public static string Nombre(IEnumerable<int> t) { return string.Join(" + ", Ordenar(t).Select(Nombre)); }

        public static string Escribir(int[] t) { return string.Join(",", t); }
        public static int[] Leer(string s) { int v; var t = Ordenar(s.Split(',').Select(x => int.TryParse(x, out v) ? v : 0).Where(x => x > 7 && x < 0xE5)); return Problema(t) == null ? t : null; }

        static bool Especial(int v) { return v >= 0x70 && v <= 0x87 || v >= 0x60 && v <= 0x6F || v >= 0x21 && v <= 0x24 || v == 0x2D || v == 0x13 || v == 0x91; }
        // Por qué no sirve una combinación, o null si sirve.
        public static string Problema(int[] t)
        {
            var otras = t.Where(v => !Modificador(v)).ToArray(); bool c = t.Contains(Ctrl), a = t.Contains(Alt), m = t.Contains(Mayus), w = t.Contains(Win);
            if (t.Length == 0) return "Pulsa una combinación."; if (otras.Length == 0) return "Añade otra tecla, además de Ctrl, Alt o Mayús."; if (t.Length > 5) return "Son demasiadas teclas.";
            bool sola = t.Length == 1 && (t[0] >= 0x7C && t[0] <= 0x87 || t[0] == 0x13 || t[0] == 0x91);
            if (!c && !a && !w && !sola && !(otras.All(Especial) && t.Length > 1)) return "La usarías sin querer al jugar o escribir. Añade Ctrl o Alt.";
            if (otras.Length > 1) return null; int o = otras[0];
            if (w || a && (o == 0x73 || o == 0x09 || o == 0x1B || o == 0x20) || c && o == 0x1B || c && a && o == 0x2E) return "Windows ya usa esa combinación.";
            if (c && a && m && o >= 0x41 && o <= 0x5A) return "Moonlight usa Ctrl + Alt + Mayús con letras.";
            if (c && a && m && (o == 0x78 || o == 0x79)) return "La aplicación ya la usa para " + (o == 0x78 ? "el sonido." : "la emergencia de pantalla.");
            return null;
        }
        // Si es "modificadores + una tecla", Windows puede avisar él mismo y así el juego no la recibe.
        public static bool Registrable(int[] t, out uint mods, out uint tecla)
        {
            mods = 0x4000; tecla = 0; if (t.Count(v => !Modificador(v)) != 1) return false; tecla = (uint)t.First(v => !Modificador(v)); if (t.Contains(Alt)) mods |= 1; if (t.Contains(Ctrl)) mods |= 2; if (t.Contains(Mayus)) mods |= 4; if (t.Contains(Win)) mods |= 8; return true;
        }
    }

    public static class Botones
    {
        public const Boton PorDefecto = Boton.Select | Boton.R3;
        static readonly Boton[] Todos = { Boton.Select, Boton.Start, Boton.L1, Boton.R1, Boton.L2, Boton.R2, Boton.L3, Boton.R3, Boton.Aceptar, Boton.Volver, Boton.X, Boton.Y, Boton.Arriba, Boton.Abajo, Boton.Izquierda, Boton.Derecha };
        static readonly string[] Xbox = { "Vista (View)", "Menú (Menu)", "LB", "RB", "LT", "RT", "stick izquierdo (LS)", "stick derecho (RS)", "A", "B", "X", "Y", "cruceta arriba", "cruceta abajo", "cruceta izquierda", "cruceta derecha" };
        static readonly string[] Play = { "Share", "Options", "L1", "R1", "L2", "R2", "L3", "R3", "✕", "○", "□", "△", "cruceta arriba", "cruceta abajo", "cruceta izquierda", "cruceta derecha" };

        public static string Nombre(Boton b, bool ps) { if (b == Boton.Nada) return "Ninguna"; string t = string.Join(" + ", Todos.Select((x, i) => (b & x) != 0 ? (ps ? Play : Xbox)[i] : null).Where(x => x != null)); return char.ToUpper(t[0]) + t.Substring(1); }
        public static int Cuantos(Boton b) { return Todos.Count(x => (b & x) != 0); }
        public static string Problema(Boton b)
        {
            if (b == Boton.Nada) return "Pulsa una combinación."; if (Cuantos(b) < 2) return "Usa al menos dos botones a la vez: uno solo lo pulsarías jugando."; if (Cuantos(b) > 4) return "Son demasiados botones.";
            if (b == (Boton.Select | Boton.Start | Boton.L1 | Boton.R1)) return "Moonlight usa esa combinación para desconectarse."; return null;
        }
        // Entiende también los nombres que guardaba la primera versión.
        public static Boton Leer(string s)
        {
            int n; if (int.TryParse(s, out n)) return n == 0 || Problema((Boton)n) == null ? (Boton)n : PorDefecto;
            return s == "no" ? Boton.Nada : s == "l3_r3" ? Boton.L3 | Boton.R3 : s == "select_arriba" ? Boton.Select | Boton.Arriba : PorDefecto;
        }
    }

    // Recoge lo que se mantiene pulsado a la vez y termina al soltarlo todo. Pulsar de nuevo empieza otra vez.
    public class Grabador<T>
    {
        readonly Func<T, int> cuantos; public T Mejor; public bool Terminado; bool limpio; readonly T nada;
        public Grabador(T vacio, Func<T, int> contar) { nada = Mejor = vacio; cuantos = contar; }
        public void Paso(T ahora)
        {
            int n = cuantos(ahora); if (!limpio) { limpio = n == 0; return; } // lo que ya estaba pulsado al abrir no cuenta
            if (n == 0) { Terminado = cuantos(Mejor) > 0; return; }
            if (Terminado) { Terminado = false; Mejor = nada; } if (n > cuantos(Mejor)) Mejor = ahora;
        }
    }

    // Mientras se graba una combinación, el proceso de fondo no debe reaccionar a ella.
    public static class Grabando
    {
        const string N = Unica.P + "Grabando";
        public static IDisposable Empezar() { return new System.Threading.Mutex(false, N); }
        public static bool Ahora { get { System.Threading.Mutex m; if (!System.Threading.Mutex.TryOpenExisting(N, out m)) return false; m.Dispose(); return true; } }
    }
}
