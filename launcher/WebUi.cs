// Leonida Nights : la nouvelle interface (HTML dans WebView2), posée par-dessus l'ancienne.
// Le cœur reste ici, en C# : état, installation, lancement. La page (launcher\ui) ne fait que montrer et envoyer des ordres.
// Bêta : réglage ui=web dans launcher.ini, ou « Nouvelle interface » dans Réglages > Lanceur. Si WebView2 manque ou échoue,
// l'ancienne interface reste, sans message d'erreur. Compilateur C# 5 : pas de ?., pas de $"".
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // Les trois fichiers du SDK WebView2 sont dans le programme (resources wv2.*) : posés à côté des données, jamais ailleurs.
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryW(string path);

        const string WebHost = "ln.app";
        object webView;                 // Microsoft.Web.WebView2.WinForms.WebView2, typé object pour que l'ancienne interface n'ait jamais besoin de la DLL
        Button webBack;
        bool webCompanion; Rectangle webSavedBounds; FormBorderStyle webSavedBorder; bool webSavedTop;
        System.Windows.Forms.Timer webTick;

        bool WebUiWanted { get { return ReadSetting("ui") == "web" || Environment.GetCommandLineArgs().Contains("--web"); } }

        static string WebUiDir { get { return Path.Combine(Program.DataHome, "webui"); } }

        static bool SameBytes(string file, byte[] want)
        {
            try
            {
                if (!File.Exists(file)) return false;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file))) == Convert.ToBase64String(sha.ComputeHash(want));
            }
            catch (Exception) { return false; }
        }

        /// Pose les DLL et la page (une fois par version), puis charge la DLL de WebView2. Faux si quelque chose manque.
        static bool WebUiPrepare(out string uiFolder)
        {
            uiFolder = null;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                // Le dossier de la page porte la version et l'empreinte de la page : une page changée n'est jamais servie depuis un dossier périmé.
                string tag = Updater.Version;
                using (var zs = asm.GetManifestResourceStream("ui.zip"))
                {
                    if (zs == null) { uiFolder = null; return false; }
                    using (var sha = System.Security.Cryptography.SHA256.Create()) tag += "-" + BitConverter.ToString(sha.ComputeHash(zs)).Replace("-", "").Substring(0, 8).ToLowerInvariant();
                }
                uiFolder = Path.Combine(WebUiDir, tag);
                string bin = Path.Combine(WebUiDir, "bin-" + Updater.Version);
                Directory.CreateDirectory(bin);
                // Ni lien ni jonction : un dossier détourné ne doit pas faire écrire ou effacer ailleurs.
                foreach (var d in new[] { Program.DataHome, WebUiDir, bin, uiFolder })
                    if (Directory.Exists(d) && (File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) return false;
                // Chaque fichier posé est comparé à celui du programme (SHA-256) et réécrit s'il diffère ; les DLL gérées se chargent depuis les octets du programme.
                var managed = new Dictionary<string, byte[]>();
                foreach (var name in new[] { "Core.dll", "WinForms.dll", "WebView2Loader.dll" })
                {
                    byte[] want;
                    using (var s = asm.GetManifestResourceStream("wv2." + name))
                    {
                        if (s == null) return false;
                        using (var ms = new MemoryStream()) { s.CopyTo(ms); want = ms.ToArray(); }
                    }
                    string target = Path.Combine(bin, name == "WebView2Loader.dll" ? name : "Microsoft.Web.WebView2." + name);
                    if (!SameBytes(target, want)) File.WriteAllBytes(target, want);
                    if (name != "WebView2Loader.dll") managed["Microsoft.Web.WebView2." + name.Replace(".dll", "")] = want;
                }
                if (LoadLibraryW(Path.Combine(bin, "WebView2Loader.dll")) == IntPtr.Zero) return false;
                AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
                {
                    byte[] data;
                    return managed.TryGetValue(new AssemblyName(e.Name).Name, out data) ? Assembly.Load(data) : null;
                };
                if (!File.Exists(Path.Combine(uiFolder, "index.html")))
                {
                    if (Directory.Exists(uiFolder)) Directory.Delete(uiFolder, true);
                    using (var s = asm.GetManifestResourceStream("ui.zip"))
                    {
                        if (s == null) return false;
                        using (var z = new ZipArchive(s, ZipArchiveMode.Read))
                            foreach (var e in z.Entries)
                            {
                                string rel = e.FullName.Replace('\\', '/');
                                if (rel.EndsWith("/") || rel.Contains("..")) continue;
                                string to = Path.Combine(uiFolder, rel.Replace('/', Path.DirectorySeparatorChar));
                                Directory.CreateDirectory(Path.GetDirectoryName(to));
                                using (var i = e.Open()) using (var o = File.Create(to)) i.CopyTo(o);
                            }
                    }
                    // Les anciennes versions de la page ne servent plus.
                    foreach (var d in Directory.GetDirectories(WebUiDir))
                    {
                        string leaf = Path.GetFileName(d);
                        bool old = (System.Text.RegularExpressions.Regex.IsMatch(leaf, @"^\d+\.\d+\.\d+-[0-9a-f]{8}$") || System.Text.RegularExpressions.Regex.IsMatch(leaf, @"^bin-\d+\.\d+\.\d+$")) && leaf != tag && leaf != "bin-" + Updater.Version;
                        if (old && (File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0) try { Directory.Delete(d, true); } catch (Exception) { }
                    }
                }
                return true;
            }
            catch (Exception ex) { try { File.AppendAllText(Program.ErrorFile, DateTime.Now + "  webui: " + ex + Environment.NewLine); } catch (Exception) { } return false; }
        }

        /// Appelé à la fin du constructeur. Ne lève jamais : au pire, l'ancienne interface reste seule.
        void WebUiStart()
        {
            try
            {
                if (!WebUiWanted) return;
                // Lanceur en administrateur : WebView2 y tournerait avec des droits élevés, avec un profil, des variables d'environnement et des stratégies que l'utilisateur contrôle.
                // La nouvelle interface ne démarre donc que dans un lanceur normal ; en administrateur, l'ancienne reste.
                if (IsAdmin()) return;
                string folder;
                if (!WebUiPrepare(out folder)) return;
                WebUiCreate(folder);
            }
            catch (Exception ex) { try { File.AppendAllText(Program.ErrorFile, DateTime.Now + "  webui start: " + ex + Environment.NewLine); } catch (Exception) { } }
        }

        // Séparé de WebUiStart : seule cette méthode touche aux types de WebView2 (chargés au premier appel, une fois la DLL posée).
        void WebUiCreate(string folder)
        {
            var view = new Microsoft.Web.WebView2.WinForms.WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(7, 22, 43), Visible = false };
            webView = view;
            Controls.Add(view); view.BringToFront();
            string profile = Path.Combine(Program.DataHome, "webui-profil");
            var envTask = Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, profile, null);
            envTask.ContinueWith(t =>
            {
                if (t.IsFaulted || t.IsCanceled) { WebUiLog("environnement : " + (t.Exception != null ? t.Exception.GetBaseException().Message : "annulé")); return; }
                try
                {
                    BeginInvoke(new Action(() => view.EnsureCoreWebView2Async(t.Result).ContinueWith(u =>
                    {
                        if (u.IsFaulted || u.IsCanceled) { WebUiLog("initialisation : " + (u.Exception != null ? u.Exception.GetBaseException().Message : "annulé")); return; }
                        BeginInvoke(new Action(() => WebUiReady(view, folder)));
                    })));
                }
                catch (Exception ex) { WebUiLog("démarrage : " + ex.Message); }
            });
        }

        static void WebUiLog(string line) { try { File.AppendAllText(Program.ErrorFile, DateTime.Now + "  webui " + line + Environment.NewLine); } catch (Exception) { } }

        void WebUiReady(Microsoft.Web.WebView2.WinForms.WebView2 view, string folder)
        {
            try
            {
                var core = view.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsBuiltInErrorPageEnabled = false;
                core.SetVirtualHostNameToFolderMapping(WebHost, folder, Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Deny);
                // Aucun contenu distant : tout ce qui n'est pas la page elle-même est refusé.
                core.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith("https://" + WebHost + "/")) e.Cancel = true; };
                core.NewWindowRequested += (s, e) => { e.Handled = true; };
                core.WebMessageReceived += (s, e) => { try { WebUiMessage(e.WebMessageAsJson); } catch (Exception ex) { Log("UI : " + ex.Message); } };
                core.NavigationCompleted += (s, e) => { if (e.IsSuccess) { view.Visible = true; WebUiPush(); WebUiShot(view); } };
                core.Navigate("https://" + WebHost + "/index.html");
                webTick = new System.Windows.Forms.Timer { Interval = 1000 };
                webTick.Tick += (s, e) => WebUiPush();
                webTick.Start();
            }
            catch (Exception ex) { try { File.AppendAllText(Program.ErrorFile, DateTime.Now + "  webui ready: " + ex + Environment.NewLine); } catch (Exception) { } view.Visible = false; }
        }

        // `--web-shot fichier.png [page]` : la page se photographie elle-même (aucune capture de l'écran), puis le lanceur se ferme. Sert aux vérifications.
        void WebUiShot(Microsoft.Web.WebView2.WinForms.WebView2 view)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "--web-shot");
            if (at < 0 || at + 1 >= args.Length) return;
            string file = args[at + 1], pg = at + 2 < args.Length && !args[at + 2].StartsWith("--") ? args[at + 2] : "";
            var t = new System.Windows.Forms.Timer { Interval = 3500 };
            t.Tick += (s, e) =>
            {
                t.Stop();
                if (pg.Length > 0) view.CoreWebView2.ExecuteScriptAsync("leonidaGo('" + pg.Replace("'", "") + "')");
                var wait = new System.Windows.Forms.Timer { Interval = 1500 };
                wait.Tick += (s2, e2) =>
                {
                    wait.Stop();
                    var ms = new MemoryStream();
                    view.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, ms).ContinueWith(r =>
                    {
                        try { File.WriteAllBytes(file, ms.ToArray()); } catch (Exception) { }
                        BeginInvoke(new Action(() => Application.Exit()));
                    });
                };
                wait.Start();
            };
            t.Start();
        }

        // ---------------------------------------------------------------- état vers la page
        string UpscalerText()
        {
            string u = LarpGet("upscaler"), m = LarpGet("upscaler_mode");
            if (u == "default") return T("Réglage du jeu", "Game default");
            if (u == "off") return "Off";
            string mode = m == "quality" ? T("Qualité", "Quality") : m == "balanced" ? T("Équilibré", "Balanced") : m == "performance" ? "Performance" : m == "ultra performance" ? "Ultra" : "";
            return (u == "fsr" ? "FSR 3" : "DLSS") + (mode.Length > 0 ? " · " + mode : "");
        }

        void WebUiPush()
        {
            var view = webView as Microsoft.Web.WebView2.WinForms.WebView2;
            if (view == null || view.CoreWebView2 == null || IsDisposed) return;
            try
            {
                bool up = State() != GameState.None;
                var o = new Dictionary<string, object>();
                o["ready"] = VeiReady; o["busy"] = busyNow;
                o["engineInstalled"] = !UseLarp || LarpInstalled;
                o["engine"] = LarpName + (UseLarp && LarpInstalled ? " " + LarpInstalledTag() : "");
                if (UseLarp && LarpInstalled) { o["upscaler"] = UpscalerText(); string fl = LarpGet("frame_rate"); int n; o["fpsLimit"] = int.TryParse(fl, out n) ? (object)n : null; }
                if (larpFps > 0) o["lastFps"] = larpFps;
                if (veiGpu >= 0) o["gpu"] = veiGpu * (veiGpu <= 1 ? 100 : 1);
                if (veiCpu >= 0) o["cpu"] = veiCpu * (veiCpu <= 1 ? 100 : 1);
                if (veiVramMb > 0) o["vram"] = veiVramMb / 1024.0;
                if (vramGb > 0) o["vramTotal"] = vramGb;
                o["power"] = powerOk; o["game"] = up;
                if (up) { o["gameFps"] = larpFps; if (larpMemPct > 0) o["shaders"] = 100; }
                if (up != webCompanion) { WebUiCompanion(up); o["mode"] = up ? "companion" : "home"; }
                view.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(o));
            }
            catch (Exception) { }
        }

        // Pendant la partie : le lanceur se replie en capsule de 360 x 112 au coin de l'écran ; la partie finie, tout revient.
        void WebUiCompanion(bool on)
        {
            webCompanion = on;
            if (on)
            {
                webSavedBounds = Bounds; webSavedBorder = FormBorderStyle; webSavedTop = TopMost;
                FormBorderStyle = FormBorderStyle.None; MinimumSize = new Size(0, 0);
                var wa = Screen.FromControl(this).WorkingArea;
                Bounds = new Rectangle(wa.Right - 360 - 24, wa.Top + 24, 360, 112); TopMost = true;
                using (var gp = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    gp.AddArc(0, 0, 112, 112, 90, 180); gp.AddArc(248, 0, 112, 112, 270, 180); gp.CloseFigure();
                    Region = new Region(gp);
                }
            }
            else { Region = null; TopMost = webSavedTop; FormBorderStyle = webSavedBorder; Bounds = webSavedBounds; }
        }

        // ---------------------------------------------------------------- ordres de la page
        void WebUiMessage(string json)
        {
            var m = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            string act = m.ContainsKey("act") ? m["act"] as string : null;
            if (act == "ready") WebUiPush();
            else if (act == "play") LeoKey(Keys.Enter);
            else if (act == "stop") StopGameCleanly();
            else if (act == "power") { try { RunWait("powercfg", "/overlaysetactive ded574b5-45a0-4f42-8737-46345c09c238", false); } catch (Exception) { } Refresh2(); WebUiPush(); }
            else if (act == "chip") WebUiChip(m.ContainsKey("chip") ? m["chip"] as string : "", m.ContainsKey("dir") && Convert.ToInt32(m["dir"]) < 0 ? -1 : 1);
            else if (act == "legacy") WebUiLegacy(WebUiStr(m, "page") ?? "", WebUiStr(m, "tab") ?? "");
            else if (act == "index") WebUiIndex();
            else if (act == "settings") WebUiSettings(null);
            else if (act == "set") WebUiSet(WebUiStr(m, "key"), WebUiStr(m, "value"));
            else if (act == "garage") WebUiGarage(m.ContainsKey("n") && m["n"] != null ? Convert.ToInt32(m["n"]) : -1);
            else if (act == "hw") WebUiHardware();
            else if (act == "oldui") WebUiOldUi();
        }

        static string WebUiStr(Dictionary<string, object> m, string key) { object v; return m.TryGetValue(key, out v) ? v as string : null; }

        void WebUiPost(Dictionary<string, object> o)
        {
            var view = webView as Microsoft.Web.WebView2.WinForms.WebView2;
            if (view == null || view.CoreWebView2 == null || IsDisposed) return;
            try { view.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(o)); } catch (Exception) { }
        }

        // Réglages > Image, Jeu, Moteur : les mêmes réglages LARP que l'ancienne boîte, listés avec leurs valeurs permises.
        void WebUiSettings(string toast)
        {
            var list = new List<Dictionary<string, object>>();
            if (UseLarp && LarpInstalled)
                foreach (var f in LarpFields)
                {
                    string v; try { v = LarpGet(f[0]); } catch (Exception) { v = f[2]; }
                    list.Add(new Dictionary<string, object> { { "k", f[0] }, { "label", f[1] }, { "opts", f.Skip(3).ToArray() }, { "v", v } });
                }
            var o = new Dictionary<string, object>();
            o["settings"] = list; o["toast"] = toast ?? "";
            WebUiPost(o);
        }

        void WebUiSet(string key, string value)
        {
            if (key == null || value == null) return;
            if (!UseLarp || !LarpInstalled) { WebUiSettings(T("Installe d'abord le moteur.", "Install the engine first.")); return; }
            if (State() != GameState.None) { WebUiSettings(T("Réglages bloqués pendant la partie.", "Settings are locked during the game.")); return; }
            var field = LarpFields.FirstOrDefault(f => f[0] == key);
            if (field == null || !field.Skip(3).Contains(value)) return;
            string toast = "";
            try { LarpSet(key, value); } catch (Exception ex) { toast = ex.Message; }
            try { Refresh2(); } catch (Exception) { }
            WebUiSettings(toast);
            WebUiPush();
        }

        // Garage > Véhicules : la liste fermée de RemoteOrders (la même que sur téléphone) et l'état du mod, avec un ordre en option (n >= 0).
        void WebUiGarage(int n)
        {
            var st = GarageStatus();
            bool ready = st != null && st.Length > 0 && st[0].Trim() == "pret=1";
            var o = new Dictionary<string, object>();
            if (n >= 0 && n < RemoteOrders.Length)
            {
                string toast;
                if (!ready) toast = st == null ? T("Lance le jeu depuis le lanceur et charge une partie.", "Start the game from the launcher and load a save.") : T("Le mod n'est pas encore prêt : charge ta partie.", "The mod is not ready yet: load your save.");
                else { GarageSend(RemoteOrders[n][1]); toast = RemoteOrders[n][0] + T(" : demandé, retourne en jeu.", ": asked, go back in game."); }
                o["toast"] = toast;
            }
            var orders = new List<Dictionary<string, object>>();
            for (int i = 0; i < RemoteOrders.Length; i++) orders.Add(new Dictionary<string, object> { { "n", i }, { "t", RemoteOrders[i][0] }, { "car", i >= 5 } });
            var g = new Dictionary<string, object>();
            g["state"] = st == null ? "closed" : ready ? "ready" : "wait"; g["orders"] = orders;
            o["garage"] = g;
            WebUiPost(o);
        }

        // Machine > Fiche : le matériel déjà lu par l'ancienne interface, ou lu ici une fois (hors du fil de l'interface).
        void WebUiHardware()
        {
            var h = veiHw ?? hw;
            if (h != null) { WebUiPostHw(h); return; }
            new System.Threading.Thread(() =>
            {
                HardwareInfo hi = null;
                try { hi = ReadHardware(); } catch (Exception) { }
                if (hi != null) { try { BeginInvoke(new Action(() => WebUiPostHw(hi))); } catch (Exception) { } }
            }) { IsBackground = true }.Start();
        }

        void WebUiPostHw(HardwareInfo h)
        {
            var d = new Dictionary<string, object>();
            d["gpu"] = h.Gpu; d["driver"] = h.Driver; d["vramMb"] = h.VramMb; d["cpu"] = h.Cpu; d["cores"] = h.Cores; d["threads"] = h.Threads;
            d["ramGb"] = h.RamGb; d["board"] = (h.BoardMaker + " " + h.Board).Trim(); d["os"] = h.Os; d["disk"] = h.Disk; d["laptop"] = h.Laptop;
            d["rebar"] = h.RebarHeap == 1 ? "oui" : h.RebarHeap == 0 ? "non" : h.RebarBios ? "activé dans le BIOS" : "inconnu";
            var o = new Dictionary<string, object>(); o["hw"] = d; WebUiPost(o);
        }

        // Réglages > Lanceur : retour à l'ancienne interface (aussi au prochain démarrage).
        void WebUiOldUi()
        {
            WriteSetting("ui", "classic");
            var view = webView as Microsoft.Web.WebView2.WinForms.WebView2;
            if (webTick != null) webTick.Stop();
            if (webCompanion) WebUiCompanion(false);
            if (view != null) view.Visible = false;
            if (webBack != null) webBack.Visible = false;
        }

        // Une puce se change à gauche/droite : le réglage suivant dans la liste du jeu.
        void WebUiChip(string chip, int dir)
        {
            if (!UseLarp || !LarpInstalled || State() != GameState.None) return;
            string key = chip == "fps" ? "frame_rate" : chip == "upscaler" ? "upscaler_mode" : null;
            if (key == null) { LarpInstall(); return; }
            var values = LarpFields.First(f => f[0] == key).Skip(3).Where(v => v != "default").ToArray();
            int i = Array.IndexOf(values, LarpGet(key));
            LarpSet(key, values[(i + dir + values.Length * 2) % values.Length]);
            WebUiPush();
        }

        void WebUiIndex()
        {
            var view = webView as Microsoft.Web.WebView2.WinForms.WebView2;
            if (view == null || view.CoreWebView2 == null) return;
            var items = new List<Dictionary<string, object>>();
            foreach (var f in LarpFields.Take(200)) items.Add(new Dictionary<string, object> { { "t", f[0].Replace('_', ' ') }, { "g", "" }, { "k", f[0] } });
            view.CoreWebView2.ExecuteScriptAsync("leonidaIndex(" + new JavaScriptSerializer().Serialize(items) + ")");
        }

        // Les pages pas encore portées : l'ancienne interface s'ouvre, avec un bouton pour revenir à la nouvelle.
        void WebUiLegacy(string page, string tab)
        {
            var view = webView as Microsoft.Web.WebView2.WinForms.WebView2;
            if (view == null) return;
            if (page == "garage" && tab == "argent" && vei == null) return; // le garage de Veille n'existe pas sans Veille : rien à ouvrir
            view.Visible = false;
            if (webBack == null)
            {
                webBack = new Button { Text = T("← Nouvelle interface", "← New interface"), AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(18, 58, 120), ForeColor = Color.FromArgb(243, 227, 200), Font = new Font("Segoe UI", 10f), Anchor = AnchorStyles.Top | AnchorStyles.Right };
                webBack.Location = new Point(ClientSize.Width - 200, 8);
                webBack.Click += (s, e) => { webBack.Visible = false; view.Visible = true; view.BringToFront(); WebUiPush(); };
                Controls.Add(webBack);
            }
            webBack.Visible = true; webBack.BringToFront();
            if (page == "garage" && tab == "argent") { MoneyMenu(); return; }
            Show(page == "reglages" ? PageSetup : page == "partage" ? PageUpdates : page == "machine" ? (tab == "tester" ? PagePerf : PageHardware) : PagePlay);
        }
    }
}
