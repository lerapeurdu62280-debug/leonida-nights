// Leonida Nights : mesures pendant la partie (LARP) et analyse du journal, pour que les rapports de FPS bas disent
// OÙ est le frein (08/12/2026, d'après le rapport d'un joueur RTX 3050 qui listait ce qu'il n'avait pas pu mesurer).
//  - TelemetryStart/Stop : toutes les 5 s, pendant la partie, charge du processeur (total, cœur le plus chargé, fil le plus
//    chargé du jeu), mémoire vive, disque, et sur NVIDIA : charge, fréquences, température, puissance, limitations de la carte.
//    Écrit logs\mesures\mesures-<partie>.csv et machine-<partie>.txt (matériel relevé AU LANCEMENT, pas après).
//  - LarpAnalyse : lit tout le journal de la partie (pas un extrait) : FPS, appels de dessin, occupation de la carte,
//    mémoire de la carte, budget de streaming, pipelines, saccades, avertissements, et des indices en clair.
//  - ReportBundle : ces trois textes, que les rapports (AutoReport, Reports) joignent.
// Compilateur C# 5 (csc de Windows) : pas d'interpolation de chaînes, pas de ?.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        Thread samplerThread; volatile bool samplerStop;

        string MesuresDir { get { return Path.Combine(LarpLogs, "mesures"); } }

        // ------------------------------------------------------------------ mesures pendant la partie
        const string CsvHeader = "t_s,cpu_pct,coeur_max_pct,coeurs_90,jeu_coeurs,jeu_fil_max_pct,ram_pct,jeu_ram_mo,disque_pct,disque_lecture_ms,gpu_pct,gpu_mem_mo,gpu_mhz,gpu_mem_mhz,gpu_temp_c,gpu_watt,gpu_limites";

        void TelemetryStart(string stamp)
        {
            try
            {
                Directory.CreateDirectory(MesuresDir);
                File.WriteAllText(Path.Combine(MesuresDir, "machine-" + stamp + ".txt"), Scrub(MachineSnapshot()), new UTF8Encoding(false));
            }
            catch (Exception e) { Log("Mesures : machine non relevée : " + e.Message); }
            samplerStop = false;
            samplerThread = new Thread(() => { try { SamplerLoop(Path.Combine(MesuresDir, "mesures-" + stamp + ".csv")); } catch (Exception e) { Log("Mesures arrêtées : " + e.Message); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            samplerThread.Start();
        }

        void TelemetryStop() { samplerStop = true; try { if (samplerThread != null) samplerThread.Join(6000); } catch (Exception) { } samplerThread = null; }

        // Une ligne tous les 5 s. Chaque mesure est dans son propre try : une qui manque laisse une case vide, pas un arrêt.
        void SamplerLoop(string csv)
        {
            var cores = new List<PerformanceCounter>();
            PerformanceCounter disk = null, diskRead = null;
            try { foreach (var n in new PerformanceCounterCategory("Processor").GetInstanceNames()) if (n != "_Total") cores.Add(new PerformanceCounter("Processor", "% Processor Time", n)); } catch (Exception) { }
            try { disk = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total"); diskRead = new PerformanceCounter("PhysicalDisk", "Avg. Disk sec/Read", "_Total"); } catch (Exception) { }
            string smi = NvidiaSmiPath(); string smiFields = "utilization.gpu,memory.used,clocks.sm,clocks.mem,temperature.gpu,power.draw,clocks_throttle_reasons.active";
            var info = new Microsoft.VisualBasic.Devices.ComputerInfo();
            int logical = Environment.ProcessorCount;
            var lastCpu = new Dictionary<int, TimeSpan>(); var lastThread = new Dictionary<string, TimeSpan>();
            var started = DateTime.UtcNow; var last = started;
            using (var w = new StreamWriter(new FileStream(csv, FileMode.Create, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false)))
            {
                w.WriteLine(CsvHeader); w.Flush();
                bool first = true;
                while (!samplerStop)
                {
                    for (int i = 0; i < 50 && !samplerStop; i++) Thread.Sleep(100);
                    if (samplerStop) break;
                    var now = DateTime.UtcNow; double dt = Math.Max(0.5, (now - last).TotalSeconds); last = now;
                    string cpu = "", maxCore = "", over90 = "", gameCores = "", gameThread = "", ram = "", gameRam = "", dsk = "", dskRead = "";
                    try
                    {
                        var v = cores.Select(c => (double)c.NextValue()).ToList();
                        if (v.Count > 0) { maxCore = F(v.Max()); over90 = v.Count(x => x >= 90).ToString(Inv); cpu = F(v.Average()); }
                    } catch (Exception) { }
                    try { double t = (double)info.TotalPhysicalMemory, a = (double)info.AvailablePhysicalMemory; ram = F(100.0 * (t - a) / t); } catch (Exception) { }
                    try
                    {
                        double sec = 0, mb = 0, maxThread = 0;
                        foreach (var name in new[] { LarpProc, "game_scarlett_master" })
                            foreach (var p in Process.GetProcessesByName(name))
                                try
                                {
                                    using (p)
                                    {
                                        TimeSpan prev, tot = p.TotalProcessorTime;
                                        if (lastCpu.TryGetValue(p.Id, out prev)) sec += (tot - prev).TotalSeconds;
                                        lastCpu[p.Id] = tot; mb += p.WorkingSet64 / 1048576.0;
                                        foreach (ProcessThread th in p.Threads)
                                            try
                                            {
                                                string key = p.Id + ":" + th.Id; TimeSpan tp, tt = th.TotalProcessorTime;
                                                if (lastThread.TryGetValue(key, out tp)) maxThread = Math.Max(maxThread, (tt - tp).TotalSeconds / dt * 100);
                                                lastThread[key] = tt;
                                            } catch (Exception) { }
                                    }
                                } catch (Exception) { }
                        if (!first) { gameCores = (sec / dt).ToString("0.00", Inv); gameThread = F(maxThread); }
                        gameRam = F(mb);
                    } catch (Exception) { }
                    try { if (disk != null) { dsk = F(Math.Min(100f, disk.NextValue())); dskRead = F(diskRead.NextValue() * 1000.0); } } catch (Exception) { }
                    string[] g = new string[7] { "", "", "", "", "", "", "" };
                    if (smi != null)
                    {
                        var o = RunCapture2(smi, "--query-gpu=" + smiFields + " --format=csv,noheader,nounits", 4000);
                        if (o != null) { var parts = o.Trim().Split(','); for (int i = 0; i < 7 && i < parts.Length; i++) { var x = parts[i].Trim(); g[i] = x.StartsWith("[") ? "" : x; } }
                        else if (smiFields.Contains("clocks_throttle_reasons")) smiFields = smiFields.Replace("clocks_throttle_reasons.active", "clocks_event_reasons.active"); // nom des pilotes récents
                        else smi = null;
                    }
                    if (!first) { w.WriteLine(string.Join(",", new[] { ((int)(now - started).TotalSeconds).ToString(Inv), cpu, maxCore, over90, gameCores, gameThread, ram, gameRam, dsk, dskRead, g[0], g[1], g[2], g[3], g[4], g[5], g[6] })); w.Flush(); }
                    first = false; // le premier relevé des compteurs est toujours à zéro
                }
            }
            foreach (var c in cores) c.Dispose();
            if (disk != null) { disk.Dispose(); diskRead.Dispose(); }
        }

        static string F(double v) { return v.ToString("0.0", Inv); }

        static string NvidiaSmiPath()
        {
            foreach (var p in new[] { Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"), @"C:\Program Files\NVIDIA Corporation\NVSMI\nvidia-smi.exe" }) if (File.Exists(p)) return p;
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')) try { var p = Path.Combine(d.Trim(), "nvidia-smi.exe"); if (File.Exists(p)) return p; } catch (Exception) { }
            return null;
        }

        // La sortie d'un petit programme, ou null s'il échoue ou dépasse le délai.
        static string RunCapture2(string exe, string args, int ms)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi))
                {
                    var err = p.StandardError.ReadToEndAsync();
                    var task = p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(ms)) { try { p.Kill(); } catch (Exception) { } return null; }
                    return p.ExitCode == 0 ? task.Result : null;
                }
            }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------ le matériel et l'état du PC au lancement
        string MachineSnapshot()
        {
            var sb = new StringBuilder();
            Action<string> add = s => sb.AppendLine(s);
            Func<string, string, string> wmi = (cls, prop) => { try { using (var s = new ManagementObjectSearcher("SELECT " + prop + " FROM " + cls)) foreach (ManagementObject o in s.Get()) return Convert.ToString(o[prop]); } catch (Exception) { } return "?"; };
            add("== Machine au lancement de la partie ==");
            add("Lanceur : v" + Updater.Version + " (" + Path.GetFileName(Application.ExecutablePath) + ")   moteur : " + EngineName + "   console : " + LarpGet("console"));
            try { var fv = FileVersionInfo.GetVersionInfo(LarpExe); add("larp.exe : " + fv.FileVersion + "   (" + new FileInfo(LarpExe).Length + " octets)"); } catch (Exception) { }
            add("Windows : " + wmi("Win32_OperatingSystem", "Caption") + " " + wmi("Win32_OperatingSystem", "BuildNumber") + "   démarré depuis : " + TimeSpan.FromMilliseconds(Environment.TickCount & int.MaxValue).ToString(@"d\.hh\:mm"));
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed,CurrentClockSpeed FROM Win32_Processor"))
                    foreach (ManagementObject o in s.Get()) add("Processeur : " + o["Name"] + "   " + o["NumberOfCores"] + " cœurs / " + o["NumberOfLogicalProcessors"] + " fils   max " + o["MaxClockSpeed"] + " MHz, actuel " + o["CurrentClockSpeed"] + " MHz");
            } catch (Exception) { }
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Capacity,Speed,ConfiguredClockSpeed,Manufacturer,PartNumber FROM Win32_PhysicalMemory"))
                    foreach (ManagementObject o in s.Get()) add(string.Format("Barrette RAM : {0} Go, annoncée {1} MT/s, réglée {2} MT/s, {3} {4}", Convert.ToInt64(o["Capacity"]) / 1073741824, o["Speed"], o["ConfiguredClockSpeed"], Convert.ToString(o["Manufacturer"]).Trim(), Convert.ToString(o["PartNumber"]).Trim()));
            } catch (Exception) { }
            try { var ci = new Microsoft.VisualBasic.Devices.ComputerInfo(); add(string.Format("Mémoire vive : {0:0.0} Go au total, {1:0.0} Go libres au lancement", ci.TotalPhysicalMemory / 1073741824.0, ci.AvailablePhysicalMemory / 1073741824.0)); } catch (Exception) { }
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name,DriverVersion,CurrentRefreshRate,CurrentHorizontalResolution,CurrentVerticalResolution FROM Win32_VideoController"))
                    foreach (ManagementObject o in s.Get()) add("Carte : " + o["Name"] + "   pilote " + o["DriverVersion"] + "   écran " + o["CurrentHorizontalResolution"] + "x" + o["CurrentVerticalResolution"] + " à " + o["CurrentRefreshRate"] + " Hz");
            } catch (Exception) { }
            var smi = NvidiaSmiPath();
            if (smi != null)
            {
                var q = RunCapture2(smi, "--query-gpu=name,driver_version,pcie.link.gen.current,pcie.link.gen.max,pcie.link.width.current,clocks.max.sm,clocks.max.mem,power.limit,memory.total,pstate --format=csv,noheader", 6000);
                if (q != null) add("nvidia-smi : " + q.Trim() + "   (nom, pilote, PCIe actuel, PCIe max, voies, MHz max cœur, MHz max mémoire, limite de puissance, mémoire, état)");
                var m = RunCapture2(smi, "-q -d MEMORY", 6000);
                if (m != null) { var mm = Regex.Match(m, @"BAR1 Memory Usage\s*Total\s*:\s*(\d+)\s*MiB"); if (mm.Success) add("ReBAR (BAR1) : " + mm.Groups[1].Value + " Mio " + (int.Parse(mm.Groups[1].Value) >= 8000 ? "(actif)" : "(petit : ReBAR probablement inactif)")); }
            }
            else add("nvidia-smi : introuvable (pas de relevé de la carte pendant la partie)");
            // Disques : le jeu, le moteur et ses caches.
            foreach (var pair in new[] { new[] { "Jeu", gameBox != null ? gameBox.Text.Trim() : "" }, new[] { "Moteur LARP", LarpDir }, new[] { "Caches LARP", Path.Combine(LarpDir, "cache") } })
                add(pair[0] + " : " + DiskLine(pair[1]));
            try { using (var p = Process.Start(new ProcessStartInfo("powercfg", "/getactivescheme") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { add("Alimentation : " + p.StandardOutput.ReadToEnd().Trim()); p.WaitForExit(2000); } } catch (Exception) { }
            Func<string, string, string> reg = (k, v) => { try { return Convert.ToString(Microsoft.Win32.Registry.GetValue(k, v, "absent")); } catch (Exception) { return "?"; } };
            add("Planification GPU matérielle (HAGS, 2 = active) : " + reg(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode")
                + "   Mode Jeu : " + reg(@"HKEY_CURRENT_USER\Software\Microsoft\GameBar", "AutoGameModeEnabled")
                + "   Capture Xbox : " + reg(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled"));
            try { var sc = Screen.PrimaryScreen; add("Écran principal : " + sc.Bounds.Width + "x" + sc.Bounds.Height + "   écrans : " + Screen.AllScreens.Length); } catch (Exception) { }
            // DLL à côté du moteur : « SDL3.dll not loaded » = manettes non vues.
            foreach (var dll in new[] { "SDL3.dll", "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" })
            { var p = Path.Combine(LarpDir, "bin", dll); add("bin\\" + dll + " : " + (File.Exists(p) ? new FileInfo(p).Length + " octets" : "ABSENT")); }
            // Programmes qui rivalisent avec le jeu ou se superposent à lui (noms de processus seulement, aucun titre de fenêtre).
            try
            {
                var all = Process.GetProcesses();
                var known = new[] { "MSIAfterburner", "RTSS", "RTSSHooksLoader", "Discord", "GameBar", "GameBarFTServer", "obs64", "Overwolf", "OverwolfBrowser", "Steam", "steamwebhelper", "EpicGamesLauncher", "NVIDIA Overlay", "NVIDIA app", "nvcontainer", "RadeonSoftware", "iCUE", "SignalRgb", "wallpaper32", "wallpaper64", "Razer Synapse 3", "LogiOverlay", "HWiNFO64", "OneDrive", "MsMpEng", "SearchIndexer", "chrome", "msedge", "firefox" };
                var found = all.Where(p => known.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase)).GroupBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase).Select(g => g.Key + (g.Count() > 1 ? " x" + g.Count() : "")).OrderBy(x => x).ToArray();
                add("Programmes connus en cours : " + (found.Length == 0 ? "aucun" : string.Join(", ", found)));
                add("Processus au total : " + all.Length + " (seuls les programmes de la liste ci-dessus sont nommés : jamais les autres)");
                foreach (var p in all) p.Dispose();
            } catch (Exception) { }
            add("");
            add("== Réglages du lanceur (launcher.ini) ==");
            try { foreach (var l in File.ReadAllLines(settingsFile)) if (l.Trim().Length > 0) add(NoPath(l)); } catch (Exception) { }
            add("");
            add("== options.ini (lancement du moteur) ==");
            try { foreach (var l in File.ReadAllLines(Path.Combine(LarpDir, "options.ini"))) if (l.Trim().Length > 0) add(NoPath(l)); } catch (Exception) { add("(absent)"); }
            add("");
            add("== settings.ini du jeu (lignes réglées) ==");
            try { foreach (var l in File.ReadAllLines(LarpSettings).Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith(";") && !x.StartsWith("#")).Take(150)) add(NoPath(l)); } catch (Exception) { add("(absent)"); }
            return sb.ToString();
        }

        // Une valeur qui est un chemin de dossier n'est pas envoyée : un nom de personne peut s'y trouver hors de C:\Users, et les rapports sont publics.
        static string NoPath(string line)
        {
            int eq = line.IndexOf('=');
            return eq > 0 && Regex.IsMatch(line.Substring(eq + 1), @"[A-Za-z]:[\\/]|^\s*\\\\") ? line.Substring(0, eq + 1) + " <chemin non envoyé>" : line;
        }

        // Type du disque (SSD NVMe, SSD SATA, disque dur), place libre, pour le dossier donné.
        static string DiskLine(string folder)
        {
            try
            {
                if (string.IsNullOrEmpty(folder)) return "non choisi";
                var root = Path.GetPathRoot(Path.GetFullPath(folder)); var di = new DriveInfo(root);
                string kind = "";
                try
                {
                    int num = -1; char letter = char.ToUpperInvariant(root[0]);
                    var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage"); scope.Connect();
                    using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DriveLetter,DiskNumber FROM MSFT_Partition")))
                        foreach (ManagementObject o in s.Get()) { var d = o["DriveLetter"]; if (d != null && Convert.ToChar(d) == letter) { num = Convert.ToInt32(o["DiskNumber"]); break; } }
                    using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId,FriendlyName,MediaType,BusType FROM MSFT_PhysicalDisk")))
                        foreach (ManagementObject o in s.Get())
                            if (Convert.ToString(o["DeviceId"]) == num.ToString())
                            {
                                int bus = Convert.ToInt32(o["BusType"]), media = Convert.ToInt32(o["MediaType"]);
                                kind = "   " + o["FriendlyName"] + " (" + (bus == 17 ? "NVMe" : bus == 11 ? "SATA" : bus == 7 ? "USB" : "bus " + bus) + ", " + (media == 4 ? "SSD" : media == 3 ? "disque dur" : "type " + media) + ")";
                            }
                }
                catch (Exception) { }
                return root + string.Format("   {0:0.0} Go libres sur {1:0} Go", di.AvailableFreeSpace / 1073741824.0, di.TotalSize / 1073741824.0) + kind;
            }
            catch (Exception e) { return "illisible (" + e.Message + ")"; }
        }

        // ------------------------------------------------------------------ résumé des mesures
        static string MesuresSummary(string csv)
        {
            if (!File.Exists(csv)) return "== Mesures pendant la partie ==\r\n(pas de fichier de mesures pour cette partie : lancée avec une version du lanceur sans mesures)\r\n";
            string[] lines;
            // ReadShared : le relevé écrit encore le fichier quand le rapport part (« en cours d'utilisation » sur le rapport #28).
            try { lines = ReadShared(csv).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray(); } catch (Exception e) { return "== Mesures pendant la partie ==\r\n(illisible : " + e.Message + ")\r\n"; }
            if (lines.Length < 3) return "== Mesures pendant la partie ==\r\n(moins de 2 relevés)\r\n";
            var head = lines[0].Split(',');
            var rows = lines.Skip(1).Select(l => l.Split(',')).Where(r => r.Length == head.Length).ToList();
            var sb = new StringBuilder();
            sb.AppendLine("== Mesures pendant la partie (un relevé toutes les 5 s, " + rows.Count + " relevés) ==");
            sb.AppendLine(string.Format("{0,-22}{1,9}{2,9}{3,9}", "mesure", "moyenne", "95 %", "maximum"));
            Func<string, List<double>> col = name =>
            {
                int i = Array.IndexOf(head, name); var v = new List<double>();
                if (i >= 0) foreach (var r in rows) { double x; if (double.TryParse(r[i], NumberStyles.Float, Inv, out x)) v.Add(x); }
                return v;
            };
            var labels = new[] { new[] { "cpu_pct", "Processeur total %" }, new[] { "coeur_max_pct", "Cœur le + chargé %" }, new[] { "coeurs_90", "Cœurs à plus de 90 %" }, new[] { "jeu_coeurs", "Jeu (cœurs utilisés)" }, new[] { "jeu_fil_max_pct", "Fil le + chargé du jeu %" },
                new[] { "ram_pct", "Mémoire vive PC %" }, new[] { "jeu_ram_mo", "Mémoire du jeu (Mo)" }, new[] { "disque_pct", "Disque occupé %" }, new[] { "disque_lecture_ms", "Lecture disque (ms)" },
                new[] { "gpu_pct", "Carte occupée %" }, new[] { "gpu_mem_mo", "Mémoire carte (Mo)" }, new[] { "gpu_mhz", "Carte cœur (MHz)" }, new[] { "gpu_mem_mhz", "Carte mémoire (MHz)" }, new[] { "gpu_temp_c", "Carte température (°C)" }, new[] { "gpu_watt", "Carte puissance (W)" } };
            foreach (var l in labels)
            {
                var v = col(l[0]); if (v.Count == 0) continue;
                sb.AppendLine(string.Format(Inv, "{0,-22}{1,9:0.0}{2,9:0.0}{3,9:0.0}", l[1], v.Average(), Percentile(v, 95), v.Max()));
            }
            Func<string, double, double> share = (name, min) => { var v = col(name); return v.Count == 0 ? -1 : 100.0 * v.Count(x => x >= min) / v.Count; };
            sb.AppendLine("");
            double s1 = share("coeur_max_pct", 90), s2 = share("jeu_fil_max_pct", 90), s3 = share("gpu_pct", 95), s4 = share("ram_pct", 90), s5 = share("disque_pct", 90);
            if (s1 >= 0) sb.AppendLine(string.Format(Inv, "Un cœur à plus de 90 % : {0:0} % du temps.", s1));
            if (s2 >= 0) sb.AppendLine(string.Format(Inv, "Le fil le plus chargé du jeu à plus de 90 % d'un cœur : {0:0} % du temps (un seul fil qui plafonne = frein côté processeur).", s2));
            if (s3 >= 0) sb.AppendLine(string.Format(Inv, "Carte à 95 % ou plus : {0:0} % du temps.", s3));
            if (s4 >= 0) sb.AppendLine(string.Format(Inv, "Mémoire vive du PC à plus de 90 % : {0:0} % du temps.", s4));
            if (s5 >= 0) sb.AppendLine(string.Format(Inv, "Disque à plus de 90 % d'occupation : {0:0} % du temps.", s5));
            int ti = Array.IndexOf(head, "gpu_limites");
            if (ti >= 0)
            {
                // Bits de nvidia-smi : 0x4 plafond de puissance, 0x8 ralentissement matériel, 0x20 chaleur logicielle, 0x40 chaleur matérielle, 0x80 frein de puissance.
                int power = 0, thermal = 0, n = 0;
                foreach (var r in rows)
                {
                    var t = r[ti].Trim(); if (t.Length == 0) continue; n++;
                    ulong b; if (!ulong.TryParse(t.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? t.Substring(2) : t, NumberStyles.HexNumber, Inv, out b)) continue;
                    if ((b & 0x84) != 0) power++; if ((b & 0x68) != 0) thermal++;
                }
                if (n > 0) sb.AppendLine(string.Format(Inv, "Carte bridée par la puissance : {0:0} % des relevés ; par la chaleur ou un ralentissement matériel : {1:0} %.", 100.0 * power / n, 100.0 * thermal / n));
            }
            return sb.ToString();
        }

        static double Percentile(List<double> v, double p)
        {
            if (v.Count == 0) return 0;
            var s = v.OrderBy(x => x).ToList();
            return s[Math.Min(s.Count - 1, (int)Math.Floor(p / 100.0 * s.Count))];
        }

        // ------------------------------------------------------------------ analyse du journal de la partie
        class Reading { public int Sec; public double Fps, Ms, Prep, Gpu; public int Draws, Busy = -1; }

        static string LarpAnalysis(string logText, string logName)
        {
            var text = Ansi.Replace(logText ?? "", "");
            var sb = new StringBuilder();
            sb.AppendLine("== Analyse du journal " + logName + " ==");
            var readings = new List<Reading>();
            var fpsRe = new Regex(@"([\d.]+) fps, ([\d.]+) ms/frame \(([\d.]+) ms preparing.*?; ([\d.]+) ms on the GPU.*?\), (\d+) draws/frame(?:.*?(\d+) without a host pipeline \((\d+) being made\))?(?:.*?the card about (\d+)% busy)?");
            var memRe = new Regex(@"the card's own in use (\d+) MB of a budget of (\d+) MB, the PC's shared with the card in use (\d+) MB of (\d+) MB");
            var streamRe = new Regex(@"streamed memory: (\d+) refusals .*?in the last (\d+) s \(in use ([\d.]+) MB of a ([\d.]+) MB budget");
                        var framesRe = new Regex(@"frame times over ([\d.]+) s, (\d+) frames: median ([\d.]+) ms, 95th percentile ([\d.]+)[^;\n]*;\s*(\d+) over 100 ms");
            var memVals = new List<double[]>(); var refusals = new List<double>(); var streamUse = new List<double[]>();
            int makingMax = 0, pipeAbandoned = 0, slowFrames = 0, allFrames = 0, errors = 0, lost = 0;
            var errLines = new List<string>(); var warns = new Dictionary<string, int>(); var keep = new List<string>(); string startLine = null, firstTime = null, lastTime = null;
            int day = 0, prevSec = -1;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r'); if (line.Length == 0) continue;
                var tm = Regex.Match(line, @"^(?:\d{4}-\d\d-\d\dT)?(\d\d):(\d\d):(\d\d)");
                int sec = -1;
                if (tm.Success) { sec = int.Parse(tm.Groups[1].Value) * 3600 + int.Parse(tm.Groups[2].Value) * 60 + int.Parse(tm.Groups[3].Value); if (prevSec > sec + 43200) day++; prevSec = sec; sec += day * 86400; if (firstTime == null) firstTime = tm.Value; lastTime = tm.Value; }
                var m = fpsRe.Match(line);
                if (m.Success)
                {
                    var r = new Reading { Sec = sec, Fps = double.Parse(m.Groups[1].Value, Inv), Ms = double.Parse(m.Groups[2].Value, Inv), Prep = double.Parse(m.Groups[3].Value, Inv), Gpu = double.Parse(m.Groups[4].Value, Inv), Draws = int.Parse(m.Groups[5].Value) };
                    if (m.Groups[8].Success) r.Busy = int.Parse(m.Groups[8].Value);
                    readings.Add(r);
                    if (m.Groups[6].Success) { pipeAbandoned += int.Parse(m.Groups[6].Value); makingMax = Math.Max(makingMax, int.Parse(m.Groups[7].Value)); }
                    continue;
                }
                var mm = memRe.Match(line); if (mm.Success) { memVals.Add(new[] { double.Parse(mm.Groups[1].Value, Inv), double.Parse(mm.Groups[2].Value, Inv), double.Parse(mm.Groups[3].Value, Inv) }); continue; }
                var sm = streamRe.Match(line); if (sm.Success) { double secs = Math.Max(1, double.Parse(sm.Groups[2].Value, Inv)); refusals.Add(double.Parse(sm.Groups[1].Value, Inv) * 60.0 / secs); streamUse.Add(new[] { double.Parse(sm.Groups[3].Value, Inv), double.Parse(sm.Groups[4].Value, Inv) }); continue; }
                var fm = framesRe.Match(line); if (fm.Success) { allFrames += int.Parse(fm.Groups[2].Value); slowFrames += int.Parse(fm.Groups[5].Value); continue; }
                                if (Regex.IsMatch(line, @"\sERROR\s")) { errors++; if (errLines.Count < 8 && !errLines.Contains(WarnKey(line))) { errLines.Add(WarnKey(line)); keep.Add(line.Length > 260 ? line.Substring(0, 260) : line); } }
                // « device-removed » avec trait d'union = messages d'information du moteur (diagnostic DRED), pas une perte de carte.
                if (Regex.IsMatch(line, @"(?i)device[ _]?removed|device.?lost|0x887A0005|0x887A0006")) { lost++; if (lost <= 3) keep.Add(line.Length > 260 ? line.Substring(0, 260) : line); continue; }
                if (Regex.IsMatch(line, @"\sWARN\s"))
                {
                    var key = WarnKey(line);
                    int c; warns.TryGetValue(key, out c); warns[key] = c + 1;
                    if (c == 0 && keep.Count < 25) keep.Add(line.Length > 220 ? line.Substring(0, 220) : line);
                }
                else if (Regex.IsMatch(line, @"\sINFO\s.*?(settings:|upscaler|host device: selected|swap chain|pool budget lowered|title: )")) { if (keep.Count < 40) keep.Add(line.Length > 260 ? line.Substring(0, 260) : line); }
                if (startLine == null && line.Contains("settings:")) startLine = line;
            }
            if (readings.Count == 0)
            {
                sb.AppendLine("Aucun relevé de FPS dans ce journal (jeu fermé trop tôt, ou autre moteur).");
                sb.AppendLine("Journal : de " + (firstTime ?? "?") + " à " + (lastTime ?? "?") + ", " + errors + " ligne(s) ERROR, " + lost + " perte(s) de carte.");
                foreach (var l in keep) sb.AppendLine("  " + l);
                return sb.ToString();
            }
            sb.AppendLine("Journal de " + firstTime + " à " + lastTime + " (heures du journal : UTC) ; " + readings.Count + " relevés d'environ 5 s ; " + errors + " ligne(s) ERROR ; " + lost + " perte(s) de carte (device removed).");
            Action<string, List<Reading>> block = (title, rs) =>
            {
                if (rs.Count == 0) return;
                var fps = rs.Select(r => r.Fps).ToList(); var ms = rs.Select(r => r.Ms).ToList(); var dr = rs.Select(r => (double)r.Draws).ToList();
                var busy = rs.Where(r => r.Busy >= 0).Select(r => (double)r.Busy).ToList();
                sb.AppendLine("");
                sb.AppendLine("-- " + title + " (" + rs.Count + " relevés) --");
                sb.AppendLine(string.Format(Inv, "FPS : moyenne {0:0.0}, médiane {1:0.0}, minimum {2:0.0}, 5 % les plus bas {3:0.0}, maximum {4:0.0}", fps.Average(), Percentile(fps, 50), fps.Min(), Percentile(fps, 5), fps.Max()));
                sb.AppendLine(string.Format(Inv, "Temps sous 20 / 30 / 60 FPS : {0:0} % / {1:0} % / {2:0} %", 100.0 * fps.Count(x => x < 20) / fps.Count, 100.0 * fps.Count(x => x < 30) / fps.Count, 100.0 * fps.Count(x => x < 60) / fps.Count));
                sb.AppendLine(string.Format(Inv, "Temps par image : médiane {0:0.0} ms, 95e {1:0.0} ms ; préparation moyenne {2:0.0} ms ; « sur la carte » moyen {3:0.0} ms (0,0 très fréquent : mesure incomplète)", Percentile(ms, 50), Percentile(ms, 95), rs.Average(r => r.Prep), rs.Average(r => r.Gpu)));
                sb.AppendLine(string.Format(Inv, "Appels de dessin par image : moyenne {0:0}, médiane {1:0}, maximum {2:0}", dr.Average(), Percentile(dr, 50), dr.Max()));
                if (busy.Count > 0) sb.AppendLine(string.Format(Inv, "Carte occupée (avis du moteur) : moyenne {0:0} %, médiane {1:0} % ; à 95 % ou plus sur {2:0} % des relevés", busy.Average(), Percentile(busy, 50), 100.0 * busy.Count(x => x >= 95) / busy.Count));
            };
            var play = readings.Where(r => r.Draws > 1000).ToList();
            block("Toute la session", readings);
            block("En jeu (plus de 1000 appels de dessin : sans menus ni chargements)", play);
            // FPS selon la charge de la scène : si les FPS suivent les appels de dessin, la scène pèse sur le processeur ou la carte.
            if (play.Count >= 8)
            {
                sb.AppendLine(""); sb.AppendLine("-- FPS selon les appels de dessin (en jeu) --");
                foreach (var b in new[] { new[] { 1000, 3000 }, new[] { 3000, 5000 }, new[] { 5000, 7000 }, new[] { 7000, 9000 }, new[] { 9000, 999999 } })
                {
                    var g = play.Where(r => r.Draws >= b[0] && r.Draws < b[1]).ToList(); if (g.Count == 0) continue;
                    sb.AppendLine(string.Format(Inv, "{0,6}-{1,-6} : {2,3} relevés, {3:0.0} FPS en moyenne{4}", b[0], b[1] == 999999 ? "+" : b[1].ToString(), g.Count, g.Average(r => r.Fps), g.Any(r => r.Busy >= 0) ? string.Format(Inv, ", carte à {0:0} %", g.Where(r => r.Busy >= 0).Average(r => r.Busy)) : ""));
                }
            }
            // Minute par minute : repérer une dérive (fuite, chaleur) ou les moments de saccades.
            if (play.Count >= 4)
            {
                sb.AppendLine(""); sb.AppendLine("-- Minute par minute (en jeu) : minute depuis le début | FPS moyens | FPS min | appels de dessin | carte % --");
                int t0 = readings[0].Sec;
                foreach (var g in play.GroupBy(r => (r.Sec - t0) / 60).OrderBy(g => g.Key).Take(45))
                {
                    var bs = g.Where(r => r.Busy >= 0).ToList();
                    sb.AppendLine(string.Format(Inv, "  min {0,3} | {1,5:0.0} | {2,5:0.0} | {3,6:0} | {4}", g.Key, g.Average(r => r.Fps), g.Min(r => r.Fps), g.Average(r => r.Draws), bs.Count > 0 ? bs.Average(r => r.Busy).ToString("0", Inv) : "?"));
                }
            }
            var worst = play.OrderByDescending(r => r.Ms).Take(5).ToList();
            if (worst.Count > 0)
            {
                sb.AppendLine(""); sb.AppendLine("-- Les 5 relevés les plus lents (en jeu) --");
                foreach (var r in worst) sb.AppendLine(string.Format(Inv, "  à {0}:{1:00}:{2:00} : {3:0.0} ms/image ({4:0.0} FPS), {5} appels de dessin, carte {6}", (r.Sec / 3600) % 24, (r.Sec / 60) % 60, r.Sec % 60, r.Ms, r.Fps, r.Draws, r.Busy >= 0 ? r.Busy + " %" : "?"));
            }
            if (allFrames > 0) sb.AppendLine(string.Format(Inv, "\r\nImages au-delà de 100 ms : {0} sur {1} ({2:0.00} %)", slowFrames, allFrames, 100.0 * slowFrames / allFrames));
            // Mémoire de la carte et budget de streaming.
            sb.AppendLine(""); sb.AppendLine("-- Mémoire --");
            if (memVals.Count > 0)
            {
                var use = memVals.Select(x => 100.0 * x[0] / x[1]).ToList();
                sb.AppendLine(string.Format(Inv, "Mémoire propre de la carte : moyenne {0:0} %, maximum {1:0.0} % ({2:0} Mo sur un budget de {3:0} Mo) ; mémoire partagée maximum {4:0} Mo", use.Average(), use.Max(), memVals.Max(x => x[0]), memVals.Last()[1], memVals.Max(x => x[2])));
            }
            else sb.AppendLine("Pas de ligne « card memory » dans ce journal.");
            if (streamUse.Count > 0)
            {
                double full = 100.0 * streamUse.Count(x => x[0] >= x[1] * 0.99) / streamUse.Count;
                sb.AppendLine(string.Format(Inv, "Budget de streaming : {0:0} Mo ; plein (99 % ou plus) sur {1:0} % des relevés ; refus par minute : moyenne {2:0} millions, maximum {3:0} millions", streamUse.Last()[1], full, refusals.Average() / 1e6, refusals.Max() / 1e6));
            }
            sb.AppendLine("Pipelines de shaders : jusqu'à " + makingMax + " en fabrication, " + pipeAbandoned + " dessin(s) abandonné(s) faute de pipeline.");
            // Indices : des constats chiffrés, pas des preuves.
            sb.AppendLine(""); sb.AppendLine("-- Indices (à confirmer par un essai, pas des preuves) --");
            var busyAll = play.Where(r => r.Busy >= 0).ToList();
            if (busyAll.Count > 0 && 100.0 * busyAll.Count(r => r.Busy >= 95) / busyAll.Count >= 60) sb.AppendLine("* La carte est à 95 % ou plus la plupart du temps : elle est probablement le frein. Essai : DLSS/FSR plus bas, même scène, et comparer les FPS.");
            else if (busyAll.Count > 0) sb.AppendLine("* La carte n'est pas saturée : le frein est plus probablement côté processeur (voir « fil le plus chargé du jeu » dans les mesures).");
            if (memVals.Count > 0 && streamUse.Count > 0 && streamUse.Last()[0] >= streamUse.Last()[1] * 0.99 && memVals.Max(x => 100.0 * x[0] / x[1]) < 85) sb.AppendLine("* Budget de streaming plein alors que la mémoire de la carte a de la marge : le budget peut monter d'un cran.");
            if (memVals.Count > 0 && memVals.Max(x => 100.0 * x[0] / x[1]) >= 95) sb.AppendLine("* Mémoire de la carte presque pleine : baisser les textures ou le budget.");
            if (pipeAbandoned > 0 || makingMax > 50) sb.AppendLine("* Des shaders étaient encore en fabrication pendant la partie : saccades possibles, normal juste après une mise à jour.");
            if (allFrames > 0 && 100.0 * slowFrames / allFrames > 1) sb.AppendLine("* Plus de 1 % des images dépassent 100 ms : saccades marquées (voir les mesures disque et mémoire vive au même moment).");
            if (lost > 0) sb.AppendLine("* La carte a été perdue (device removed) : pilote, température ou alimentation à vérifier.");
            sb.AppendLine("");
            sb.AppendLine("-- Lignes du journal gardées (réglages, carte, avertissements distincts avec leur nombre) --");
            foreach (var l in keep) { int c; var key = WarnKey(l); sb.AppendLine(l + (warns.TryGetValue(key, out c) && c > 1 ? "   [x" + c + "]" : "")); }
            return sb.ToString();
        }

        // Une ligne sans son horodatage ni ses nombres : les mêmes avertissements se comptent ensemble.
        static string WarnKey(string line)
        {
            var key = Regex.Replace(Regex.Replace(line, @"^\S+\s+(?:WARN|INFO)\s+", ""), @"\d+", "#");
            return key.Length > 160 ? key.Substring(0, 160) : key;
        }

        // ------------------------------------------------------------------ ce que les rapports joignent
        // Les trois textes de la dernière partie LARP : analyse du journal entier, mesures, machine au lancement.
        List<KeyValuePair<string, string>> ReportBundle()
        {
            var list = new List<KeyValuePair<string, string>>();
            try
            {
                if (!UseLarp || !Directory.Exists(LarpLogs)) return list;
                var play = Directory.GetFiles(LarpLogs, "play-*.log").OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
                if (play == null) return list;
                var stamp = Path.GetFileNameWithoutExtension(play);
                list.Add(new KeyValuePair<string, string>("analyse-" + stamp, Scrub(LarpAnalysis(ReadShared(play), Path.GetFileName(play)))));
                list.Add(new KeyValuePair<string, string>("mesures-" + stamp, Scrub(MesuresSummary(Path.Combine(MesuresDir, "mesures-" + stamp + ".csv")))));
                var mach = Path.Combine(MesuresDir, "machine-" + stamp + ".txt");
                list.Add(new KeyValuePair<string, string>("machine-" + stamp, File.Exists(mach) ? File.ReadAllText(mach) : "(pas relevée au lancement de cette partie)\r\n" + Scrub(MachineSnapshot())));
            }
            catch (Exception e) { list.Add(new KeyValuePair<string, string>("analyse-erreur", "Analyse impossible : " + e.Message)); }
            return list;
        }

        // Fin de partie : l'analyse est écrite à côté du journal et résumée dans le journal du lanceur.
        void TelemetryFinish(string playLog)
        {
            try
            {
                var stamp = Path.GetFileNameWithoutExtension(playLog);
                Directory.CreateDirectory(MesuresDir);
                var report = LarpAnalysis(ReadShared(playLog), Path.GetFileName(playLog)) + "\r\n" + MesuresSummary(Path.Combine(MesuresDir, "mesures-" + stamp + ".csv"));
                File.WriteAllText(Path.Combine(MesuresDir, "analyse-" + stamp + ".txt"), Scrub(report), new UTF8Encoding(false));
                Log("Analyse de la partie : " + Path.Combine(MesuresDir, "analyse-" + stamp + ".txt"));
            }
            catch (Exception e) { Log("Analyse de la partie impossible : " + e.Message); }
            ExtrasAfterGame(playLog); // historique et avant/après (Extras.cs)
        }
    }
}
