// Ajustes de Windows recomendados para transmitir. Antes de cambiar nada se guarda el valor que había, para poder volver a él.
//
// PARA AÑADIR UN AJUSTE: crea una clase que herede de AjusteWindows y súmala a AjustesWindows.Todos.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Pkdor
{
    public abstract class AjusteWindows
    {
        public string Clave, Nombre, Nota;
        public virtual bool Disponible { get { return true; } }
        public abstract bool Aplicado();
        public abstract string Leer();              // valor actual, para poder restaurarlo
        public abstract void Restaurar(string v);
        public abstract void Aplicar();
    }

    class AjusteEnergia : AjusteWindows
    {
        public Guid Grupo; public Guid[] Valores; public bool Salvapantallas;
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr r, out IntPtr g);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr r, ref Guid g);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr r, ref Guid e, ref Guid s, ref Guid v, out uint x);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr r, ref Guid e, ref Guid s, ref Guid v, out uint x);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr r, ref Guid e, ref Guid s, ref Guid v, uint x);
        [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr r, ref Guid e, ref Guid s, ref Guid v, uint x);
        [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr r, IntPtr e, IntPtr s, uint q, uint i, byte[] b, ref uint n);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        public static Guid Plan() { IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) throw new Exception("No se pudo leer el plan de energía."); try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); } }
        public static void PonerPlan(Guid g) { if (PowerSetActiveScheme(IntPtr.Zero, ref g) != 0) throw new Exception("Windows no aceptó el plan de energía."); }
        public static bool HayPlan(Guid g) { var b = new byte[16]; for (uint i = 0; ; i++) { uint n = 16; if (PowerEnumerate(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, b, ref n) != 0) return false; if (new Guid(b) == g) return true; } }

        uint[] Ver(Guid plan)
        {
            return Valores.SelectMany(v0 => { Guid v = v0; uint a, d; if (PowerReadACValueIndex(IntPtr.Zero, ref plan, ref Grupo, ref v, out a) != 0) a = 0; if (PowerReadDCValueIndex(IntPtr.Zero, ref plan, ref Grupo, ref v, out d) != 0) d = 0; return new[] { a, d }; }).ToArray();
        }
        void Poner(Guid plan, uint[] x)
        {
            var ya = Ver(plan); for (int i = 0; i < Valores.Length; i++) { Guid v = Valores[i]; if (ya[2 * i] != x[2 * i] && PowerWriteACValueIndex(IntPtr.Zero, ref plan, ref Grupo, ref v, x[2 * i]) != 0 || ya[2 * i + 1] != x[2 * i + 1] && PowerWriteDCValueIndex(IntPtr.Zero, ref plan, ref Grupo, ref v, x[2 * i + 1]) != 0) throw new Exception("Windows no aceptó el cambio de energía."); }
            if (Plan() == plan) PonerPlan(plan); // así se aplica al momento
        }
        static bool Salva() { int x = 0; Sistema.SystemParametersInfoW(0x10, 0, ref x, 0); return x != 0; }
        static void PonerSalva(bool si) { if (Salva() != si) Sistema.SystemParametersInfoW(0x11, si ? 1u : 0, IntPtr.Zero, 3); }

        // El valor lleva su plan, porque cada plan de energía tiene sus propios tiempos.
        public override string Leer() { var p = Plan(); return p + "|" + string.Join(",", Ver(p)) + "|" + (Salvapantallas && Salva() ? 1 : 0); }
        public override bool Aplicado() { return Ver(Plan()).All(x => x == 0) && !(Salvapantallas && Salva()); }
        public override void Aplicar() { Poner(Plan(), new uint[Valores.Length * 2]); if (Salvapantallas) PonerSalva(false); }
        public override void Restaurar(string v) { var t = v.Split('|'); Poner(new Guid(t[0]), t[1].Split(',').Select(uint.Parse).ToArray()); if (Salvapantallas) PonerSalva(t[2] == "1"); }
    }

    class AjustePlan : AjusteWindows
    {
        static readonly Guid Alto = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), Maximo = new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61");
        public override bool Disponible { get { return Aplicado() || AjusteEnergia.HayPlan(Alto); } }
        public override bool Aplicado() { var p = AjusteEnergia.Plan(); return p == Alto || p == Maximo; }
        public override string Leer() { return AjusteEnergia.Plan().ToString(); }
        public override void Aplicar() { AjusteEnergia.PonerPlan(Alto); }
        public override void Restaurar(string v) { AjusteEnergia.PonerPlan(new Guid(v)); }
    }

    class AjusteRegistro : AjusteWindows
    {
        public string Ruta, Valor; public int Bueno; public bool PorDefecto; // PorDefecto: sin valor, Windows ya se comporta así
        int? Ver() { using (var k = Registry.CurrentUser.OpenSubKey(Ruta)) return k == null ? null : k.GetValue(Valor) as int?; }
        public override bool Aplicado() { var v = Ver(); return v == null ? PorDefecto : v == Bueno; }
        public override string Leer() { return Ver() + ""; }
        public override void Aplicar() { using (var k = Registry.CurrentUser.CreateSubKey(Ruta)) k.SetValue(Valor, Bueno, RegistryValueKind.DWord); }
        public override void Restaurar(string v) { using (var k = Registry.CurrentUser.CreateSubKey(Ruta)) if (v == "") k.DeleteValue(Valor, false); else k.SetValue(Valor, int.Parse(v), RegistryValueKind.DWord); }
    }

    class AjusteRaton : AjusteWindows
    {
        static int[] Ver() { var x = new int[3]; if (!Sistema.SystemParametersInfoW(3, 0, x, 0)) throw new Exception("No se pudo leer el ratón."); return x; }
        static void Poner(int[] x) { if (!Sistema.SystemParametersInfoW(4, 0, x, 3)) throw new Exception("Windows no aceptó el cambio del ratón."); }
        public override bool Aplicado() { return Ver()[2] == 0; }
        public override string Leer() { return string.Join(",", Ver()); }
        public override void Aplicar() { Poner(new int[3]); }
        public override void Restaurar(string v) { Poner(v.Split(',').Select(int.Parse).ToArray()); }
    }

    // Avisos que saltan al pulsar Mayús cinco veces, mantenerla o dejar pulsado Bloq Num.
    class AjusteTeclas : AjusteWindows
    {
        static readonly uint[] Leo = { 0x3A, 0x32, 0x34 }, Pongo = { 0x3B, 0x33, 0x35 }; static readonly int[] Tam = { 8, 24, 8 };
        static int[] Bloque(int i) { var b = new int[Tam[i] / 4]; b[0] = Tam[i]; if (!Sistema.SystemParametersInfoW(Leo[i], (uint)Tam[i], b, 0)) throw new Exception("No se pudieron leer las teclas especiales."); return b; }
        static void Poner(int i, int f) { var b = Bloque(i); if (b[1] == f) return; b[1] = f; if (!Sistema.SystemParametersInfoW(Pongo[i], (uint)Tam[i], b, 3)) throw new Exception("Windows no aceptó el cambio de teclas especiales."); }
        public override bool Aplicado() { return Enumerable.Range(0, 3).All(i => (Bloque(i)[1] & 4) == 0); }
        public override string Leer() { return string.Join(",", Enumerable.Range(0, 3).Select(i => Bloque(i)[1])); }
        public override void Aplicar() { for (int i = 0; i < 3; i++) Poner(i, Bloque(i)[1] & ~4); }
        public override void Restaurar(string v) { var x = v.Split(','); for (int i = 0; i < 3; i++) Poner(i, int.Parse(x[i])); }
    }

    static class Sistema
    {
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SystemParametersInfoW(uint a, uint b, [In, Out] int[] c, uint d);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SystemParametersInfoW(uint a, uint b, ref int c, uint d);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SystemParametersInfoW(uint a, uint b, IntPtr c, uint d);
    }

    // Valores anteriores guardados en un archivo.
    public class CopiaAjustes
    {
        readonly string archivo; public CopiaAjustes(string a) { archivo = a; }
        public Dictionary<string, string> Leer() { try { if (File.Exists(archivo)) return new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(File.ReadAllText(archivo)) ?? new Dictionary<string, string>(); } catch (Exception e) { Log.Escribir("Copia de ajustes ilegible: " + e.Message); } return new Dictionary<string, string>(); }
        public void Guardar(Dictionary<string, string> d) { if (d.Count == 0) { File.Delete(archivo); return; } Directory.CreateDirectory(Path.GetDirectoryName(archivo)); File.WriteAllText(archivo, new JavaScriptSerializer().Serialize(d)); }
        public bool Tiene(string k) { return Leer().ContainsKey(k); }
        public bool Hay { get { return File.Exists(archivo); } }

        // Guarda el valor actual y aplica el recomendado. Lo que ya estaba bien no se toca.
        public void Aplicar(IEnumerable<AjusteWindows> l)
        {
            var d = Leer(); var mal = new List<string>();
            foreach (var a in l) try { if (!a.Disponible || a.Aplicado()) continue; if (!d.ContainsKey(a.Clave)) { d[a.Clave] = a.Leer(); Guardar(d); } a.Aplicar(); Log.Escribir("Windows: " + a.Nombre + ", aplicado (antes " + d[a.Clave] + ")"); } catch (Exception e) { mal.Add(a.Nombre); Log.Escribir("Windows: " + a.Nombre + ": " + e.Message); }
            if (mal.Count > 0) throw new Exception("No se pudo cambiar: " + string.Join(", ", mal) + ".");
        }
        // Al revés que al aplicar: los tiempos de suspensión dependen del plan de energía. Si algo se cambió a mano después, se respeta.
        public void Revertir(IEnumerable<AjusteWindows> l)
        {
            var d = Leer(); var mal = new List<string>();
            foreach (var a in l.Reverse()) { string v; if (!d.TryGetValue(a.Clave, out v)) continue; try { if (a.Aplicado()) { a.Restaurar(v); Log.Escribir("Windows: " + a.Nombre + ", como antes (" + v + ")"); } d.Remove(a.Clave); Guardar(d); } catch (Exception e) { mal.Add(a.Nombre); Log.Escribir("Windows: " + a.Nombre + ": " + e.Message); } }
            if (mal.Count > 0) throw new Exception("No se pudo revertir: " + string.Join(", ", mal) + ".");
        }
    }

    public static class AjustesWindows
    {
        static readonly Guid Dormir = new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), Video = new Guid("7516b95f-f776-4464-8c53-06167f40cc99");
        // El plan de energía va el primero: los tiempos se cambian en el plan que quede activo.
        public static readonly List<AjusteWindows> Todos = new List<AjusteWindows>
        {
            new AjustePlan { Clave = "plan", Nombre = "Plan de energía de alto rendimiento", Nota = "Evita bajones de velocidad del procesador. Gasta algo más de luz." },
            new AjusteEnergia { Clave = "suspension", Nombre = "No suspender ni hibernar el PC", Nota = "Si se suspende, pierdes la conexión y no podrás volver a entrar.", Grupo = Dormir, Valores = new[] { new Guid("29f6c1db-86da-48c5-9fdb-f2b67b1f44da"), new Guid("9d7815a6-7ee4-497e-8888-515a05f02364") } },
            new AjusteEnergia { Clave = "pantalla", Nombre = "No apagar la pantalla por inactividad", Nota = "Incluye el salvapantallas. Puedes seguir apagando el monitor con su botón.", Grupo = Video, Valores = new[] { new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e") }, Salvapantallas = true },
            new AjusteRegistro { Clave = "modo_juego", Nombre = "Modo de juego", Nota = "Windows da prioridad al juego.", Ruta = @"Software\Microsoft\GameBar", Valor = "AutoGameModeEnabled", Bueno = 1, PorDefecto = true },
            new AjusteRegistro { Clave = "grabacion", Nombre = "Sin grabación en segundo plano", Nota = "La grabación continua de Xbox usa el mismo codificador que la transmisión.", Ruta = @"Software\Microsoft\Windows\CurrentVersion\GameDVR", Valor = "HistoricalCaptureEnabled", Bueno = 0, PorDefecto = true },
            new AjusteRaton { Clave = "raton", Nombre = "Ratón sin aceleración", Nota = "El puntero se mueve igual que tu mano. Es la opción \"Mejorar la precisión del puntero\"." },
            new AjusteTeclas { Clave = "teclas", Nombre = "Sin avisos de teclas especiales", Nota = "Evita la ventana que salta al pulsar Mayús cinco veces." }
        };

        public static readonly CopiaAjustes Original = new CopiaAjustes(Path.Combine(Rutas.Datos, "windows-original.json")), DeSesion = new CopiaAjustes(Path.Combine(Rutas.Datos, "windows-sesion.json"));

        static void Exclusivo(Action f)
        {
            using (var m = new Mutex(false, "PkdorStreaming.AjustesWindows")) { bool mio; try { mio = m.WaitOne(20000); } catch (AbandonedMutexException) { mio = true; } if (!mio) throw new Exception("Hay otro cambio en curso."); try { f(); } finally { m.ReleaseMutex(); } }
        }
        public static void Aplicar(params AjusteWindows[] l) { Exclusivo(() => Original.Aplicar(l)); }
        public static void Revertir(params AjusteWindows[] l) { Exclusivo(() => { DeSesion.Revertir(l); Original.Revertir(l); }); }

        public static void AlIniciar() { var a = Ajustes.Leer(); if (a.WindowsAuto) Exclusivo(() => DeSesion.Aplicar(Todos.Where(x => !a.WindowsSin.Contains(x.Clave)))); }
        public static void AlTerminar() { if (DeSesion.Hay) Exclusivo(() => DeSesion.Revertir(Todos)); }
    }
}
