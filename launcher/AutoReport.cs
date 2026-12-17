// Leonida Nights : l'envoi automatique des rapports, avec l'accord du joueur (demandé une fois, gardé dans
// launcher.ini : report_auto2=1 ou 0 ; « 2 » : l'accord qui annonce les journaux de jeu, redemandé à tous). Le lanceur poste un JSON au relais (relay/worker.js sur Cloudflare), qui
// seul a la clé GitHub et crée l'issue sur notre dépôt. Envoyés tout seuls : le matériel une fois, et un rapport
// quand le moteur s'arrête avec une erreur. Le nom d'utilisateur Windows est retiré de tout (Scrub).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        const string RelayUrl = "https://leonida-nights-relay.lerapeurdu62280.workers.dev/report";

        bool AutoReportOk { get { return ReadSetting("report_auto2") == "1"; } }

        void AskAutoReportOnce()
        {
            if (!string.IsNullOrEmpty(ReadSetting("report_auto2"))) return;
            var r = MessageBox.Show(this,
                T("Aider à améliorer Leonida Nights ?\r\n\r\nSi tu acceptes, le lanceur envoie tout seul sur notre GitHub (page publique) :\r\n\r\n•  une fois, ta configuration (carte graphique, processeur, mémoire, Windows, disque, moteur et réglages) avec tes derniers journaux de jeu ;\r\n•  quand un moteur s'arrête avec une erreur : ses derniers journaux.\r\n\r\nTon nom d'utilisateur Windows est retiré, aucun fichier du jeu ni sauvegarde n'est envoyé. Tu peux changer d'avis à tout moment avec R · Rapport.",
                  "Help improve Leonida Nights?\r\n\r\nIf you accept, the launcher sends by itself to our GitHub (public page):\r\n\r\n•  once, your configuration (graphics card, CPU, memory, Windows, disk, engine and settings) with your latest game logs;\r\n•  when an engine stops with an error: its latest logs.\r\n\r\nYour Windows user name is removed, no game file or save is sent. You can change your mind at any time with R · Report."),
                T("Rapports automatiques", "Automatic reports"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            WriteSetting("report_auto2", r == DialogResult.Yes ? "1" : "0");
            SaveSettings();
            if (r == DialogResult.Yes) SendReport("hardware", "", true, false);
        }

        // R · Signaler un problème, quand le joueur a accepté : une phrase, puis l'envoi direct.
        void ReportProblemNow()
        {
            var said = Microsoft.VisualBasic.Interaction.InputBox(
                T("Décris le problème en une phrase (par exemple : « mandy à 1 fps en ville »). Tes journaux et ta configuration partent avec, sans ton nom d'utilisateur Windows.",
                  "Describe the problem in one sentence (for example: 'mandy at 1 fps in the city'). Your logs and configuration go with it, without your Windows user name."),
                T("Signaler un problème", "Report a problem"), "").Trim();
            if (said.Length > 0) SendReport("problem", said, true, true);
        }

        // kind : hardware, problem ou crash. loud : le résultat dans une fenêtre (sinon dans le journal du lanceur).
        // Le matériel automatique ne part qu'une fois par PC (report_hw_sent).
        void SendReport(string kind, string said, bool withLogs, bool loud, bool once = true)
        {
            if (!AutoReportOk && !loud) return;
            if (kind == "hardware" && !loud && once && ReadSetting("report_hw_sent") == "1") return;
            new Thread(() => {
                try
                {
                    var h = hw ?? ReadHardware();
                    var logs = new List<Dictionary<string, object>>();
                    if (withLogs)
                    {
                        string activity = "";
                        try { Invoke(new Action(() => activity = logBox.Text)); } catch (Exception) { }
                        logs.Add(LogPart("launcher-activity", activity));
                        try { logs.Add(LogPart("launcher-errors", File.Exists(Program.ErrorFile) ? File.ReadAllText(Program.ErrorFile) : "")); } catch (Exception) { }
                        // Les journaux de JEU : ceux du moteur (mandy : Leonida\logs\play-*.log ; jaxe/victory-amd : logs\run-*.log
                        // et frames-*.csv, le temps de chaque image), puis la sortie du script de lancement (luz\logs\session-*.log).
                        var dir = UseLarp ? LarpLogs : UseMandy ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Leonida\logs") : UseVamd ? Path.Combine(VamdDir, "logs") : Path.Combine(dataRoot, "logs");
                        var files = new List<string>();
                        if (Directory.Exists(dir)) files.AddRange(Directory.GetFiles(dir).OrderByDescending(File.GetLastWriteTime).Take(3));
                        var sessions = Path.Combine(dataRoot, "logs");
                        if (dir != sessions && Directory.Exists(sessions)) files.AddRange(Directory.GetFiles(sessions, "session-*.log").OrderByDescending(File.GetLastWriteTime).Take(1));
                        foreach (var f in files)
                            try { var text = ReadShared(f); logs.Add(LogPart(Path.GetFileName(f), FpsLine(text) + text)); } catch (Exception) { }
                    }
                    // Leonida Nights : l'analyse du journal entier, les mesures de la partie et la machine au lancement passent en premier (Telemetry.cs).
                    if (withLogs) { var bundle = ReportBundle(); for (int b = 0; b < bundle.Count; b++) logs.Insert(b, LogPart(bundle[b].Key, bundle[b].Value)); }
                    var payload = new Dictionary<string, object> {
                        { "kind", kind }, { "said", said }, { "version", Updater.Version }, { "engine", EngineName + " " + LarpInstalledTag() + " · " + GameVersionLine() },
                        { "gpu", h.Gpu }, { "cpu", h.Cpu }, { "summary", HardwareSummary(h) }, { "logs", logs } };
                    var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(payload);
                    // Le relais refuse au-delà de 60 000 octets : les journaux sont raccourcis jusqu'à tenir.
                    while (Encoding.UTF8.GetByteCount(json) > 58000 && logs.Count > 0)
                    {
                        var big = logs.OrderByDescending(l => ((string)l["text"]).Length).First();
                        var t = (string)big["text"];
                        var shorter = t.Length < 500 ? "" : Excerpt(t, t.Length / 2);
                        // Jamais de boucle sans fin : un extrait qui ne raccourcit plus, et le journal est retiré.
                        if (shorter.Length == 0 || shorter.Length >= t.Length) logs.Remove(big); else big["text"] = shorter;
                        json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(payload);
                    }
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    string answer;
                    using (var w = new WebClient())
                    {
                        w.Headers[HttpRequestHeader.UserAgent] = "Leonida-Nights";
                        w.Headers[HttpRequestHeader.ContentType] = "application/json";
                        w.Headers["X-Leonida-Nights"] = "1";
                        answer = Encoding.UTF8.GetString(w.UploadData(RelayUrl, "POST", Encoding.UTF8.GetBytes(json)));
                    }
                    var o = new JavaScriptSerializer().DeserializeObject(answer) as Dictionary<string, object>;
                    var issue = o != null && o.ContainsKey("issue") ? o["issue"] as string : null;
                    if (kind == "hardware") { WriteSetting("report_hw_sent", "1"); Post(SaveSettings); }
                    var done = T("Rapport envoyé, merci ! ", "Report sent, thank you! ") + issue;
                    Log(done);
                    if (loud) Post(() => MessageBox.Show(this, done, "Leonida Nights", MessageBoxButtons.OK, MessageBoxIcon.Information));
                }
                catch (Exception e)
                {
                    var why = e is WebException && ((WebException)e).Response is HttpWebResponse && (int)((HttpWebResponse)((WebException)e).Response).StatusCode == 429
                        ? T("trop de rapports aujourd'hui, réessaie demain", "too many reports today, try again tomorrow") : e.Message;
                    Log(T("Rapport non envoyé : ", "Report not sent: ") + why);
                    if (loud) Post(() => MessageBox.Show(this, T("Rapport non envoyé : ", "Report not sent: ") + why, "Leonida Nights", MessageBoxButtons.OK, MessageBoxIcon.Warning));
                }
            }) { IsBackground = true }.Start();
        }

        static readonly Regex Ansi = new Regex(@"\x1B\[[0-9;]*[A-Za-z]");

        static Dictionary<string, object> LogPart(string name, string text)
        {
            // Sans les codes de couleur du terminal ([2m, [32m...), illisibles dans une page web.
            return new Dictionary<string, object> { { "name", name }, { "text", Excerpt(Scrub(Ansi.Replace(text ?? "", "")), name.StartsWith("analyse-") ? 20000 : 12000) } };
        }

        // Les vraies images par seconde d'une partie mandy, depuis ses lignes « frame times over 5.1 s, 62 frames: median
        // 72.2 ms, 95th percentile 91.5, ...; 3 over 100 ms » (une toutes les 5 s environ, leonida_gpu::host::frametime) :
        // toute la partie, la dernière minute (le joueur en train de jouer, pas les chargements) et la médiane. Les repères
        // « frame presented » (images 2048, 4096...) ne mesuraient que les écrans de chargement à 60 (rapport #7, 02/12/2026).
        static string FpsLine(string text)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var m = Regex.Matches(Ansi.Replace(text ?? "", ""), @"frame times over ([\d.]+) s, (\d+) frames: median ([\d.]+) ms, 95th percentile ([\d.]+)[^;\n]*;\s*(\d+) over 100 ms");
            if (m.Count == 0) return "";
            // Par mesure : secondes, images, médiane (ms), images au-delà de 100 ms.
            var sec = new List<double>(); var n = new List<int>(); var med = new List<double>(); var slow = new List<int>();
            foreach (Match x in m)
            {
                sec.Add(double.Parse(x.Groups[1].Value, inv)); n.Add(int.Parse(x.Groups[2].Value));
                med.Add(double.Parse(x.Groups[3].Value, inv)); slow.Add(int.Parse(x.Groups[5].Value));
            }
            int k = sec.Count, first = k; double t = 0;
            while (first > 0 && t < 60) { first--; t += sec[first]; } // la dernière minute
            double allSec = sec.Sum(), lastSec = sec.Skip(first).Sum();
            int frames = n.Sum();
            var sorted = med.OrderBy(x => x).ToList();
            return string.Format(inv, "== Vraies images par seconde (mandy) : {0:0.0} sur toute la partie ({1:0} s), {2:0.0} sur la dernière minute ; image médiane {3:0.0} ms ; {4:0.0} % des images au-delà de 100 ms ==\n",
                allSec > 0 ? frames / allSec : 0, allSec, lastSec > 0 ? n.Skip(first).Sum() / lastSec : 0, sorted[k / 2], frames > 0 ? 100.0 * slow.Sum() / frames : 0);
        }

        // Un journal de jeu tient rarement entier (le relais prend 60 Ko) : son début (réglages, carte, moteur), toutes ses
        // lignes d'erreur et d'alerte, puis sa fin (la fermeture ou le plantage).
        static string Excerpt(string text, int budget)
        {
            if (text.Length <= budget) return text;
            var lines = text.Split('\n');
            var head = string.Join("\n", lines.Take(60).ToArray());
            if (head.Length > 3000) head = head.Substring(0, 3000);
            var bad = new Regex(@"(?i)(error|erreur|warn|panic|fatal|fail|exception|device.?lost|crash|removed|timeout|abort|breakpad|minidump)");
            // Sans l'alerte bénigne de mandy répétée des centaines de fois, qui prenait toute la place des vraies erreurs (#7).
            var noise = new Regex(@"pipeline creation method that is not implemented|method not implemented");
            var errs = string.Join("\n", lines.Skip(60).Where(l => bad.IsMatch(l) && !noise.IsMatch(l)).Distinct().Take(80).ToArray());
            if (errs.Length > 4000) errs = errs.Substring(0, 4000);
            var tail = text.Substring(Math.Max(0, text.Length - Math.Max(2000, budget - head.Length - errs.Length - 200)));
            return head + "\n\n[... lignes d'erreur et d'alerte ...]\n" + (errs.Length > 0 ? errs : "(aucune)") + "\n\n[... fin du journal ...]\n" + tail;
        }

        // Lit un journal que le jeu écrit peut-être encore ; au-delà de 16 Mo, les 2 premiers et les 8 derniers.
        static string ReadShared(string file)
        {
            using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (s.Length <= (16L << 20)) return new StreamReader(s).ReadToEnd();
                var head = new byte[2 << 20]; s.Read(head, 0, head.Length);
                s.Seek(-(8L << 20), SeekOrigin.End);
                return Encoding.UTF8.GetString(head) + "\n[...]\n" + new StreamReader(s).ReadToEnd();
            }
        }
    }
}
