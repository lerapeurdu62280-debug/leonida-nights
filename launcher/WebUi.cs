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
        Button webBack; Panel webSplash;
        bool webCompanion;
        System.Windows.Forms.Timer webTick;

        bool WebUiWanted { get { return true; } }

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
        void WebUiSplash()
        {
            webSplash = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(7, 22, 43) };
            var label = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.FromArgb(243, 227, 200), Font = new Font("Segoe UI", 17f), Text = "Leonida Nights\n\nChargement de l’interface…" };
            webSplash.Controls.Add(label); Controls.Add(webSplash); webSplash.BringToFront();
        }
        void WebUiFailure(string reason)
        {
            if (webSplash != null && webSplash.Controls.Count > 0) webSplash.Controls[0].Text = "Leonida Nights\n\n" + reason + "\n\nFerme puis relance le lanceur sans les droits administrateur.";
        }
        void WebUiStart()
        {
            try
            {
                if (!WebUiWanted) return;
                // Lanceur en administrateur : WebView2 y tournerait avec des droits élevés, avec un profil, des variables d'environnement et des stratégies que l'utilisateur contrôle.
                // La nouvelle interface ne démarre donc que dans un lanceur normal ; en administrateur, l'ancienne reste.
                if (IsAdmin()) { WebUiFailure("La nouvelle interface ne démarre pas en administrateur."); return; }
                string folder;
                if (!WebUiPrepare(out folder)) { WebUiFailure("Impossible de préparer la nouvelle interface. Vérifie WebView2 et les fichiers du lanceur."); return; }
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
                if (t.IsFaulted || t.IsCanceled) { WebUiLog("environnement : " + (t.Exception != null ? t.Exception.GetBaseException().Message : "annulé")); try { BeginInvoke(new Action(() => WebUiFailure("WebView2 ne démarre pas."))); } catch (Exception) { } return; }
                try
                {
                    BeginInvoke(new Action(() => view.EnsureCoreWebView2Async(t.Result).ContinueWith(u =>
                    {
                        if (u.IsFaulted || u.IsCanceled) { WebUiLog("initialisation : " + (u.Exception != null ? u.Exception.GetBaseException().Message : "annulé")); try { BeginInvoke(new Action(() => WebUiFailure("Initialisation de WebView2 impossible."))); } catch (Exception) { } return; }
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
                core.WebMessageReceived += (s, e) => { try { WebUiMessage(e.WebMessageAsJson); } catch (Exception ex) { Log("UI : " + ex.Message); var error = new Dictionary<string, object>(); error["toast"] = "Action impossible : " + ex.Message; WebUiPost(error); } };
                core.NavigationCompleted += (s, e) => { if (e.IsSuccess) { view.Visible = true; view.BringToFront(); if (webSplash != null) { webSplash.Dispose(); webSplash = null; } WebUiPush(); WebUiShot(view); } };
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
                o["ready"] = VeiReady; o["busy"] = busyNow; o["guideNeeded"] = ReadSetting("guide_web_v1") != "1";
                string alias = WebUiAliasRead();
                o["warpAlias"] = alias ?? "";
                o["warpAliasNeeded"] = alias == null;
                o["engineInstalled"] = !UseLarp || LarpInstalled;
                o["engine"] = LarpName + (UseLarp && LarpInstalled ? " " + LarpInstalledTag() : "");
                if (UseLarp && LarpInstalled) { o["upscaler"] = UpscalerText(); string fl = LarpGet("frame_rate"); int n; o["fpsLimit"] = int.TryParse(fl, out n) ? (object)n : null; }
                if (larpFps > 0) o["lastFps"] = larpFps;
                if (veiGpu >= 0) o["gpu"] = veiGpu * (veiGpu <= 1 ? 100 : 1);
                if (veiCpu >= 0) o["cpu"] = veiCpu * (veiCpu <= 1 ? 100 : 1);
                if (veiVramMb > 0) o["vram"] = veiVramMb / 1024.0;
                if (vramGb > 0) o["vramTotal"] = vramGb;
                o["power"] = powerOk; o["game"] = up; o["pad"] = padConnected; o["hudKey"] = hud != null ? hud.KeyName : "";
                if (up && larpFps > 0) o["gameFps"] = larpFps;
                bool yieldToGame = up;
                o["gameWindow"] = false; o["pipelineWait"] = false; o["pipelinePending"] = null; o["pipelineDraws"] = null; o["launchSeconds"] = 0;

                if (webCinematicStart >= 0)
                {
                    if (up) webCinematicSawGame = true;
                    long elapsed = (uint)(Environment.TickCount - (int)webCinematicStart);
                    o["launchSeconds"] = elapsed / 1000;
                    if (up && !webCompanion)
                    {
                        IntPtr gameWindow = WebUiGameWindow();
                        WebUiCinematicKeepFront(gameWindow);
                        int phase = WebUiCinematicRead();
                        yieldToGame = WebUiShouldHandoff(gameWindow != IntPtr.Zero, elapsed, webCinematicSkip, phase);
                        o["gameWindow"] = yieldToGame;
                        o["pipelineWait"] = phase == WarpWarming && !yieldToGame;
                        if (webCinematicPending >= 0) o["pipelinePending"] = webCinematicPending;
                        if (webCinematicDraws >= 0) o["pipelineDraws"] = webCinematicDraws;
                        if (yieldToGame) WebUiCinematicRestore();
                    }
                    else if (!up && !busyNow && (webCinematicSawGame || elapsed >= 8500))
                    {
                        WebUiCinematicRestore();
                    }
                }

                if (webCinematicStart >= 0 && !up) WebUiCinematicKeepFront(IntPtr.Zero);
                if (yieldToGame != webCompanion) { WebUiCompanion(yieldToGame); o["mode"] = "home"; }
                view.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(o));
            }
            catch (Exception) { }
        }


        // An engine process can compile shaders with no game window yet.
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        long webCinematicStart = -1;
        bool webCinematicSawGame, webCinematicSkip;

        // Standalone local file: launcher.ini and logs can be included in exported reports.
        bool webAliasLoaded;
        string webAliasLocal;
        string WebUiAliasPath() { return Path.Combine(Path.GetDirectoryName(settingsFile), "borne-identite.locale"); }

        string WebUiAliasRead()
        {
            if (webAliasLoaded) return webAliasLocal;
            try
            {
                string path = WebUiAliasPath();
                webAliasLocal = File.Exists(path) ? (File.ReadLines(path).FirstOrDefault() ?? "") : null;
                webAliasLoaded = true;
            }
            catch (Exception) { }
            return webAliasLocal;
        }
        bool WebUiAliasWrite(string raw)
        {
            if (raw == null || raw.Length > 128 ||
                System.Text.RegularExpressions.Regex.IsMatch(raw, @"[\r\n\p{C}]")) return false;
            string name;
            try { name = raw.Trim().Normalize(); } catch (ArgumentException) { return false; }
            if (name.Length > 24 || (name.Length > 0 &&
                (!System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[\p{L}\p{M}\p{N} _.'’\-]+\z") ||
                 !System.Text.RegularExpressions.Regex.IsMatch(name, @"[\p{L}\p{N}]")))) return false;
            try
            {
                lock (settingsLock)
                {
                    string path = WebUiAliasPath();
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    WriteLinesAtomic(path, new[] { name });
                    webAliasLocal = name; webAliasLoaded = true;
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        const int WarpUnknown = 0, WarpWarming = 1, WarpReady = 2;
        volatile string webCinematicLog;
        long webCinematicLogLength = -1;
        int webCinematicPhase, webCinematicPending = -1, webCinematicDraws = -1;
        bool webCinematicPinned, webCinematicPreviousTopMost;
        [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")] static extern IntPtr WebUiForegroundWindow();
        [DllImport("user32.dll", EntryPoint = "GetWindowThreadProcessId")] static extern uint WebUiWindowThread(IntPtr hwnd, out uint pid);

        static bool WebUiShouldHandoff(bool visible, long elapsed, bool skip, int phase)
        {
            if (!visible) return false;
            if (skip) return true;
            if (phase == WarpWarming) return false;
            return elapsed >= (phase == WarpUnknown ? 18000 : 9500);
        }

        static int WebUiCinematicParse(string text)
        {
            int draws, pending;
            return WebUiCinematicSample(text, out draws, out pending);
        }

        static int WebUiCinematicSample(string text, out int draws, out int pending)
        {
            draws = pending = -1;
            var samples = System.Text.RegularExpressions.Regex.Matches(text ?? "",
                @"(\d+)\s+draws/frame;[^\r\n]*\((\d+)\s+being made\)");
            if (samples.Count > 0)
            {
                var m = samples[samples.Count - 1];

                if (int.TryParse(m.Groups[1].Value, out draws) && int.TryParse(m.Groups[2].Value, out pending))
                    return pending > 0 && draws <= 24 ? WarpWarming : WarpReady;
            }
            return text != null && text.IndexOf("startup preload", StringComparison.OrdinalIgnoreCase) >= 0 ? WarpWarming : WarpUnknown;
        }

        int WebUiCinematicRead()
        {
            if (!UseLarp) return WarpReady;
            string log = webCinematicLog;
            if (string.IsNullOrEmpty(log)) return WarpUnknown;
            try
            {
                using (var fs = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long len = fs.Length;
                    if (len == webCinematicLogLength) return webCinematicPhase;
                    fs.Position = Math.Max(0, len - 65536);
                    using (var sr = new StreamReader(fs)) {
                        int draws, pending;
                        int phase = WebUiCinematicSample(sr.ReadToEnd(), out draws, out pending);
                        if (pending >= 0) { webCinematicDraws = draws; webCinematicPending = pending; }
                        if (phase != WarpUnknown) webCinematicPhase = phase;
                    }
                    webCinematicLogLength = len;
                }
            }
            catch (Exception) { }
            return webCinematicPhase;
        }

        void WebUiCinematicPin(bool pin)
        {
            if (pin == webCinematicPinned) return;
            if (pin) { webCinematicPreviousTopMost = TopMost; TopMost = true; }
            else TopMost = webCinematicPreviousTopMost;
            webCinematicPinned = pin;
        }

        void WebUiCinematicRestore()
        {
            WebUiCinematicPin(false);
            webCinematicStart = -1;
            webCinematicLog = null;
        }

        void WebUiCinematicKeepFront(IntPtr gameWindow)
        {
            if (webCinematicSkip) { WebUiCinematicPin(false); return; }
            var front = WebUiForegroundWindow();
            if (front == IntPtr.Zero) return;
            uint frontPid = 0, oursPid = 0, gamePid = 0;
            WebUiWindowThread(front, out frontPid);
            WebUiWindowThread(Handle, out oursPid);
            if (gameWindow != IntPtr.Zero) WebUiWindowThread(gameWindow, out gamePid);
            WebUiCinematicPin(frontPid != 0 && (frontPid == oursPid || frontPid == gamePid));
        }
        IntPtr WebUiGameWindow()
        {
            string processName = UseLarp ? LarpProc : UseMandy ? "leonida" : UseVamd ? VamdExeName : "victory";
            var processes = System.Diagnostics.Process.GetProcessesByName(processName);
            try
            {
                foreach (var proc in processes)
                {
                    try
                    {
                        IntPtr hwnd = proc.MainWindowHandle;
                        if (hwnd != IntPtr.Zero && IsWindowVisible(hwnd)) return hwnd;
                    }
                    catch (Exception) { }
                }
                return IntPtr.Zero;
            }
            finally { foreach (var proc in processes) proc.Dispose(); }
        }

        // La fenêtre du lanceur reste réduite pendant la partie ; les jauges sont facultatives.
        FormWindowState webSavedWindowState;
        void WebUiCompanion(bool on)
        {
            webCompanion = on;
            if (on)
            {
                webSavedWindowState = WindowState;
                WindowState = FormWindowState.Minimized;
            }
            else
            {
                WindowState = webSavedWindowState == FormWindowState.Minimized ? FormWindowState.Normal : webSavedWindowState;
            }
        }

        // ---------------------------------------------------------------- ordres de la page
        void WebUiMessage(string json)
        {
            var m = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            string act = m.ContainsKey("act") ? m["act"] as string : null;
            if (act == "ready") WebUiPush();
            else if (act == "play")
            {
                object cinematic;
                if (m.TryGetValue("cinematic", out cinematic) && cinematic is bool && (bool)cinematic
                    && VeiReady && !busyNow && State() == GameState.None && (!UseLarp || LarpInstalled))
                {
                    webCinematicStart = (uint)Environment.TickCount;
                    webCinematicSawGame = false; webCinematicSkip = false;
                    webCinematicLog = null; webCinematicLogLength = -1; webCinematicPhase = WarpUnknown; webCinematicPending = webCinematicDraws = -1;
                    WebUiCinematicPin(true);
                }
                LeoKey(Keys.Enter);
            }
            else if (act == "play-skip" && webCinematicStart >= 0) { webCinematicSkip = true; WebUiCinematicPin(false); WebUiPush(); }
            else if (act == "stop") StopGameCleanly();
            else if (act == "warp-alias-save")
            {
                bool saved = WebUiAliasWrite(WebUiStr(m, "value"));
                WebUiPost(new Dictionary<string, object> { { "warpAliasResult", new { value = WebUiAliasRead() ?? "", error = saved ? null : "Nom invalide ou enregistrement impossible. Réessaie." } } });
                WebUiPush();
            }
            else if (act == "guide-done") { WriteSetting("guide_web_v1", "1"); SaveSettings(); }
            else if (act == "power") { try { RunWait("powercfg", "/overlaysetactive ded574b5-45a0-4f42-8737-46345c09c238", false); } catch (Exception) { } Refresh2(); WebUiPush(); }
            else if (act == "chip") WebUiChip(m.ContainsKey("chip") ? m["chip"] as string : "", m.ContainsKey("dir") && Convert.ToInt32(m["dir"]) < 0 ? -1 : 1);
            else if (act == "legacy") WebUiLegacy(WebUiStr(m, "page") ?? "", WebUiStr(m, "tab") ?? "");
            else if (act == "index") WebUiIndex();
            else if (act == "settings") WebUiSettings(null);
            else if (act == "set") WebUiSet(WebUiStr(m, "key"), WebUiStr(m, "value"));
            else if (act == "money") WebUiMoney(m.ContainsKey("amount") && m["amount"] != null ? Convert.ToInt64(m["amount"]) : 0);
            else if (act == "garage") WebUiGarage(m.ContainsKey("n") && m["n"] != null ? Convert.ToInt32(m["n"]) : -1);
            else if (act == "garage-photo") WebUiGaragePhoto(WebUiStr(m, "id"));
            else if (act == "hw") WebUiHardware();
            else if (act == "profiles") WebUiProfiles();
            else if (act == "profile-save") { if (UseLarp && LarpInstalled && State() == GameState.None) ProfileSave(); WebUiProfiles(); }
            else if (act == "profile-load" || act == "profile-delete") WebUiProfileAction(WebUiStr(m, "name"), act == "profile-delete");
            else if (act == "pocket") WebUiPocket();
            else if (act == "pocket-install") { if (!hasNvidia) PocketInstall(); WebUiPocket(); }
            else if (act == "pocket-toggle") { if (!hasNvidia && PocketInstalled && State() == GameState.None) { WriteSetting("pocket_ios", PocketOn ? "0" : "1"); SaveSettings(); } WebUiPocket(); }
            else if (act == "pocket-create") { if (!hasNvidia && State() == GameState.None) PocketCreateVm(); WebUiPocket(); }
            else if (act == "pocket-select") { if (!hasNvidia && State() == GameState.None) PocketPickVm(); WebUiPocket(); }
            else if (act == "pocket-add") { if (!hasNvidia && State() == GameState.None) PocketAddIpa(); }
            else if (act == "pocket-remove") { if (!hasNvidia && State() == GameState.None) PocketRemoveIpa(); }
            else if (act == "pocket-address") { if (!hasNvidia) PocketCopyGarage(); }
            else if (act == "benchmark") WebUiBenchmark();
            else if (act == "all-options") WebUiAllOptions(m.ContainsKey("section") ? Convert.ToInt32(m["section"]) : 0);
            else if (act == "option-change") WebUiOptionChange(m);
            else if (act == "privacy") WebUiPrivacy();
            else if (act == "privacy-auto-on" || act == "privacy-auto-off") { WriteSetting("report_auto2", act == "privacy-auto-on" ? "1" : "0"); SaveSettings(); WebUiPrivacy(); }
            else if (act == "privacy-logs-on" || act == "privacy-logs-off") { WriteSetting("share_logs", act == "privacy-logs-on" ? "1" : "0"); WriteSetting("share_logs_v", "3"); SaveSettings(); WebUiPrivacy(); }
            else if (act == "save-restore") { if (State() == GameState.None) RestoreBackup(); }
            else if (act == "backups-open") OpenFolder(SaveBackups);
            else if (act == "engine-folder") OpenFolder(LarpDir);
            else if (act == "engine-logs") OpenFolder(LarpLogs);
            else if (act == "shader-folder") OpenFolder(Path.Combine(LarpDir, "cache"));
            else if (act == "engine-diagnostic") LarpLaunchFileOpen();
            else if (act == "engine-verify") LarpVerify();
            else if (act == "engine-dll") LarpDllCheck();
            else if (act == "game-menu-key") { if (State() == GameState.None) MenuKeyAsk(); }
            else if (act == "auto-config") { if (State() == GameState.None) LarpAutoConfigure(); }
            else if (act == "first-wizard") { if (State() == GameState.None) LarpWizard(); }
            else if (act == "save-export") { if (State() == GameState.None) ExportSave(); }
            else if (act == "save-import") { if (State() == GameState.None) ImportSave(); }
            else if (act == "save-open") { try { Directory.CreateDirectory(SavesDir); System.Diagnostics.Process.Start("explorer.exe", "\"" + SavesDir + "\""); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Leonida Nights"); } }
            else if (act == "profile-copy") { if (UseLarp && LarpInstalled) ShareCodeCopy(); }
            else if (act == "profile-paste") { if (UseLarp && LarpInstalled && State() == GameState.None) ShareCodePaste(); }
            else if (act == "report-problem") { if (AutoReportOk) ReportProblemNow(); else ReportToGithub(); }
            else if (act == "report-hardware") ReportHardware();
            else if (act == "report-summary") MachineSummaryCopy();
            else if (act == "oldui") WebUiOldUi();
        }

        static string WebUiStr(Dictionary<string, object> m, string key) { object v; return m.TryGetValue(key, out v) ? v as string : null; }

        void WebUiPost(Dictionary<string, object> o)
        {
            var view = webView as Microsoft.Web.WebView2.WinForms.WebView2;
            if (view == null || view.CoreWebView2 == null || IsDisposed) return;
            try { view.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer().Serialize(o)); } catch (Exception) { }
        }

        void WebUiAllOptions(int section)
        {
            if (section < 0 || section > 12) return;
            var rows = new List<Dictionary<string, object>>();
            foreach (var o in VeiOpts(section))
            {
                var d = new Dictionary<string, object>();
                d["title"] = o.Title ?? ""; d["desc"] = o.Desc ?? ""; d["kind"] = o.Kind ?? "";
                if (o.Labels != null) d["labels"] = o.Labels;
                if (o.Cur != null) try { d["current"] = o.Cur(); } catch (Exception) { }
                if (o.On != null) try { d["on"] = o.On(); } catch (Exception) { }
                if (o.Val != null) try { d["value"] = o.Val(); } catch (Exception) { }
                if (o.Frac != null) try { d["fraction"] = o.Frac(); } catch (Exception) { }
                d["action"] = o.BtnText ?? "Ouvrir";
                if (o.Off != null && o.Labels != null) d["disabled"] = Enumerable.Range(0, o.Labels.Length).Select(i => o.Off(i)).ToArray();
                rows.Add(d);
            }
            var result = new Dictionary<string, object>(); result["section"] = section; result["rows"] = rows;
            var output = new Dictionary<string, object>(); output["allOptions"] = result; WebUiPost(output);
        }

        void WebUiOptionChange(Dictionary<string, object> m)
        {
            int section = m.ContainsKey("section") ? Convert.ToInt32(m["section"]) : -1;
            int index = m.ContainsKey("index") ? Convert.ToInt32(m["index"]) : -1;
            if (section < 0 || section > 12 || State() != GameState.None) return;
            var rows = VeiOpts(section); if (index < 0 || index >= rows.Count) return;
            var o = rows[index]; if (WebUiStr(m, "title") != o.Title) { WebUiAllOptions(section); return; }
            if (o.Pick != null && o.Labels != null && m.ContainsKey("choice"))
            {
                int choice = Convert.ToInt32(m["choice"]);
                if (choice >= 0 && choice < o.Labels.Length && (o.Off == null || !o.Off(choice))) o.Pick(choice);
            }
            else if (o.Set != null && o.On != null) o.Set(!o.On());
            else if (o.Click != null) o.Click();
            WebUiAllOptions(section); WebUiPush();
        }

        void WebUiPrivacy()
        {
            var p = new Dictionary<string, object>(); p["auto"] = AutoReportOk; p["logs"] = SessionLogsOn;
            var o = new Dictionary<string, object>(); o["privacy"] = p; WebUiPost(o);
        }

        void WebUiProfiles()
        {
            var o = new Dictionary<string, object>();
            o["profiles"] = ProfilesRead().Select(p => p[0]).ToArray(); WebUiPost(o);
        }

        void WebUiProfileAction(string name, bool delete)
        {
            if (string.IsNullOrEmpty(name)) return;
            var list = ProfilesRead(); var profile = list.FirstOrDefault(p => p[0] == name);
            if (profile == null) { WebUiProfiles(); return; }
            if (delete)
            {
                if (MessageBox.Show(this, T("Supprimer ce profil : ", "Delete this profile: ") + name + " ?", "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                { list.RemoveAll(p => p[0] == name); ProfilesWrite(list); }
            }
            else if (UseLarp && LarpInstalled && State() == GameState.None) ApplyAskSettings(ParseSettingsText(profile[1]), name);
            WebUiProfiles(); WebUiSettings(null); WebUiPush();
        }

        void WebUiPocket()
        {
            var p = new Dictionary<string, object>();
            p["compatible"] = !hasNvidia; p["installed"] = PocketInstalled; p["enabled"] = PocketOn;
            p["ready"] = PocketVm() != null; p["busy"] = PocketMakeBusy(); p["status"] = PocketMakeStatus() ?? "";
            var o = new Dictionary<string, object>(); o["pocket"] = p; WebUiPost(o);
        }

        bool webBenchmarkBusy;
        void WebUiBenchmark()
        {
            if (webBenchmarkBusy || State() != GameState.None) return;
            webBenchmarkBusy = true;
            new System.Threading.Thread(() => {
                PcTest.Result result = null; string error = null;
                try { result = PcTest.Run(); } catch (Exception ex) { error = ex.Message; }
                try { BeginInvoke(new Action(() => {
                    webBenchmarkBusy = false; var d = new Dictionary<string, object>();
                    if (result != null) { d["score"] = result.Score; d["single"] = result.Single; d["multi"] = result.Multi; d["copy"] = result.Copy; }
                    else d["error"] = error ?? "Test impossible.";
                    var o = new Dictionary<string, object>(); o["benchmark"] = d; WebUiPost(o);
                })); } catch (Exception) { }
            }) { IsBackground = true }.Start();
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
            for (int i = 0; i < RemoteOrders.Length; i++)
            {
                var car = GaragePhotoId(RemoteOrders[i][1]);
                orders.Add(new Dictionary<string, object> { { "n", i }, { "t", RemoteOrders[i][0] }, { "car", RemoteOrders[i][1].StartsWith("car ", StringComparison.Ordinal) }, { "photoId", car } });
            }
            var g = new Dictionary<string, object>();
            g["state"] = st == null ? "closed" : ready ? "ready" : "wait"; g["orders"] = orders;
            o["garage"] = g;
            WebUiPost(o);
        }

        static readonly string[] GaragePhotoIds = { "tempesta", "itali-rsx", "emerus", "furia", "banshee", "coquette", "elegy-90", "dominator" };
        static string GaragePhotoId(string command)
        {
            int n;
            if (command == null || !command.StartsWith("car ", StringComparison.Ordinal) || !int.TryParse(command.Substring(4), out n) || n < 0 || n >= GaragePhotoIds.Length) return null;
            return GaragePhotoIds[n];
        }

        static string GaragePhotoRead(string dataHome, string id)
        {
            if (Array.IndexOf(GaragePhotoIds, id) < 0) return null;
            var folder = new DirectoryInfo(Path.Combine(dataHome, "garage-photos"));
            try
            {
                if (!folder.Exists || (folder.Attributes & FileAttributes.ReparsePoint) != 0) return null;
                foreach (string extension in new[] { ".jpg", ".jpeg", ".png", ".webp" })
                {
                    var file = new FileInfo(Path.Combine(folder.FullName, id + extension));
                    if (!file.Exists || file.Length < 16 || file.Length > 1200000 || (file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    byte[] data = File.ReadAllBytes(file.FullName);
                    if (data.Length < 16 || data.Length > 1200000) continue;
                    bool jpeg = data[0] == 255 && data[1] == 216 && data[2] == 255;
                    bool png = data[0] == 137 && data[1] == 80 && data[2] == 78 && data[3] == 71 && data[4] == 13 && data[5] == 10 && data[6] == 26 && data[7] == 10;
                    bool webp = System.Text.Encoding.ASCII.GetString(data, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(data, 8, 4) == "WEBP";
                    string mime = (extension == ".jpg" || extension == ".jpeg") && jpeg ? "jpeg" : extension == ".png" && png ? "png" : extension == ".webp" && webp ? "webp" : null;
                    if (mime != null) return "data:image/" + mime + ";base64," + Convert.ToBase64String(data);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        void WebUiGaragePhoto(string id)
        {
            if (Array.IndexOf(GaragePhotoIds, id) < 0) return;
            WebUiPost(new Dictionary<string, object> { { "garagePhoto", new Dictionary<string, object> { { "id", id }, { "src", GaragePhotoRead(Program.DataHome, id) } } } });
        }

        void WebUiMoney(long amount)
        {
            var st = GarageStatus();
            bool ready = st != null && st.Length > 0 && st[0].Trim() == "pret=1";
            bool available = ready && st.Any(l => l.Contains("argent=1"));
            if (amount != 0 && available && VeiCashSteps.Contains(amount)) GarageSend("money " + amount);
            string accounts = st == null ? null : st.Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("comptes="));
            long[] balances = accounts == null ? new long[0] : accounts.Substring(8).Split(';').Select(v => { long n; return long.TryParse(v, out n) && n >= 0 ? n : -1; }).ToArray();
            var money = new Dictionary<string, object>();
            money["state"] = st == null ? "closed" : ready ? "ready" : "wait";
            money["available"] = available; money["balances"] = balances.Length == 3 && balances.All(v => v >= 0) ? balances : new long[0];
            var o = new Dictionary<string, object>(); o["money"] = money;
            if (amount != 0) o["toast"] = available && VeiCashSteps.Contains(amount) ? "Demande envoyée au mod." : "La commande n’est pas disponible.";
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
            if (webTick != null) webTick.Stop(); WebUiCinematicRestore();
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
            foreach (var f in LarpFields.Take(200)) items.Add(new Dictionary<string, object> { { "t", f[1] }, { "g", "" }, { "k", f[0] } });
            for (int section = 0; section < 13; section++)
            {
                foreach (var row in VeiOpts(section))
                {
                    if (string.IsNullOrWhiteSpace(row.Title)) continue;
                    items.Add(new Dictionary<string, object> { { "t", row.Title }, { "g", "Toutes les options" }, { "section", section } });
                }
            }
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
