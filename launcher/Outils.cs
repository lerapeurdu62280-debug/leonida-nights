// Leonida Nights : le menu « Outils » (touche T), la surveillance du jeu (FPS, mémoire de la carte, shaders), la mesure
// de 2 minutes, la vérification de LARP, son canal et sa nouvelle version, les profils signés du configurateur,
// le retour à la version précédente du lanceur et le lancement automatique.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    class LarpRelease { public string Tag, Asset, Url, SumsUrl, Body; public bool Pre; }

    class LarpProfile
    {
        public string Gpu, Note; public double VramMin, VramMax = 1000;
        public List<string[]> Set = new List<string[]>();
    }

    partial class LauncherForm
    {
        // ---------------------------------------------------------------- version et canal de LARP
        // « recent » : la plus récente (candidates comprises) ; « stable » : une version stable seulement (sur Radeon, le build amd est toujours en test).
        string LarpChannel { get { return ReadSetting("larp_channel") == "stable" ? "stable" : "recent"; } }

        static Version TagVersion(string tag)
        {
            var m = Regex.Match(tag ?? "", @"\d+(\.\d+)+");
            Version v;
            return m.Success && Version.TryParse(m.Value, out v) ? v : new Version(0, 0);
        }

        // LARP AMD : le build « larp-amd » d'iceboerg00 (CNF), une version figée avec son SHA-256, prise sur le miroir git.gtahub.st
        // (GitHub bloque ses dépôts, HTTP 451, et celui de LarpCity aussi). Nouvelle version = nouvelles constantes + nouveau lanceur.
        public const string LarpAmdTag = "amd-4.7.4", LarpAmdSha = "1772b62d63a89a7c2e8fe85d65cc4e100f298ec2b8088d387006bc4c9e9ed1f8";
        static LarpRelease LarpAmdRelease()
        {
            return new LarpRelease { Tag = LarpAmdTag, Asset = "larp-amd-4.7.4.zip", Body = "",
                Url = "https://git.gtahub.st/github/iceboerg00--larp-amd/releases/download/" + LarpAmdTag + "/larp-amd-4.7.4.zip" };
        }

        static LarpRelease LarpFindRelease(WebClient web, bool amdOnly, string channel)
        {
            if (amdOnly) return LarpAmdRelease();
            var releases = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }
                .DeserializeObject(web.DownloadString("https://api.github.com/repos/larpcity/larp/releases?per_page=30")) as object[];
            LarpRelease best = null;
            foreach (Dictionary<string, object> r in releases ?? new object[0])
            {
                if (r.ContainsKey("draft") && r["draft"] is bool && (bool)r["draft"]) continue;
                bool pre = r.ContainsKey("prerelease") && r["prerelease"] is bool && (bool)r["prerelease"];
                if (pre && !amdOnly && channel == "stable") continue;
                string asset = null, assetUrl = null, sums = null;
                foreach (Dictionary<string, object> a in (object[])r["assets"])
                {
                    string n = (string)a["name"];
                    if (n == "sha256.txt") sums = (string)a["browser_download_url"];
                    if (!n.EndsWith("FULL.zip") || n.IndexOf("windows", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    bool isAmd = n.IndexOf("amd", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (isAmd != amdOnly) continue;
                    asset = n; assetUrl = (string)a["browser_download_url"];
                }
                if (asset == null) continue;
                var cand = new LarpRelease { Tag = (string)r["tag_name"], Asset = asset, Url = assetUrl, SumsUrl = sums, Pre = pre, Body = r.ContainsKey("body") ? r["body"] as string : "" };
                // La plus haute version ; à version égale, une stable passe devant une candidate, la plus récemment publiée devant l'autre.
                int c = best == null ? 1 : TagVersion(cand.Tag).CompareTo(TagVersion(best.Tag));
                if (best == null || c > 0 || (c == 0 && best.Pre && !cand.Pre)) best = cand;
            }
            return best;
        }

        // VODKA vient en un seul paquet que nous publions (VODKA de skuza + ses composants officiels, scripts\vodka-pack.ps1) :
        // rien à lancer chez le joueur, et l'empreinte est figée ici, dans le lanceur signé. Nouvelle version = nouveau paquet + lanceur.
        public const string VodkaTag = "v0.7.5", VodkaPackSha = "9dcb5b3a2855edc0cdc0b48e7d600ae851b23eade15dc9ab432cb3d855186927";
        // SHA-256 de bin\vodka.exe dans ce paquet : le seul exe que le lanceur élève (droits administrateur), après contrôle de cette empreinte.
        public const string VodkaExeSha = "515e2af1bbc04fd883da3e09d1caddbeea08d98d00512f2847443d778a55262d";
        // VODKA sur Radeon : le zip officiel de skuza, tel quel (nous ne l'hébergeons pas), empreinte figée ici.
        public const string VodkaRdnaTag = "v0.7.5", VodkaRdnaSha = "7470b853d01d175240aa90221274b3f174489d6c28a905cfe10da053b3536607";
        static LarpRelease VodkaRdnaRelease()
        {
            return new LarpRelease { Tag = VodkaRdnaTag, Asset = "vodka-win64.zip", Body = "", Url = "https://github.com/skuza-oss/vodka/releases/download/" + VodkaRdnaTag + "/vodka-win64.zip" };
        }
        static LarpRelease VodkaFindRelease(WebClient web)
        {
            return new LarpRelease { Tag = VodkaTag, Asset = "vodka-pack.zip", Body = "",
                Url = "https://github.com/lerapeurdu62280-debug/leonida-nights/releases/download/vodka-" + VodkaTag + "/vodka-pack.zip" };
        }

        string LarpInstalledTag()
        {
            try
            {
                var f = Path.Combine(LarpDir, "BUILD.txt");
                if (File.Exists(f)) { var m = Regex.Match(File.ReadLines(f).First(), @"(v|amd-)\d+(\.\d+)+[\w.\-]*"); if (m.Success) return m.Value; }
            }
            catch (Exception) { }
            return "";
        }

        static string LarpExcerpt(string body, int max)
        {
            if (string.IsNullOrEmpty(body)) return "";
            var lines = body.Replace("\r", "").Split('\n').Select(l => l.Trim().Replace("**", "").Replace("`", "")).Where(l => l.Length > 0 && !l.StartsWith(">") && !l.StartsWith("#")).Take(8);
            var s = string.Join("\n", lines.ToArray());
            return s.Length > max ? s.Substring(0, max) + "…" : s;
        }

        string larpNewTag, larpNewBody;

        string LarpNewsText()
        {
            if (larpNewTag == null) return "";
            var ex = LarpExcerpt(larpNewBody, 600);
            return "\n\n" + T("Nouveautés ", "What's new in ") + larpNewTag + (ex.Length > 0 ? " :\n" + ex : "");
        }

        // Une version plus récente que celle installée, pour ce canal : le bouton Installer s'allume (une question à GitHub toutes les 30 minutes).
        void LarpCheckNew()
        {
            try
            {
                if (!UseLarp || !LarpInstalled || UseVodka) { Post(() => { larpNewTag = null; }); return; } // VODKA se met à jour tout seul (VodkaAutoUpdate)
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                string inst = LarpInstalledTag(), tag = null, body = null;
                using (var web = new WebClient())
                {
                    web.Headers["User-Agent"] = "Leonida-Nights-launcher";
                    var rel = UseVodka ? VodkaFindRelease(web) : LarpFindRelease(web, hasRadeon && !hasNvidia, LarpChannel);
                    if (rel != null && inst.Length > 0 && rel.Tag != inst)
                    {
                        int c = TagVersion(rel.Tag).CompareTo(TagVersion(inst));
                        if (c > 0 || (c == 0 && !rel.Pre && inst.Contains("-"))) { tag = rel.Tag; body = rel.Body; }
                    }
                }
                Post(() => { larpNewTag = tag; larpNewBody = body; if (leoPlay != null) leoPlay.Invalidate(); });
            }
            catch (Exception) { }
        }

        // ---------------------------------------------------------------- surveillance du jeu
        Timer larpMon;
        DateTime larpNewAt = DateTime.MinValue;
        string larpLogPath, larpLive;
        long larpLogPos;
        double larpFps;
        int larpMemPct, larpMemHigh, larpShaders, larpShadersPrev, larpTick;
        DateTime larpShadersAt = DateTime.MinValue;
        bool larpMemAlerted;

        int LarpShaderCount()
        {
            try { var d = Path.Combine(LarpDir, "cache", "shaders"); return Directory.Exists(d) ? Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).Count() : 0; }
            catch (Exception) { return 0; }
        }

        bool LarpGameUp()
        {
            var p = gameProc;
            try { return p != null && !p.HasExited; } catch (Exception) { return false; }
        }

        void StartLarpMonitor()
        {
            LarpProfilesLoad(false);
            StartLiveTiles(); FanRestore(); ExtrasStartup();
            larpMon = new Timer { Interval = 10000 };
            larpMon.Tick += (s, e) =>
            {
                if (!UseLarp) return;
                if (!LarpGameUp())
                {
                    if (essaiOn) EssaiAbort(); else if (testOn) { testOn = false; Log(T("Test de 2 minutes interrompu : le jeu s'est fermé avant la fin.", "2-minute test stopped: the game closed before the end.")); }
                    if (larpLive != null) { larpLive = null; larpMemHigh = 0; larpMemAlerted = false; larpLogPath = null; larpFps = 0; larpPipeMaking = 0; larpPipeMissing = 0; pipePrep = false; if (leoPlay != null) leoPlay.Invalidate(); }
                    if ((DateTime.Now - larpNewAt).TotalMinutes >= 30) { larpNewAt = DateTime.Now; System.Threading.ThreadPool.QueueUserWorkItem(_ => LarpCheckNew()); }
                    return;
                }
                System.Threading.ThreadPool.QueueUserWorkItem(_ => LarpSample());
            };
            larpMon.Start();
            larpNewAt = DateTime.Now;
            System.Threading.ThreadPool.QueueUserWorkItem(_ => { LarpCheckNew(); LarpProfilesLoad(true); });
        }

        // Lit ce que le journal du jeu a écrit depuis la dernière fois : images par seconde et mémoire de la carte.
        void LarpSample()
        {
            try
            {
                var dir = new DirectoryInfo(LarpLogs);
                var file = dir.Exists ? dir.GetFiles("play-*.log").OrderByDescending(f => f.LastWriteTime).FirstOrDefault() : null;
                if (file == null) return;
                if (file.FullName != larpLogPath) { larpLogPath = file.FullName; larpLogPos = 0; larpMemHigh = 0; larpMemAlerted = false; }
                string text;
                using (var fs = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long len = fs.Length;
                    if (larpLogPos > len) larpLogPos = 0;
                    long from = Math.Max(larpLogPos, len - (2 << 20));
                    fs.Seek(from, SeekOrigin.Begin);
                    var buf = new byte[len - from];
                    int n = fs.Read(buf, 0, buf.Length);
                    text = Encoding.UTF8.GetString(buf, 0, n);
                    larpLogPos = from + n;
                }
                // Jamais une ligne coupée : le reste attend le prochain passage.
                int nl = text.LastIndexOf('\n');
                if (nl < 0) { larpLogPos -= Encoding.UTF8.GetByteCount(text); text = ""; }
                else if (nl < text.Length - 1) { larpLogPos -= Encoding.UTF8.GetByteCount(text.Substring(nl + 1)); text = text.Substring(0, nl + 1); }
                text = Regex.Replace(text, "\u001b\\[[0-9;]*m", "");
                var fps = new List<double>(); var mem = new List<double>();
                foreach (Match m in Regex.Matches(text, @"(\d+(?:\.\d+)?) fps, ")) fps.Add(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
                foreach (Match m in Regex.Matches(text, @"own in use (\d+) MB of a budget of (\d+) MB"))
                {
                    double b = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    if (b > 0) mem.Add(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 100.0 / b);
                }
                foreach (Match m in Regex.Matches(text, @"\((\d+) being made\)")) larpPipeMaking = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                foreach (Match m in Regex.Matches(text, @"(\d+) without a host pipeline")) larpPipeMissing = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                int shaders = -1;
                if (larpTick++ % 3 == 0) shaders = LarpShaderCount();
                // La taille de l'image que le jeu calcule (sortie de l'upscaler) et celle de la fenêtre, lues dans le journal.
                string outSize = null;
                var mu = Regex.Matches(text, @"max_upscale=(\d+)x(\d+)");
                if (mu.Count > 0) outSize = mu[mu.Count - 1].Groups[1].Value + "x" + mu[mu.Count - 1].Groups[2].Value;
                Post(() => { if (outSize != null) LarpCheckOutput(outSize); LarpSampleDone(fps, mem, shaders); PipelineWatch(); });
            }
            catch (Exception) { }
        }

        void LarpSampleDone(List<double> fps, List<double> mem, int shaders)
        {
            if (fps.Count > 0) larpFps = fps[fps.Count - 1];
            if (mem.Count > 0) larpMemPct = (int)Math.Round(mem[mem.Count - 1]);
            foreach (var m in mem) larpMemHigh = m >= 95 ? larpMemHigh + 1 : 0;
            // 6 relevés de suite (environ 30 secondes) au-dessus de 95 % : la carte déborde, les FPS chutent.
            if (larpMemHigh >= 6 && !larpMemAlerted)
            {
                larpMemAlerted = true;
                Log(T("La mémoire de la carte est pleine (", "The card's memory is full (") + larpMemPct + T(" %) : les FPS chutent. Après la partie, baisse « Détail des textures » (Options) ou lance Auto (A).", "%): FPS drop. After the game, lower \"Texture detail\" (Options) or run Auto (A)."));
            }
            string shadersText = null;
            if (shaders >= 0)
            {
                double mins = larpShadersAt == DateTime.MinValue ? 0 : (DateTime.Now - larpShadersAt).TotalMinutes;
                if (larpShadersAt != DateTime.MinValue && shaders - larpShadersPrev >= 10 && mins > 0)
                    shadersText = T("Shaders : ", "Shaders: ") + shaders.ToString("N0", CultureInfo.CurrentCulture) + " · +" + (int)((shaders - larpShadersPrev) / mins) + "/min";
                larpShaders = shaders; larpShadersPrev = shaders; larpShadersAt = DateTime.Now;
                larpShadersLine = shadersText;
            }
            TestFeed(fps, mem);
            var parts = new List<string>();
            if (larpShadersLine != null) parts.Add(larpShadersLine);
            if (larpFps > 0) parts.Add(string.Format(CultureInfo.InvariantCulture, "{0:0} FPS", larpFps));
            if (larpMemPct > 0) parts.Add(T("carte ", "card ") + larpMemPct + " %");
            if (testOn) parts.Add(testStatus());
            larpLive = parts.Count > 0 ? string.Join(" · ", parts.ToArray()) : null;
            if (leoPlay != null) leoPlay.Invalidate();
        }
        string larpShadersLine;

        // ---------------------------------------------------------------- taille de sortie du jeu
        // Vérifié dans le journal de LARP : LARP_RESOLUTION=LxH est pris en compte (« the title's output size this run: … from LARP_RESOLUTION »,
        // la fenêtre et l'image calculée prennent cette taille). Par défaut le jeu garde sa taille enregistrée ; si elle dépasse l'écran,
        // il calcule des pixels qui ne s'affichent pas. On ne change rien sans que le journal l'ait montré.
        string larpScreen;
        string LarpScreenSize()
        {
            if (larpScreen != null) return larpScreen;
            try
            {
                using (var q = new System.Management.ManagementObjectSearcher("SELECT CurrentHorizontalResolution, CurrentVerticalResolution FROM Win32_VideoController WHERE CurrentHorizontalResolution > 0"))
                {
                    long best = 0;
                    foreach (System.Management.ManagementObject o in q.Get())
                    {
                        long w = Convert.ToInt64(o["CurrentHorizontalResolution"]), h = Convert.ToInt64(o["CurrentVerticalResolution"]);
                        if (w * h > best) { best = w * h; larpScreen = w + "x" + h; }
                    }
                }
            }
            catch (Exception) { }
            return larpScreen ?? "";
        }

        static bool SizeOf(string wxh, out int w, out int h)
        {
            w = h = 0;
            var m = Regex.Match(wxh ?? "", @"^(\d+)x(\d+)$");
            return m.Success && int.TryParse(m.Groups[1].Value, out w) && int.TryParse(m.Groups[2].Value, out h);
        }

        void LarpCheckOutput(string outSize)
        {
            int ow, oh, sw, sh;
            if (!SizeOf(outSize, out ow, out oh) || !SizeOf(LarpScreenSize(), out sw, out sh)) return;
            string seen = ReadSetting("larp_oversize");
            if (ow > sw || oh > sh)
            {
                if (seen != outSize + ">" + sw + "x" + sh)
                {
                    WriteSetting("larp_oversize", outSize + ">" + sw + "x" + sh);
                    if (string.IsNullOrEmpty(ReadSetting("larp_resolution"))) { WriteSetting("larp_resolution", sw + "x" + sh); SaveSettings(); Log(T("Taille de sortie réglée sur ton écran (", "Output size set to your screen (") + sw + "x" + sh + T(") dès la prochaine partie. Outils > Taille de sortie pour revenir en arrière.", ") from the next game. Tools > Output size to undo.")); return; }
                    Log(string.Format(T("Le jeu calcule l'image en {0} pour un écran {1}x{2} : des pixels inutiles. Outils > Taille de sortie > Taille de mon écran.", "The game renders at {0} for a {1}x{2} screen: wasted pixels. Tools > Output size > My screen size."), outSize, sw, sh));
                }
            }
            else if (seen != null) WriteSetting("larp_oversize", "");
        }

        // Ce que la page Jouer dit au-dessus du titre : la mémoire pleine pendant le jeu, ou une version de LARP plus récente.
        string LarpExtraWarning()
        {
            if (LarpGameUp() && larpMemAlerted)
                return T("La mémoire de la carte est pleine : les images par seconde chutent. Après la partie, baisse le détail des textures (Options) ou lance Auto (A).", "The card's memory is full: frames per second drop. After the game, lower the texture detail (Options) or run Auto (A).");
            var over = ReadSetting("larp_oversize");
            if (!string.IsNullOrEmpty(over) && !LarpGameUp() && ReadSetting("larp_resolution") == null)
            {
                var pp = over.Split('>');
                return string.Format(T("La dernière partie calculait l'image en {0} pour un écran {1} : des pixels inutiles. Outils > Taille de sortie > Taille de mon écran.", "The last game rendered at {0} for a {1} screen: wasted pixels. Tools > Output size > My screen size."), pp[0], pp.Length > 1 ? pp[1] : "?");
            }
            if (larpNewTag != null && !LarpGameUp())
                return string.Format(T("LARP {0} est disponible (tu as {1}). Appuie sur D pour l'installer : tes sauvegardes et réglages sont gardés.", "LARP {0} is available (you have {1}). Press D to install it: your saves and settings are kept."), larpNewTag, LarpInstalledTag());
            return null;
        }

        // ---------------------------------------------------------------- mesure de 2 minutes
        bool testOn, causeMode;
        int testPhase = 1;
        double causeAvg1;
        string larpResOverride;   // résolution réduite le temps de la 2e mesure (jamais écrite dans les réglages)
        DateTime testFirst = DateTime.MinValue;
        readonly List<double> testFps = new List<double>(), testMem = new List<double>();

        string testStatus()
        {
            string ph = causeMode ? " " + testPhase + "/2" : "";
            if (testFirst == DateTime.MinValue) return T("test" + ph + " : en attente du jeu", "test" + ph + ": waiting for the game");
            double s = (DateTime.Now - testFirst).TotalSeconds;
            return s < 60 ? string.Format(T("test : chauffe {0}/60 s", "test: warm-up {0}/60 s"), (int)s) : string.Format(T("test : mesure {0}/120 s", "test: measuring {0}/120 s"), Math.Min(120, (int)s - 60));
        }

        void LarpTestStart()
        {
            if (!UseLarp || !LarpInstalled) { Log(T("Installe LARP d'abord.", "Install LARP first.")); return; }
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de lancer le test.", "Close the game before starting the test.")); return; }
            if (!playButton.Enabled) { Log(T("Choisis d'abord le dossier du jeu : le bouton Jouer doit être prêt.", "Choose the game folder first: the Play button must be ready.")); return; }
            if (MessageBox.Show(this, T("Le jeu va se lancer. Charge ta partie et joue normalement (conduite, ville) : le test ignore la 1re minute puis mesure 2 minutes les FPS et la mémoire de la carte.\n\nÀ la fin, Leonida Nights te propose les réglages adaptés ; rien n'est changé sans ton accord.\n\nLancer le test ?",
                "The game will start. Load your game and play normally (driving, city): the test skips the first minute, then measures FPS and card memory for 2 minutes.\n\nAt the end Leonida Nights suggests suitable settings; nothing changes without your approval.\n\nStart the test?"),
                T("Test de 2 minutes", "2-minute test"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            testOn = true; testFirst = DateTime.MinValue; testFps.Clear(); testMem.Clear();
            Play();
        }

        void TestFeed(List<double> fps, List<double> mem)
        {
            if (!testOn) return;
            if (testFirst == DateTime.MinValue) { if (fps.Count == 0) return; testFirst = DateTime.Now; }
            double s = (DateTime.Now - testFirst).TotalSeconds;
            if (s < 60) return;
            testFps.AddRange(fps); testMem.AddRange(mem);
            if (s >= 180) { testOn = false; BeginInvoke(new Action(TestReport)); }
        }

        static int StepOf(string[] order, string v) { int i = Array.IndexOf(order, v); return i < 0 ? 0 : i; }

        // Les réglages conseillés d'après la mesure : { clé, valeur }, et la raison en clair.
        List<string[]> LarpTune(double avg, double low, double mem, out string why)
        {
            string[] tex = { "full", "1 level down", "2 levels down" }, mode = { "quality", "balanced", "performance", "ultra performance" };
            string curTex = LarpGet("texture_detail"), curMode = LarpGet("upscaler_mode"), up = LarpGet("upscaler");
            int ti = StepOf(tex, curTex), mi = StepOf(mode, curMode);
            var ch = new List<string[]>();
            if (mem >= 95)
            {
                why = T("La mémoire de la carte est pleine : on allège les textures.", "The card's memory is full: lighter textures.");
                if (ti < 2) ch.Add(new[] { "texture_detail", tex[ti + 1] });
                // Budget : on laisse l'automatique de LARP (forcé bas, il fait perdre la carte : #38, #40) ; on baisse les textures.
                if (ch.Count == 0 && mi < 2) { ch.Add(new[] { "upscaler_mode", mode[mi + 1] }); why += T(" Textures déjà au minimum : on baisse la définition interne (jamais sous Performance).", " Textures already at the minimum: lowering the internal resolution (never below Performance)."); }
            }
            else if (avg < 30)
            {
                why = T("Moins de 30 FPS sans saturation de la mémoire : le calcul de la carte limite, on baisse la définition interne.", "Under 30 FPS without memory saturation: the card's compute is the limit, lowering the internal resolution.");
                if (up == "default" || up == "off") { ch.Add(new[] { "upscaler", "fsr" }); ch.Add(new[] { "upscaler_mode", "balanced" }); }
                else if (mi < 2) ch.Add(new[] { "upscaler_mode", mode[mi + 1] });
                if (LarpGet("frame_generation") != "off") { ch.Add(new[] { "frame_generation", "off" }); why += T(" La génération d'images est coupée : sous 30 vraies images/s elle ajoute du retard et du flou.", " Frame generation off: under 30 real FPS it adds lag and blur."); }
            }
            else if (avg >= 55 && mem < 85)
            {
                why = T("Fluide avec de la marge : on monte la qualité d'un cran.", "Smooth with headroom: one notch more quality.");
                if (mi > 0 && up != "default" && up != "off") ch.Add(new[] { "upscaler_mode", mode[mi - 1] });
                else if (ti > 0 && mem < 80) ch.Add(new[] { "texture_detail", tex[ti - 1] });
            }
            else why = T("Les réglages actuels conviennent à cette machine.", "The current settings suit this machine.");
            return ch;
        }

        // Chercher la cause des FPS bas : deux mesures du même jeu, la 2e avec 4 fois moins de pixels (largeur et hauteur divisées par 2).
        // Si les FPS ne bougent presque pas, la carte n'est pas la limite.
        void LarpCauseStart()
        {
            if (!UseLarp || !LarpInstalled) { Log(T("Installe LARP d'abord.", "Install LARP first.")); return; }
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de lancer la recherche.", "Close the game before starting.")); return; }
            if (!playButton.Enabled) { Log(T("Choisis d'abord le dossier du jeu : le bouton Jouer doit être prêt.", "Choose the game folder first: the Play button must be ready.")); return; }
            if (MessageBox.Show(this, T("Deux mesures de 3 minutes chacune (1 minute de chauffe, 2 minutes mesurées).\n\n1. Le jeu se lance avec tes réglages : charge ta partie et joue normalement.\n2. Le jeu est relancé avec 4 fois moins de pixels : recharge la partie et joue au même endroit.\n\nÀ la fin, Leonida Nights dit si la carte est la limite. Rien n'est changé dans tes réglages.",
                "Two measures of 3 minutes each (1 minute warm-up, 2 minutes measured).\n\n1. The game starts with your settings: load your game and play normally.\n2. The game restarts with 4 times fewer pixels: load the game again and play at the same place.\n\nAt the end Leonida Nights tells whether the card is the limit. Your settings are not changed."),
                T("Chercher la cause des FPS bas", "Find why FPS are low"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            causeMode = true; testPhase = 1; larpResOverride = null;
            testOn = true; testFirst = DateTime.MinValue; testFps.Clear(); testMem.Clear();
            Play();
        }

        void CauseReport()
        {
            if (testFps.Count < 5) { causeMode = false; testPhase = 1; larpResOverride = null; Log(T("Recherche de la cause : pas assez de mesures (le jeu doit tourner en partie, pas au menu).", "Cause search: not enough measures (the game must be in a game, not at the menu).")); return; }
            double avg = testFps.Average();
            if (testPhase == 1)
            {
                causeAvg1 = avg;
                if (MessageBox.Show(this, string.Format(CultureInfo.InvariantCulture, T("Mesure 1 : {0:0.0} FPS.\n\nOn relance le jeu avec 4 fois moins de pixels. Recharge ta partie et joue au même endroit. Continuer ?", "Measure 1: {0:0.0} FPS.\n\nThe game restarts with 4 times fewer pixels. Load your game again and play at the same place. Continue?"), avg),
                    T("Chercher la cause des FPS bas", "Find why FPS are low"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { causeMode = false; return; }
                int w, h;
                if (!SizeOf(LarpScreenSize(), out w, out h)) { w = 1920; h = 1080; }
                larpResOverride = (w / 4 * 2) + "x" + (h / 4 * 2);
                stopNoAsk = true; StopGameCleanly(); stopNoAsk = false;
                new System.Threading.Thread(() =>
                {
                    var until = DateTime.Now.AddSeconds(60);
                    while (DateTime.Now < until && (State() != GameState.None || stoppingGame)) System.Threading.Thread.Sleep(500);
                    Post(() => { testPhase = 2; testFirst = DateTime.MinValue; testFps.Clear(); testMem.Clear(); testOn = true; Play(); });
                }) { IsBackground = true }.Start();
                return;
            }
            double gain = causeAvg1 > 0 ? avg / causeAvg1 : 1;
            larpResOverride = null; causeMode = false; testPhase = 1;
            string verdict = gain < 1.15
                ? T("Les FPS ne changent presque pas avec 4 fois moins de pixels : la carte n'est PAS la limite. Le frein est côté jeu (nombre de commandes de dessin, traduction, processeur). Baisser la définition ou les textures ne servira pas.", "FPS barely change with 4 times fewer pixels: the card is NOT the limit. The bottleneck is the game side (draw calls, translation, CPU). Lowering resolution or textures will not help.")
                : gain < 1.4
                    ? T("Les FPS montent un peu : la carte est en partie la limite. Une définition interne plus basse aide un peu, mais le frein principal est ailleurs.", "FPS rise a little: the card is partly the limit. A lower internal resolution helps a bit, but the main bottleneck is elsewhere.")
                    : T("Les FPS montent nettement : la carte est la limite. Baisse la définition interne (mode de l'upscaler) ou active la génération d'images.", "FPS rise clearly: the card is the limit. Lower the internal resolution (upscaler mode) or turn on frame generation.");
            MessageBox.Show(this, string.Format(CultureInfo.InvariantCulture, T("Mesure 1 (réglages normaux) : {0:0.0} FPS\nMesure 2 (4 fois moins de pixels) : {1:0.0} FPS\nN", "Measure 1 (normal settings): {0:0.0} FPS\nMeasure 2 (4 times fewer pixels): {1:0.0} FPS\nN"), causeAvg1, avg) + verdict
                + T("\nNSeuils indicatifs : moins de +15 % = pas la carte, plus de +40 % = la carte. Tes réglages n'ont pas été modifiés.", "\nNIndicative thresholds: under +15% = not the card, over +40% = the card. Your settings were not changed."),
                T("Chercher la cause des FPS bas", "Find why FPS are low"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void TestReport()
        {
            if (essaiOn) { EssaiReport(); return; }
            if (causeMode) { CauseReport(); return; }
            if (testFps.Count < 5) { Log(T("Test de 2 minutes : pas assez de mesures (le jeu doit tourner en partie, pas au menu).", "2-minute test: not enough measures (the game must be in a game, not at the menu).")); return; }
            var sorted = testFps.OrderBy(x => x).ToList();
            double avg = testFps.Average(), low = sorted[(int)(sorted.Count * 0.05)], mem = testMem.Count > 0 ? testMem.Average() : 0;
            string why;
            var ch = LarpTune(avg, low, mem, out why);
            string lines = string.Format(CultureInfo.InvariantCulture, T("Moyenne : {0:0.0} FPS · creux (5 %) : {1:0.0} FPS · mémoire de la carte : {2:0} %", "Average: {0:0.0} FPS · low (5%): {1:0.0} FPS · card memory: {2:0}%"), avg, low, mem) + "\n\n" + why;
            if (ch.Count == 0) { MessageBox.Show(this, lines, T("Test de 2 minutes", "2-minute test"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            lines += "\n\n" + string.Join("\n", ch.Select(c => " · " + LarpFields.First(f => f[0] == c[0])[1] + " : " + LarpGet(c[0]) + "  →  " + c[1]).ToArray())
                + "\n\n" + T("Appliquer ces réglages ? Le jeu sera fermé proprement d'abord (sauvegardes copiées).", "Apply these settings? The game is closed cleanly first (saves copied).");
            if (MessageBox.Show(this, lines, T("Test de 2 minutes", "2-minute test"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            stopNoAsk = true;
            StopGameCleanly();
            stopNoAsk = false;
            new System.Threading.Thread(() =>
            {
                var until = DateTime.Now.AddSeconds(60);
                while (DateTime.Now < until && (State() != GameState.None || stoppingGame)) System.Threading.Thread.Sleep(500);
                Post(() =>
                {
                    foreach (var c in ch) { try { LarpSet(c[0], c[1]); } catch (Exception ex) { Log("LARP " + c[0] + " : " + ex.Message); } }
                    Log(T("Réglages du test appliqués.", "Test settings applied."));
                    Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
                });
            }) { IsBackground = true }.Start();
        }

        // ---------------------------------------------------------------- vérification de l'installation
        void LarpVerify()
        {
            var lines = new List<string>();
            bool repair = false, shaders = false;
            Action<bool, string> add = (good, text) => lines.Add((good ? "✔  " : "✘  ") + text);
            var exe = new FileInfo(LarpExe);
            bool exeOk = exe.Exists && exe.Length > 500 * 1024;
            add(exeOk, T("Moteur : ", "Engine: ") + (exeOk ? LarpInstalledTag() : T("bin\\" + Path.GetFileName(LarpExe) + " manquant ou incomplet", "bin\\" + Path.GetFileName(LarpExe) + " missing or incomplete")));
            if (!exeOk) repair = true;
            int bin = Directory.Exists(Path.Combine(LarpDir, "bin")) ? Directory.GetFiles(Path.Combine(LarpDir, "bin"), "*", SearchOption.AllDirectories).Length : 0;
            add(bin >= 50, T("Fichiers du moteur : ", "Engine files: ") + bin);
            if (bin < 50) repair = true;
            bool game = File.Exists(Path.Combine(gameBox.Text.Trim(), "game_scarlett_master.exe"));
            add(game, T("Dossier du jeu : ", "Game folder: ") + (game ? gameBox.Text.Trim() : T("game_scarlett_master.exe introuvable", "game_scarlett_master.exe not found")));
            int n = LarpShaderCount();
            add(n >= 1000, T("Cache des shaders : ", "Shader cache: ") + n.ToString("N0", CultureInfo.CurrentCulture) + (n >= 1000 ? "" : T(" (à préparer : lance le jeu une fois)", " (to prepare: start the game once)")));
            if (n < 1000) shaders = true;
            bool data = Directory.Exists(Path.Combine(LarpDataDir, TitleId));
            add(true, T("Sauvegardes : ", "Saves: ") + (data && Directory.Exists(SavesDir) ? Directory.GetFiles(SavesDir, "*", SearchOption.AllDirectories).Length + T(" fichier(s)", " file(s)") : T("aucune pour l'instant", "none yet")));
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(LarpDir)));
                double free = drive.AvailableFreeSpace / 1073741824.0;
                add(free >= 10, T("Espace libre sur ", "Free space on ") + drive.Name + " : " + free.ToString("0") + T(" Go", " GB"));
            }
            catch (Exception) { }
            add(vramGb >= 6, T("Mémoire de la carte : ", "Card memory: ") + vramGb.ToString("0") + T(" Go", " GB") + (vramGb >= 6 ? "" : T(" (juste pour ce jeu)", " (tight for this game)")));
            string msg = string.Join("\n", lines.ToArray());
            if (repair)
            {
                if (MessageBox.Show(this, msg + "\n\n" + T("L'installation est abîmée. Réparer en réinstallant LARP ? Tes sauvegardes, réglages et le cache des shaders sont gardés.", "The install is damaged. Repair by reinstalling LARP? Your saves, settings and shader cache are kept."), T("Vérification de LARP", "LARP check"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) LarpInstall();
                return;
            }
            if (shaders && game)
            {
                if (MessageBox.Show(this, msg + "\n\n" + T("Préparer les shaders maintenant ? (30 à 60 minutes, une seule fois)", "Prepare the shaders now? (30 to 60 minutes, once)"), T("Vérification de LARP", "LARP check"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes && playButton.Enabled) Play();
                return;
            }
            MessageBox.Show(this, msg, T("Vérification de LARP", "LARP check"), MessageBoxButtons.OK, lines.Any(l => l.StartsWith("✘")) ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        // ---------------------------------------------------------------- profils signés du configurateur
        // Un petit fichier signé par la même clé que les mises à jour (profils.json, release « profils ») : les réglages conseillés par
        // carte évoluent avec les rapports reçus, sans nouvelle version du lanceur. Sans lui (ou s'il est refusé) : les paliers intégrés.
        List<LarpProfile> larpProfiles = new List<LarpProfile>();
        string ProfilsFile { get { return Path.Combine(Path.GetDirectoryName(dataRoot), "profils.json"); } }

        void LarpProfilesLoad(bool download)
        {
            try
            {
                string json = ProfilsFile, sig = ProfilsFile + ".sig";
                if (download)
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    string prefix = "https://github.com/" + Updater.Repos[0] + "/releases/download/profils/";
                    using (var web = new WebClient())
                    {
                        web.Headers[HttpRequestHeader.UserAgent] = "Leonida-Nights";
                        byte[] j = web.DownloadData(prefix + "profils.json"), s = web.DownloadData(prefix + "profils.sig");
                        if (SignedByEdupode(j, Convert.FromBase64String(Encoding.ASCII.GetString(s).Trim()))) { Directory.CreateDirectory(Path.GetDirectoryName(json)); File.WriteAllBytes(json, j); File.WriteAllBytes(sig, s); }
                    }
                }
                if (!File.Exists(json) || !File.Exists(sig)) return;
                var data = File.ReadAllBytes(json);
                if (!SignedByEdupode(data, Convert.FromBase64String(Encoding.ASCII.GetString(File.ReadAllBytes(sig)).Trim()))) return;
                var root = new JavaScriptSerializer().DeserializeObject(Encoding.UTF8.GetString(data)) as Dictionary<string, object>;
                var list = new List<LarpProfile>();
                foreach (Dictionary<string, object> p in (object[])root["profils"])
                {
                    var pr = new LarpProfile { Gpu = (string)p["gpu"], Note = p.ContainsKey("note") ? p["note"] as string : "" };
                    if (p.ContainsKey("vram_min")) pr.VramMin = Convert.ToDouble(p["vram_min"], CultureInfo.InvariantCulture);
                    if (p.ContainsKey("vram_max")) pr.VramMax = Convert.ToDouble(p["vram_max"], CultureInfo.InvariantCulture);
                    foreach (var kv in (Dictionary<string, object>)p["set"]) pr.Set.Add(new[] { kv.Key, Convert.ToString(kv.Value, CultureInfo.InvariantCulture) });
                    list.Add(pr);
                }
                larpProfiles = list;
            }
            catch (Exception) { }
        }

        // Le premier profil qui correspond à la carte et à sa mémoire remplace les valeurs du plan (seulement des clés et valeurs que LARP connaît).
        void LarpApplyProfile(List<string[]> plan)
        {
            foreach (var pr in larpProfiles)
            {
                bool match;
                try { match = Regex.IsMatch(gpuName ?? "", pr.Gpu, RegexOptions.IgnoreCase) && vramGb >= pr.VramMin && vramGb <= pr.VramMax; } catch (Exception) { continue; }
                if (!match) continue;
                foreach (var kv in pr.Set)
                {
                    var field = LarpFields.FirstOrDefault(f => f[0] == kv[0]);
                    if (field == null || !field.Skip(3).Contains(kv[1]) || (!hasNvidia && kv[1] == "dlss")) continue;
                    var at = plan.FirstOrDefault(x => x[0] == kv[0]);
                    if (at != null) at[1] = kv[1]; else plan.Add(new[] { kv[0], kv[1] });
                }
                return;
            }
        }

        // ---------------------------------------------------------------- retour à la version précédente du lanceur
        string PrevExe { get { return Path.ChangeExtension(Application.ExecutablePath, ".prev.exe"); } }

        void RollbackLauncher()
        {
            string prev = PrevExe;
            if (!File.Exists(prev)) { MessageBox.Show(this, T("Pas de version précédente gardée : elle l'est à chaque mise à jour.", "No previous version kept: one is kept at every update."), "Leonida Nights"); return; }
            string v = ReadSetting("prev_version") ?? "?";
            if (State() != GameState.None || busyNow) { Log(T("Ferme le jeu avant de changer de version.", "Close the game before changing version.")); return; }
            if (MessageBox.Show(this, string.Format(T("Revenir à la version {0} du lanceur ?\n\nTes réglages et sauvegardes ne bougent pas. Les mises à jour automatiques sont coupées pour que la version {1} ne revienne pas tout de suite (tu les remets dans le menu Outils).", "Go back to launcher version {0}?\n\nYour settings and saves do not change. Automatic updates are turned off so version {1} does not come back right away (turn them back on in the Tools menu)."), v, Updater.Version),
                "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                string me = Application.ExecutablePath, old = Updater.OldExe;
                if (File.Exists(old)) File.Delete(old);
                File.Move(me, old);
                try { File.Copy(prev, me, true); }
                catch (Exception) { try { if (File.Exists(me)) File.Delete(me); File.Move(old, me); } catch (Exception) { } throw; }
                WriteSetting("autoupdate", "0");
                using (var cur = Process.GetCurrentProcess())
                using (Process.Start(me, "--wait-pid " + cur.Id)) { }
                Application.Exit();
            }
            catch (Exception ex) { MessageBox.Show(this, T("Retour impossible : ", "Could not go back: ") + ex.Message, "Leonida Nights"); }
        }

        // ---------------------------------------------------------------- lancement automatique
        bool autoplayPending, autoplayCancel, autoplayDone;

        void LarpAutoplayStart()
        {
            if (autoplayDone) return;
            autoplayDone = true;
            if (!UseLarp || ReadSetting("larp_autoplay") != "1" || !LarpInstalled) return;
            autoplayPending = true; autoplayCancel = false;
            Log(T("Lancement automatique dans 6 secondes : une touche ou un clic l'annule.", "Auto-start in 6 seconds: a key press or a click cancels it."));
            var t = new Timer { Interval = 6000 };
            t.Tick += (s, e) =>
            {
                t.Stop(); t.Dispose(); autoplayPending = false;
                if (autoplayCancel) { Log(T("Lancement automatique annulé.", "Auto-start cancelled.")); return; }
                if (playButton.Enabled && State() == GameState.None && !busyNow) Play();
            };
            t.Start();
        }

        // Libère la mémoire de la carte : ferme (poliment, jamais de force) les applications qui en occupent. Pas de réinitialisation du
        // pilote (Win+Ctrl+Maj+B) : sur ce PC elle déclenche un watchdog du pilote et plante des applis. Le cache des shaders n'est PAS touché.
        // Faux = annuler le lancement.
        bool FreeGpuMemory(bool beforePlay)
        {
            long used;
            var me = Process.GetCurrentProcess().ProcessName;
            var hogs = GpuUsers(out used).Where(u => u.Vram >= (150L << 20) && !ProtectedNames.Contains(u.Name) && !u.Name.Equals(me, StringComparison.OrdinalIgnoreCase)).OrderByDescending(u => u.Vram).ToList();
            var ask = T("Libérer la mémoire de la carte graphique ?\r\n\r\n", "Free the graphics card memory?\r\n\r\n");
            if (hogs.Count > 0)
                ask += T("1. Fermer ces applications (fermeture normale : une appli qui veut enregistrer te le demandera) :\r\n", "1. Close these apps (a normal close: an app that wants to save will ask you):\r\n")
                    + string.Join("\r\n", hogs.Select(u => "      •  " + u.Name + " (" + (u.Vram >> 20) + " Mo)").ToArray()) + "\r\n\r\n";
            if (hogs.Count == 0)
            {
                if (!beforePlay) MessageBox.Show(this, T("Aucune application n'occupe de mémoire de la carte graphique : rien à libérer.", "No app is holding graphics card memory: nothing to free."), "Leonida Nights");
                return true;
            }
            if (beforePlay) ask += T("\r\n\r\nOui : libérer · Non : jouer quand même · Annuler : ne pas lancer.", "\r\n\r\nYes: free · No: play anyway · Cancel: do not start.");
            var answer = MessageBox.Show(this, ask, "Leonida Nights", beforePlay ? MessageBoxButtons.YesNoCancel : MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel) return false;
            if (answer != DialogResult.Yes) return true;
            foreach (var u in hogs)
                foreach (var p in Process.GetProcessesByName(u.Name))
                {
                    try { p.CloseMainWindow(); p.WaitForExit(3000); } catch (Exception) { }
                    finally { p.Dispose(); }
                }
            System.Threading.Thread.Sleep(1500);
            long after;
            GpuUsers(out after);
            Log(string.Format(T("Mémoire de la carte : {0} Mo occupés avant, {1} Mo après.", "Card memory: {0} MB in use before, {1} MB after."), used >> 20, after >> 20));
            return true;
        }

        // ---------------------------------------------------------------- le menu Outils (T)
        void LarpToolsMenu()
        {
            var menu = new ContextMenuStrip();
            Action<ToolStripItemCollection, string, Action, bool> add = (parent, text, act, check) =>
            {
                var it = new ToolStripMenuItem(text) { Checked = check };
                it.Click += (s, e) => act();
                parent.Add(it);
            };
            if (UseLarp)
            {
                add(menu.Items, T("Test de 2 minutes : mesurer et régler", "2-minute test: measure and tune"), LarpTestStart, false);
                add(menu.Items, T("Chercher la cause des FPS bas (2 mesures)", "Find why FPS are low (2 measures)"), LarpCauseStart, false);
                add(menu.Items, T("Trouver quels effets ralentissent (jeu lancé, immobile)", "Find which effects slow the game (game running, standing still)"), AbTestStart, false);
                add(menu.Items, T("Vérifier l'installation de LARP", "Check the LARP install"), LarpVerify, false);
                add(menu.Items, T("Vérifier / installer les DLL nécessaires", "Check / install the required DLLs"), LarpDllCheck, false);
                var chan = new ToolStripMenuItem(T("Version de LARP à installer", "LARP version to install"));
                add(chan.DropDownItems, T("La plus récente (candidates comprises)", "Newest (release candidates included)"), () => { WriteSetting("larp_channel", "recent"); larpNewAt = DateTime.MinValue; larpNewTag = null; }, LarpChannel == "recent");
                add(chan.DropDownItems, T("Stable seulement", "Stable only"), () => { WriteSetting("larp_channel", "stable"); larpNewAt = DateTime.MinValue; larpNewTag = null; }, LarpChannel == "stable");
                menu.Items.Add(chan);
                menu.Items.Add(new ToolStripSeparator());
            }
            if (UseLarp) ExtrasMenu(menu, add);
            var shaders = new ToolStripMenuItem(T("Compilateur de shaders", "Shader compiler"));
            add(shaders.DropDownItems, T("Installer le compilateur (Vulkan SDK : glslc + DXC)", "Install the compiler (Vulkan SDK: glslc + DXC)"), ShaderInstall, VulkanBin() != null);
            add(shaders.DropDownItems, T("Compiler un shader…", "Compile a shader…"), ShaderCompile, false);
            menu.Items.Add(shaders);
            add(menu.Items, T("Logiciels (winget)…", "Software (winget)…"), WingetWindow, false);
            add(menu.Items, T("Ventilation de la carte graphique…", "Graphics card fan…"), FanWindow, fanMode != "auto");
            if (UseLarp) add(menu.Items, T("Jauges néon dans le jeu", "Neon gauges in the game") + (hud != null && hud.KeyName.Length > 0 ? " (" + hud.KeyName + ")" : ""), OverlayToggle, OverlayOn());
            if (UseLarp) add(menu.Items, T("Préparer les pipelines de shaders (avertit quand c'est prêt)", "Prepare the shader pipelines (tells you when ready)"), PipelinePrepStart, pipePrep);
            add(menu.Items, T("Libérer la mémoire de la carte", "Free the graphics card memory"), () => FreeGpuMemory(false), false);
            add(menu.Items, T("Libérer la mémoire de la carte avant chaque lancement", "Free the graphics card memory before each start"), () => WriteSetting("vram_free", ReadSetting("vram_free") == "1" ? "0" : "1"), ReadSetting("vram_free") == "1");
            menu.Items.Add(new ToolStripSeparator());
            var saves = new ToolStripMenuItem(T("Sauvegardes", "Saves"));
            add(saves.DropDownItems, T("Restaurer une copie…", "Restore a backup…"), RestoreBackup, false);
            add(saves.DropDownItems, T("Exporter (zip sur le Bureau)…", "Export (zip on the Desktop)…"), ExportSave, false);
            add(saves.DropDownItems, T("Importer un zip…", "Import a zip…"), ImportSave, false);
            add(saves.DropDownItems, T("Ouvrir le dossier des copies", "Open the backups folder"), () => { Directory.CreateDirectory(SaveBackups); Process.Start(new ProcessStartInfo(SaveBackups) { UseShellExecute = true }); }, false);
            menu.Items.Add(saves);
            menu.Items.Add(new ToolStripSeparator());
            if (UseLarp)
            {
                string scr = LarpScreenSize(), curRes = ReadSetting("larp_resolution");
                var res = new ToolStripMenuItem(T("Taille de sortie du jeu", "Game output size"));
                add(res.DropDownItems, T("Celle du jeu (réglage enregistré)", "The game's own (saved setting)"), () => WriteSetting("larp_resolution", ""), string.IsNullOrEmpty(curRes));
                if (scr.Length > 0) add(res.DropDownItems, T("Taille de mon écran (", "My screen size (") + scr + ")", () => WriteSetting("larp_resolution", scr), curRes == scr);
                menu.Items.Add(res);
            }
            if (UseLarp) add(menu.Items, T("Lancer le jeu à l'ouverture du lanceur", "Start the game when the launcher opens"), () => WriteSetting("larp_autoplay", ReadSetting("larp_autoplay") == "1" ? "0" : "1"), ReadSetting("larp_autoplay") == "1");
            add(menu.Items, T("Mises à jour automatiques du lanceur", "Automatic launcher updates"), () => WriteSetting("autoupdate", ReadSetting("autoupdate") == "0" ? "1" : "0"), ReadSetting("autoupdate") != "0");
            add(menu.Items, T("Chercher une mise à jour du lanceur maintenant", "Check for a launcher update now"), () => new System.Threading.Thread(() => CheckForUpdate(true)) { IsBackground = true }.Start(), false);
            if (File.Exists(PrevExe)) add(menu.Items, string.Format(T("Revenir à la version {0} du lanceur", "Go back to launcher version {0}"), ReadSetting("prev_version") ?? "?"), RollbackLauncher, false);
            menu.Show(Cursor.Position);
        }

        // ---------------------------------------------------------------- vérification des mises à jour sans fenêtre (scripts\verifier-release.ps1)
        // Leonida Nights.exe --check-update <fichier> [version simulée] : écrit « MAJ x.y.z », « A_JOUR x.y.z » ou « ERREUR … ».
        internal static int SelfCheckUpdate(string[] args)
        {
            int at = Array.IndexOf(args, "--check-update");
            string outFile = at + 1 < args.Length ? args[at + 1] : null, fake = at + 2 < args.Length ? args[at + 2] : Updater.Version, result;
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                Manifest m = null; bool reached = false, refused = false;
                foreach (var repo in Updater.Repos)
                {
                    bool got, bad;
                    var one = SignedManifest(repo, out got, out bad);
                    reached |= got; refused |= bad;
                    if (one != null && (m == null || Updater.Number(one.Version) > Updater.Number(m.Version))) m = one;
                }
                if (m == null) result = "ERREUR " + (refused ? "signature refusee" : reached ? "aucune release" : "reseau");
                else result = (Updater.Number(m.Version) > Updater.Number(fake) ? "MAJ " : "A_JOUR ") + m.Version + " fichiers=" + m.Files.Count;
            }
            catch (Exception e) { result = "ERREUR " + e.Message; }
            try { if (outFile != null) File.WriteAllText(outFile, result); } catch (Exception) { }
            return result.StartsWith("ERREUR") ? 1 : 0;
        }

        // ---------------------------------------------------------------- page Performances (moteur LARP)
        Label larpPerfLabel;

        int LarpPerfBlock(Panel page, int X, int y, int W)
        {
            page.Controls.Add(new Heading(T("Dernière partie", "Last game")) { Location = new Point(X, y), Width = W });
            y += 34;
            larpPerfLabel = new Label { Location = new Point(X, y), Size = new Size(W, 58), ForeColor = Theme.Text, BackColor = Theme.Back };
            page.Controls.Add(larpPerfLabel);
            y += 62;
            var test = new Pill { Text = T("Test de 2 minutes", "2-minute test"), Location = new Point(X, y), Size = new Size(190, 34) };
            test.Click += (s, e) => LarpTestStart();
            page.Controls.Add(test);
            var auto = new Pill { Text = T("Réglages auto pour ce PC", "Auto settings for this PC"), Location = new Point(X + 200, y), Size = new Size(250, 34) };
            auto.Click += (s, e) => LarpAutoConfigure();
            page.Controls.Add(auto);
            y += 58;
            LarpPerfRefresh();
            return y;
        }

        void LarpPerfRefresh()
        {
            if (larpPerfLabel == null) return;
            string last = LarpLastSession();
            larpPerfLabel.Text = (last ?? T("Pas encore de mesure : lance le jeu, ou fais le test de 2 minutes.", "No measure yet: start the game, or run the 2-minute test.")) + "\r\n"
                + "LARP " + (LarpInstalledTag().Length > 0 ? LarpInstalledTag() : "—") + T(" · version à installer : ", " · version to install: ") + (LarpChannel == "stable" ? T("stable seulement", "stable only") : T("la plus récente", "newest"));
        }

        // Le résumé de la dernière partie, lu dans son journal : images par seconde, mémoire de la carte, dessins par image.
        string LarpLastSession()
        {
            try
            {
                var dir = new DirectoryInfo(LarpLogs);
                if (!dir.Exists) return null;
                foreach (var file in dir.GetFiles("play-*.log").OrderByDescending(f => f.LastWriteTime).Take(5))
                {
                    string text;
                    using (var fs = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        long from = Math.Max(0, fs.Length - (3 << 19));
                        fs.Seek(from, SeekOrigin.Begin);
                        var buf = new byte[fs.Length - from];
                        int n = fs.Read(buf, 0, buf.Length);
                        text = Encoding.UTF8.GetString(buf, 0, n);
                    }
                    text = Regex.Replace(text, "\u001b\\[[0-9;]*m", "");
                    var fps = new List<double>();
                    foreach (Match m in Regex.Matches(text, @"(\d+(?:\.\d+)?) fps, ")) fps.Add(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
                    if (fps.Count < 3) continue;
                    var mem = new List<double>();
                    foreach (Match m in Regex.Matches(text, @"own in use (\d+) MB of a budget of (\d+) MB"))
                    {
                        double b = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                        if (b > 0) mem.Add(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 100.0 / b);
                    }
                    var sorted = fps.OrderBy(x => x).ToList();
                    // Avec la génération d'images, ces FPS sont ceux du jeu ; LARP écrit aussi les images réellement affichées.
                    var shown = Regex.Matches(text, @"frame generation shown: (\d+(?:\.\d+)?) pictures/s");
                    string more = shown.Count > 0 ? T(" · affichées : ", " · shown: ") + shown[shown.Count - 1].Groups[1].Value + T(" images/s (génération d'images)", " pictures/s (frame generation)") : "";
                    return string.Format(CultureInfo.CurrentCulture, T("{0:dd/MM HH:mm} · {1:0.0} FPS du jeu en moyenne (creux {2:0.0}) · mémoire de la carte {3:0} %", "{0:dd/MM HH:mm} · {1:0.0} game FPS on average (low {2:0.0}) · card memory {3:0}%"),
                        file.LastWriteTime, fps.Average(), sorted[(int)(sorted.Count * 0.05)], mem.Count > 0 ? mem.Average() : 0) + more;
                }
            }
            catch (Exception) { }
            return null;
        }

        string LarpTips()
        {
            var t = new List<string> {
                T("Plus de mémoire libre sur la carte = moins de saccades et de textures plates.", "More free card memory = fewer stutters and flat textures."),
                T("•  Ferme les navigateurs, émulateurs et autres jeux pendant que tu joues.", "•  Close browsers, emulators and other games while you play."),
                T("•  Discord : Paramètres > Avancés > Accélération matérielle : désactivée. Wallpaper Engine : pause ou quitte-le.", "•  Discord: Settings > Advanced > Hardware acceleration: off. Wallpaper Engine: pause or quit it."),
                T("•  Portables avec MUX (PredatorSense, Armoury Crate, Legion Vantage) : en mode Hybride le bureau tourne sur la carte intégrée, ce qui libère 0,5 à 1,5 Go.", "•  Laptops with a MUX switch: in Hybrid mode the desktop runs on the integrated GPU, which frees 0.5 to 1.5 GB."),
                T("•  Le jeu calcule l'image à la taille de ton écran (Outils > Taille de sortie) : au-delà, des pixels sont faits pour rien.", "•  The game renders at your screen size (Tools > Output size): beyond it, pixels are made for nothing."),
                T("•  Premier démarrage d'une nouvelle version de LARP : le cache de shaders se reconstruit (30 à 60 min), les saccades ne reflètent pas le vrai FPS.", "•  First start of a new LARP version: the shader cache rebuilds (30 to 60 min), stutters do not show the real FPS."),
                T("•  Carte de 8 Go ou moins : « Détail des textures » sur « 2 levels down » (le bouton Auto le règle).", "•  8 GB card or less: \"Texture detail\" on \"2 levels down\" (the Auto button sets it).") };
            if (hasNvidia)
            {
                t.Add(T("•  NVIDIA App > Paramètres > Fonctionnalités : désactive Instant Replay et l'overlay (jusqu'à 1-2 Go).", "•  NVIDIA App > Settings > Features: turn off Instant Replay and the overlay (up to 1-2 GB)."));
                t.Add(T("•  Si le jeu se ferme avec « device removed » : lance une fois en administrateur  bin\\larp.exe nv-profile --mb 1024  (carte de 8 Go ; 2048 sinon).", "•  If the game closes with \"device removed\": run once as administrator  bin\\larp.exe nv-profile --mb 1024  (8 GB card; 2048 otherwise)."));
            }
            return string.Join("\r\n", t.ToArray());
        }

        // ---------------------------------------------------------------- pastille de mise à jour (barre du haut)
        string updateProblem;
        Rectangle leoUpdRect;

        string UpdatePillText(out bool problem)
        {
            problem = updateProblem != null;
            if (problem) return T("Mise à jour refusée", "Update refused");
            var p = pending;
            if (p == null) return null;
            bool wait = State() != GameState.None || busyNow || setupBusy;
            return T("Mise à jour v", "Update v") + p.Version + (wait ? T(" · à la fermeture du jeu", " · when the game closes") : ReadSetting("autoupdate") == "0" ? T(" · clique pour installer", " · click to install") : T(" · installation…", " · installing…"));
        }

        void UpdatePillClick()
        {
            if (updateProblem != null)
            {
                MessageBox.Show(this, updateProblem, "Leonida Nights", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                new System.Threading.Thread(() => CheckForUpdate(true)) { IsBackground = true }.Start();
                return;
            }
            if (pending == null) return;
            if (State() != GameState.None || busyNow || setupBusy) Log(T("La mise à jour s'installera à la fermeture du jeu.", "The update installs when the game closes."));
            else TryInstall(true);
        }
    }
}
