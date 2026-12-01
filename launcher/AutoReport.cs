// Leonida Nights : l'envoi automatique des rapports, avec l'accord du joueur (demandé une fois, gardé dans
// launcher.ini : report_auto=1 ou 0). Le lanceur poste un JSON au relais (relay/worker.js sur Cloudflare), qui
// seul a la clé GitHub et crée l'issue sur notre dépôt. Envoyés tout seuls : le matériel une fois, et un rapport
// quand le moteur s'arrête avec une erreur. Le nom d'utilisateur Windows est retiré de tout (Scrub).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        const string RelayUrl = "https://leonida-nights-relay.lerapeurdu62280.workers.dev/report";

        bool AutoReportOk { get { return ReadSetting("report_auto") == "1"; } }

        void AskAutoReportOnce()
        {
            if (!string.IsNullOrEmpty(ReadSetting("report_auto"))) return;
            var r = MessageBox.Show(this,
                T("Aider à améliorer Leonida Nights ?\r\n\r\nSi tu acceptes, le lanceur envoie tout seul sur notre GitHub (page publique) :\r\n\r\n•  une fois, ta configuration : carte graphique, processeur, mémoire, Windows, disque, moteur et réglages ;\r\n•  quand un moteur s'arrête avec une erreur : ses derniers journaux.\r\n\r\nTon nom d'utilisateur Windows est retiré, aucun fichier du jeu ni sauvegarde n'est envoyé. Tu peux changer d'avis à tout moment avec R · Rapport.",
                  "Help improve Leonida Nights?\r\n\r\nIf you accept, the launcher sends by itself to our GitHub (public page):\r\n\r\n•  once, your configuration: graphics card, CPU, memory, Windows, disk, engine and settings;\r\n•  when an engine stops with an error: its latest logs.\r\n\r\nYour Windows user name is removed, no game file or save is sent. You can change your mind at any time with R · Report."),
                T("Rapports automatiques", "Automatic reports"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            WriteSetting("report_auto", r == DialogResult.Yes ? "1" : "0");
            SaveSettings();
            if (r == DialogResult.Yes) SendReport("hardware", "", false, false);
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
        void SendReport(string kind, string said, bool withLogs, bool loud)
        {
            if (!AutoReportOk && !loud) return;
            if (kind == "hardware" && !loud && ReadSetting("report_hw_sent") == "1") return;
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
                        var dir = UseMandy ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Leonida\logs") : UseVamd ? Path.Combine(VamdDir, "logs") : Path.Combine(dataRoot, "logs");
                        if (Directory.Exists(dir))
                            foreach (var f in Directory.GetFiles(dir).OrderByDescending(File.GetLastWriteTime).Take(3))
                                try
                                {
                                    using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                                    {
                                        if (s.Length > 64 * 1024) s.Seek(-64 * 1024, SeekOrigin.End);
                                        logs.Add(LogPart(Path.GetFileName(f), new StreamReader(s).ReadToEnd()));
                                    }
                                }
                                catch (Exception) { }
                    }
                    var payload = new Dictionary<string, object> {
                        { "kind", kind }, { "said", said }, { "version", Updater.Version }, { "engine", EngineName },
                        { "gpu", h.Gpu }, { "cpu", h.Cpu }, { "summary", HardwareSummary(h) }, { "logs", logs } };
                    var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(payload);
                    // Le relais refuse au-delà de 60 000 octets : les journaux sont raccourcis jusqu'à tenir.
                    while (Encoding.UTF8.GetByteCount(json) > 58000 && logs.Count > 0)
                    {
                        var big = logs.OrderByDescending(l => ((string)l["text"]).Length).First();
                        var t = (string)big["text"];
                        if (t.Length < 500) logs.Remove(big); else big["text"] = t.Substring(t.Length / 2);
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

        static Dictionary<string, object> LogPart(string name, string text)
        {
            text = Scrub(text ?? "");
            if (text.Length > 12000) text = text.Substring(text.Length - 12000);
            return new Dictionary<string, object> { { "name", name }, { "text", text } };
        }
    }
}
