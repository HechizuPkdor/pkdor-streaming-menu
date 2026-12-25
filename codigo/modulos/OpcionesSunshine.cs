// Opciones de Sunshine que se pueden cambiar desde la app. Para añadir una, basta con sumar una línea a la lista.
using System.Collections.Generic;
using System.Linq;

namespace Pkdor
{
    public class OpcionSunshine
    {
        public string Clave, Grupo, Nombre, Nota, Defecto; public char Tipo; // l = lista, s = sí o no, n = número, t = texto
        public string[] Valores; public int Min, Max, Factor = 1;
    }

    public static class OpcionesSunshine
    {
        public const string General = "general", Video = "video", Nvidia = "nvidia", Amd = "amd", Intel = "intel", Cpu = "cpu";
        static OpcionSunshine L(string g, string k, string n, string d, string nota, params string[] v) { return new OpcionSunshine { Grupo = g, Clave = k, Nombre = n, Defecto = d, Nota = nota, Tipo = 'l', Valores = v }; }
        static OpcionSunshine S(string g, string k, string n, bool d, string nota) { return new OpcionSunshine { Grupo = g, Clave = k, Nombre = n, Defecto = d ? "enabled" : "disabled", Nota = nota, Tipo = 's' }; }
        static OpcionSunshine N(string g, string k, string n, string d, int min, int max, string nota, int factor = 1) { return new OpcionSunshine { Grupo = g, Clave = k, Nombre = n, Defecto = d, Nota = nota, Tipo = 'n', Min = min, Max = max, Factor = factor }; }

        public static readonly List<OpcionSunshine> Todas = new List<OpcionSunshine>
        {
            new OpcionSunshine { Grupo = General, Clave = "sunshine_name", Nombre = "Nombre de este PC en Moonlight", Defecto = "", Nota = "Vacío: usa el nombre de Windows.", Tipo = 't' },
            L(General, "gamepad", "Mando que verán los juegos", "auto", "", "auto", "Automático", "x360", "Xbox 360", "ds4", "PlayStation 4"),
            L(General, "fec_percentage", "Protección ante cortes de red", "20", "Más protección aguanta mejor los cortes, pero consume más red.", "10", "Baja (10 %)", "20", "Normal (20 %)", "35", "Alta (35 %)", "50", "Muy alta (50 %)"),
            N(General, "max_bitrate", "Límite de tasa de bits (Mbps)", "0", 0, 1000, "0: usa siempre la que elijas en Moonlight.", 1000),
            S(General, "stream_audio", "Enviar el sonido", true, ""),
            L(General, "origin_web_ui_allowed", "Quién puede abrir el panel web", "lan", "", "pc", "Solo este PC", "lan", "Mi red local", "wan", "Cualquiera (inseguro)"),

            L(Video, "encoder", "Codificador", "", "Automático usa el primero que funcione.", "", "Automático", "nvenc", "NVIDIA NVENC", "amdvce", "AMD AMF", "quicksync", "Intel QuickSync", "software", "Procesador (lento)"),
            L(Video, "hevc_mode", "HEVC (H.265)", "0", "", "0", "Automático", "1", "Desactivado", "2", "Solo sin HDR", "3", "Con y sin HDR"),
            L(Video, "av1_mode", "AV1", "0", "", "0", "Automático", "1", "Desactivado", "2", "Solo sin HDR", "3", "Con y sin HDR"),
            L(Video, "capture", "Método de captura", "", "", "", "Automático", "ddx", "Desktop Duplication"),
            N(Video, "minimum_fps_target", "FPS mínimos con la imagen quieta", "0", 0, 1000, "0: la mitad de los FPS de la sesión."),

            L(Nvidia, "nvenc_preset", "Preset de NVENC", "1", "Más alto mejora la imagen con la misma red, a cambio de más latencia.", "1", "P1 (menor latencia)", "2", "P2", "3", "P3", "4", "P4 (equilibrado)", "5", "P5", "6", "P6", "7", "P7 (mejor imagen)"),
            L(Nvidia, "nvenc_twopass", "Doble pasada", "quarter_res", "Reparte mejor la calidad y evita picos de red. Conviene dejarla activada.", "disabled", "Desactivada (más rápida)", "quarter_res", "A un cuarto de resolución", "full_res", "A resolución completa (más lenta)"),
            L(Nvidia, "nvenc_split_encode", "Repartir entre varios codificadores", "driver_decides", "Reduce la latencia a resoluciones altas, solo con HEVC o AV1.", "driver_decides", "Decide el controlador", "enabled", "Siempre", "disabled", "Nunca"),
            N(Nvidia, "nvenc_vbv_increase", "Margen para escenas complejas (%)", "0", 0, 400, "Mejora las escenas con mucho movimiento, pero puede causar cortes si la red va justa."),
            S(Nvidia, "nvenc_spatial_aq", "Cuidar las zonas lisas (Spatial AQ)", false, "Recomendable con tasas de bits bajas, por ejemplo a distancia. Puede restar algo de rendimiento."),
            S(Nvidia, "nvenc_latency_over_power", "Priorizar la latencia sobre el consumo", true, "Desactivarlo aumenta mucho la latencia."),
            S(Nvidia, "nvenc_realtime_hags", "Prioridad máxima en la GPU", true, "Desactívalo solo si la transmisión se congela cuando se llena la memoria de la gráfica."),
            S(Nvidia, "nvenc_opengl_vulkan_on_dxgi", "Capturar bien juegos OpenGL y Vulkan", true, "Cambia un ajuste de NVIDIA mientras Sunshine está abierto."),
            S(Nvidia, "nvenc_h264_cavlc", "CAVLC en H.264", false, "Solo para dispositivos antiguos que decodifican por procesador."),

            L(Amd, "amd_usage", "Perfil de uso", "ultralowlatency", "", "ultralowlatency", "Latencia mínima", "lowlatency", "Latencia baja", "lowlatency_high_quality", "Latencia baja, más calidad", "webcam", "Cámara web (lento)", "transcoding", "Conversión (muy lento)"),
            L(Amd, "amd_quality", "Calidad", "balanced", "", "speed", "Velocidad", "balanced", "Equilibrada", "quality", "Calidad"),
            L(Amd, "amd_rc", "Control de la tasa de bits", "vbr_latency", "", "vbr_latency", "Variable, según latencia", "vbr_peak", "Variable, con pico", "cbr", "Constante", "cqp", "Calidad fija"),
            L(Amd, "amd_coder", "Codificación H.264", "auto", "", "auto", "Automática", "cabac", "CABAC", "cavlc", "CAVLC"),
            S(Amd, "amd_vbaq", "Cuidar las zonas lisas (VBAQ)", true, ""), S(Amd, "amd_preanalysis", "Análisis previo", false, "Mejora la imagen a cambio de latencia."), S(Amd, "amd_enforce_hrd", "Limitar los picos de red (HRD)", false, "Puede causar defectos de imagen en algunas gráficas."),

            L(Intel, "qsv_preset", "Preset de QuickSync", "medium", "", "veryfast", "El más rápido", "faster", "Muy rápido", "fast", "Rápido", "medium", "Medio", "slow", "Lento", "slower", "Muy lento", "veryslow", "Mejor imagen"),
            L(Intel, "qsv_coder", "Codificación H.264", "auto", "", "auto", "Automática", "cabac", "CABAC", "cavlc", "CAVLC"), S(Intel, "qsv_slow_hevc", "Permitir HEVC lento", false, "Solo para gráficas Intel antiguas."),

            L(Cpu, "sw_preset", "Preset", "superfast", "", "ultrafast", "El más rápido", "superfast", "Superrápido", "veryfast", "Muy rápido", "faster", "Rápido", "medium", "Medio", "slow", "Lento"),
            L(Cpu, "sw_tune", "Ajuste para", "zerolatency", "", "zerolatency", "Latencia mínima", "fastdecode", "Decodificación rápida", "film", "Cine", "animation", "Animación", "grain", "Grano", "stillimage", "Imagen fija"),
            N(Cpu, "min_threads", "Hilos mínimos", "2", 1, 64, ""), N(Cpu, "qp", "Compresión (QP)", "28", 1, 51, "Más alto comprime más y se ve peor.")
        };

        static readonly HashSet<string> Si = new HashSet<string> { "enabled", "enable", "true", "on", "yes", "1" };
        public static bool EsSi(string v) { return Si.Contains(v.ToLowerInvariant()); }
        // Valor de Sunshine en la forma que usa la app.
        public static string Leer(OpcionSunshine o, Dictionary<string, string> c)
        {
            string v; if (!c.TryGetValue(o.Clave, out v) || v == "") v = o.Defecto; if (o.Tipo == 's') return Si.Contains(v.ToLowerInvariant()) ? "enabled" : "disabled";
            int n; return o.Tipo == 'n' && int.TryParse(v, out n) ? (o.Factor > 1 && n > 0 ? System.Math.Max(1, n / o.Factor) : n).ToString() : v;
        }
        // Valor para guardar. Null significa "el de fábrica": Sunshine recomienda no escribirlo.
        public static string Escribir(OpcionSunshine o, string v) { if (v == o.Defecto) return null; int n; return o.Factor > 1 && int.TryParse(v, out n) ? (n * o.Factor).ToString() : v; }
        public static string Error(OpcionSunshine o, string v)
        {
            int n; if (o.Tipo == 'n' && (!int.TryParse(v, out n) || n < o.Min || n > o.Max)) return o.Nombre + ": escribe un número entre " + o.Min + " y " + o.Max + ".";
            return o.Tipo == 't' && v.IndexOfAny(new[] { '#', '=', '[', ']', '$' }) >= 0 ? o.Nombre + ": no puede llevar los símbolos # = [ ] $." : null;
        }
        // Grupo de opciones propias del codificador elegido; en automático, el de la gráfica instalada.
        public static string GrupoDe(string codificador)
        {
            if (codificador == "nvenc") return Nvidia; if (codificador == "amdvce") return Amd; if (codificador == "quicksync") return Intel; if (codificador == "software") return Cpu;
            var g = new List<string>();
            try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) foreach (var n in k.GetSubKeyNames().Where(x => x.Length == 4 && x.All(char.IsDigit))) using (var s = k.OpenSubKey(n)) g.Add((s.GetValue("DriverDesc") + "").ToUpperInvariant()); } catch { }
            return g.Any(x => x.Contains("NVIDIA")) ? Nvidia : g.Any(x => x.Contains("AMD") || x.Contains("RADEON")) ? Amd : g.Any(x => x.Contains("INTEL")) ? Intel : Cpu;
        }
    }
}
