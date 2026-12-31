// Driver del mando (ViGEmBus): Sunshine lo usa para presentar a los juegos el mando que envía Moonlight.
// Sunshine dejó de instalarlo en septiembre de 2026. Aquí se instala sin su actualizador, que llama a un dominio que ya no es del autor.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace Pkdor
{
    public static class DriverMando
    {
        static readonly Guid clase = new Guid("4d36e97d-e325-11ce-bfc1-08002be10318"); // "Dispositivos del sistema"
        public const string HwId = @"Nefarius\ViGEmBus\Gen1", Catalogo = "ViGEmBus.cat", Opcion = "gamepad_driver", Solo = "vigembus", Cualquiera = "all";
        public static readonly string InfIncluido = Path.Combine(Path.GetDirectoryName(Rutas.Exe), "driver", "mando", "ViGEmBus.inf");
        // Cómo se llaman en la lista de programas instalados los paquetes de su autor y el driver de pago de Sunshine.
        public static readonly Regex Paquete = new Regex(@"^(ViGEm Bus Driver|Nefarius Virtual Gamepad Emulation Bus Driver)$", RegexOptions.IgnoreCase);
        public static readonly Regex DePago = new Regex(@"^(libvirtualhid|Virtual HID (Driver|Broker))$", RegexOptions.IgnoreCase);
        static readonly string[] Tareas = { "ViGEmBus_Updater", "ViGEmBusUpdater" };

        public static Driver.Situacion Ver() { uint p; return Ver(out p); }
        static Driver.Situacion Ver(out uint problema) { return Dispositivos.Ver(clase, HwId, out problema); }
        // Windows no termina de ponerlo o de quitarlo hasta que se reinicie el PC.
        public static bool FaltaReiniciar() { uint p; Ver(out p); return p == 14 || p == 21; }
        public static Version EnUso() { return VersionDriver.EnUso(clase, HwId); }

        // ---- Instalar y quitar. Los dos devuelven true si hay que reiniciar el PC para terminar.
        public static bool Instalar()
        {
            return Operaciones.Exclusivo(() =>
            {
                if (Ver() != Driver.Situacion.NoInstalado) return false;
                if (!File.Exists(InfIncluido)) throw new Exception("Falta la carpeta \"driver\" junto al programa. Descomprime el .zip completo y vuelve a intentarlo.");
                Log.Escribir("Instalando el driver del mando");
                if (!Dispositivos.Agregar(InfIncluido)) throw new Exception("Windows no aceptó el driver: " + new System.ComponentModel.Win32Exception().Message);
                bool r = Dispositivos.Crear(clase, "System", HwId);
                for (int i = 0; i < 50 && !r && Ver() != Driver.Situacion.Activo; i++) Thread.Sleep(200);
                uint p; var s = Ver(out p); Log.Escribir("Driver del mando: " + s + (p == 0 ? "" : ", problema " + p));
                if (!r && s != Driver.Situacion.Activo) throw new Exception("Windows instaló el driver del mando, pero no arrancó" + (p == 0 ? "." : " (código " + p + ").") + " Quítalo, reinicia el PC y vuelve a instalarlo.");
                return r;
            });
        }

        public static bool Quitar()
        {
            NoTransmitiendo();
            return Operaciones.Exclusivo(() =>
            {
                Log.Escribir("Quitando el driver del mando"); bool r = false, hay = true;
                // Si lo puso el instalador de su autor, primero se desinstala por su vía: así no queda en la lista de programas.
                foreach (var g in Instalados(Paquete)) r |= Desinstalar(g);
                for (int i = 0; i < 8 && hay && !r; i++) r |= Dispositivos.Quitar(clase, HwId, out hay);
                if (!r) Dispositivos.Olvidar(Catalogo);
                QuitarActualizador(); r |= FaltaReiniciar();
                if (!r && Ver() != Driver.Situacion.NoInstalado) throw new Exception("Windows no quitó el driver del mando. Reinicia el PC y vuelve a intentarlo.");
                return r;
            });
        }

        // Quitarlo a mitad de una partida dejaría sin mando a quien juega, y Windows no podría soltarlo.
        static void NoTransmitiendo() { if (Sesion.Viva || Sonido.Transmitiendo()) throw new Exception("Hay una transmisión en curso. Termínala y vuelve a intentarlo desde este PC."); }

        // ---- Driver de pago de Sunshine
        public static bool HayDePago() { return Instalados(DePago).Count > 0; }
        public static bool QuitarDePago() { NoTransmitiendo(); return Operaciones.Exclusivo(() => { bool r = false; foreach (var g in Instalados(DePago)) r |= Desinstalar(g); return r; }); }

        // ---- Programas instalados con Windows Installer
        public static List<string> Instalados(Regex nombre)
        {
            var l = new List<string>();
            foreach (var vista in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, vista)) using (var c = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                    if (c != null) foreach (var n in c.GetSubKeyNames()) { Guid g; if (Guid.TryParseExact(n, "B", out g)) using (var k = c.OpenSubKey(n)) if (k != null && nombre.IsMatch((k.GetValue("DisplayName") + "").Trim()) && !l.Contains(n)) l.Add(n); }
            return l;
        }
        static bool Desinstalar(string producto)
        {
            Log.Escribir("Desinstalando " + producto);
            // Sin el gestor de reinicios: podría cerrar Sunshine por su cuenta.
            string msi = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "msiexec.exe");
            using (var p = Process.Start(new ProcessStartInfo(msi, "/x " + producto + " /qn /norestart MSIRESTARTMANAGERCONTROL=Disable") { UseShellExecute = false, CreateNoWindow = true }))
            {
                if (!p.WaitForExit(180000)) throw new Exception("El desinstalador no ha terminado. Espera un minuto y vuelve a mirar esta página.");
                Log.Escribir("Desinstalador: resultado " + p.ExitCode);
                if (p.ExitCode == 1618) throw new Exception("Windows está instalando otro programa. Espera a que termine y vuelve a intentarlo.");
                if (p.ExitCode != 0 && p.ExitCode != 3010 && p.ExitCode != 1641 && p.ExitCode != 1605) throw new Exception("El desinstalador falló (código " + p.ExitCode + "). Quítalo desde Configuración de Windows, en Aplicaciones.");
                return p.ExitCode == 3010 || p.ExitCode == 1641;
            }
        }

        // ---- Tarea diaria que dejó el instalador original
        static T ConTareas<T>(Func<dynamic, T> f)
        {
            dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            try { s.Connect(); return f(s.GetFolder("\\")); } finally { Marshal.FinalReleaseComObject(s); }
        }
        static bool Existe(dynamic raiz, string n) { try { return raiz.GetTask(n) != null; } catch (FileNotFoundException) { return false; } }
        public static bool HayActualizador() { return ConTareas(r => { foreach (var n in Tareas) if (Existe(r, n)) return true; return false; }); }
        public static void QuitarActualizador()
        {
            ConTareas(r => { foreach (var n in Tareas) if (Existe(r, n)) { r.DeleteTask(n, 0); Log.Escribir("Tarea quitada: " + n); } return 0; });
        }
    }
}
