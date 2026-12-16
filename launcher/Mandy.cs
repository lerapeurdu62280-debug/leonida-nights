// Notre lanceur : le 3e moteur, mandy (ProjectLeonida/mandy, GPL-3.0), avec nos correctifs locaux.
// Il démarre le jeu comme le raccourci Bureau « Leonida mandy FSR.cmd » : play-d3d12.ps1 de mandy,
// Series S, FSR 3.1 d'AMD (ou DLSS sur les RTX), aucune image d'avance (LEONIDA_SUBMIT_FRAMES=0).
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // Le clone de mandy où notre leonida.exe patché est compilé (#2670, unjitter, FSR).
        static string MandyDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AmericasLauncher", "sources", "mandy"); } }

        bool UseMandy { get { return EngineChoice == "mandy"; } }

        // Ce que la fiche vérifie, selon le moteur choisi (et non plus toujours victory.exe et le cache d'edupode).
        // mandy compile son leonida.exe au premier lancement : son script suffit pour jouer.
        string EngineExe
        {
            get
            {
                if (UseLarp) return File.Exists(LarpExe) ? LarpExe : null;
                if (UseMandy) { var s = Path.Combine(MandyDir, "scripts", "play-d3d12.ps1"); return File.Exists(s) ? s : null; }
                if (UseVamd) { var v = Path.Combine(VamdDir, VamdExeName + ".exe"); return File.Exists(v) ? v : null; }
                return VictoryExe;
            }
        }
        string EngineCacheDir
        {
            get
            {
                if (UseLarp) return Path.Combine(LarpDir, "cache");
                if (UseVamd) return Path.Combine(VamdDir, "cache");
                if (!UseMandy) return ActiveCacheDir;
                // Le cache de mandy : le plus récent des dossiers cache-N de %LOCALAPPDATA%\Leonida\d3d12.
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Leonida\d3d12");
                try { return Directory.GetDirectories(root, "cache-*").OrderByDescending(Directory.GetLastWriteTime).FirstOrDefault() ?? root; }
                catch (Exception) { return root; }
            }
        }

        // Démarre le jeu avec mandy et attend sa fin ; la sortie du script va dans le log de la session.
        // Entrée quand mandy manque : installe tout (Rust, outils Microsoft, mandy, DLSS ou FSR 3) dans une
        // fenêtre qui explique chaque étape (installer-mandy.ps1, dans l'exe), puis enchaîne sur « Tout préparer ».
        bool installingMandy;
        // Un texte (traduit, donc venu d'un fichier de langue) glissé dans une chaîne PowerShell entre apostrophes : on double les apostrophes
        // (droites et typographiques, que PowerShell prend aussi pour des délimiteurs) et on retire guillemets doubles et sauts de ligne.
        internal static string PsText(string s)
        {
            return (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\"", "").Replace("\u201C", "").Replace("\u201D", "")
                .Replace("'", "''").Replace("\u2018", "''").Replace("\u2019", "''").Replace("\u201A", "''").Replace("\u201B", "''");
        }

        void InstallMandy()
        {
            if (installingMandy) { Log(T("L'installation de mandy est déjà en cours (sa fenêtre est ouverte).", "mandy's installation is already running (its window is open).")); return; }
            var ask = T("mandy n'est pas encore installé sur ce PC. Leonida Nights peut tout installer pour toi :\r\n\r\n", "mandy is not installed on this PC yet. Leonida Nights can install everything for you:\r\n\r\n")
                + T("  •  Rust et les outils de compilation de Microsoft (s'ils manquent, plusieurs Go)\r\n", "  •  Rust and Microsoft's build tools (when missing, several GB)\r\n")
                + T("  •  mandy, depuis github.com/ProjectLeonida/mandy\r\n", "  •  mandy, from github.com/ProjectLeonida/mandy\r\n")
                + (hasNvidia ? T("  •  les fichiers DLSS de NVIDIA\r\n", "  •  NVIDIA's DLSS files\r\n") : "")
                + T("  •  FSR 3 d'AMD (génération d'images)\r\n\r\n", "  •  AMD's FSR 3 (frame generation)\r\n\r\n")
                + T("Puis il compile mandy et prépare les shaders. Compte de 30 minutes à 1 h la première fois. Windows te demandera une autorisation pour les outils Microsoft.\r\n\r\n",
                    "Then it builds mandy and prepares the shaders. Allow 30 minutes to 1 hour the first time. Windows will ask for permission for Microsoft's tools.\r\n\r\n")
                + T("⚠  Avertissement : mandy est un projet de fans en développement, non affilié à Rockstar Games. Il te faut ta propre copie du jeu (version Xbox Series 1.0.2.1). Rien n'est garanti : le jeu peut planter.\r\n\r\nOn y va ?",
                    "⚠  Warning: mandy is a fan project in development, not affiliated with Rockstar Games. You need your own copy of the game (Xbox Series version 1.0.2.1). Nothing is guaranteed: the game may crash.\r\n\r\nGo ahead?");
            if (MessageBox.Show(this, ask, T("Installer mandy", "Install mandy"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string script;
            try
            {
                script = Path.Combine(Path.GetTempPath(), "leonida-nights-installer-mandy-" + Guid.NewGuid().ToString("N") + ".ps1");
                using (var s = typeof(LauncherForm).Assembly.GetManifestResourceStream("installer-mandy.ps1"))
                using (var f = File.Create(script)) s.CopyTo(f);
                // PowerShell 5.1 lit un .ps1 sans BOM comme de l'ANSI : on le réécrit en UTF-8 avec BOM pour les accents.
                File.WriteAllText(script, File.ReadAllText(script, Encoding.UTF8), new UTF8Encoding(true));
            }
            catch (Exception e) { Log(T("Installation de mandy impossible : ", "mandy cannot be installed: ") + e.Message); return; }
            bool win10 = Environment.OSVersion.Version.Build < 22000;
            var args = string.Format("-NoProfile -ExecutionPolicy Bypass -File \"{0}\" -Dest \"{1}\"{2}{3}{4}", script, MandyDir, hasNvidia ? " -Nvidia" : "", win10 ? " -Win10" : "", Fr ? "" : " -En");
            installingMandy = true;
            Log(T("Installation de mandy : suis les étapes dans sa fenêtre.", "Installing mandy: follow the steps in its window."));
            new System.Threading.Thread(() => {
                try
                {
                    var p = Process.Start(new ProcessStartInfo("powershell.exe", args) { UseShellExecute = true });
                    p.WaitForExit();
                    // Nos correctifs dès la première compilation ; s'ils échouent, « Tout préparer » compile mandy tel quel.
                    if (p.ExitCode == 0 && EngineExe != null) { Log(T("mandy est installé : ajout de nos correctifs, puis préparation (shaders).", "mandy is installed: adding our fixes, then preparing (shaders).")); UpdateMandyOurs(); Post(PrepareEngine); }
                    else Log(T("L'installation de mandy ne s'est pas terminée : appuie sur Entrée pour la reprendre (ce qui est fait est gardé).", "mandy's installation did not finish: press Enter to resume it (what is done is kept)."));
                }
                catch (Exception e) { Log(T("Installation de mandy : ", "mandy installation: ") + e.Message); }
                finally { installingMandy = false; Post(Refresh2); }
            }) { IsBackground = true }.Start();
        }

        // mandy change de dossier de cache quand son format change (cache-2, cache-3...) : les anciens ne servent plus.
        // Seulement ceux-là : jamais le cache du pilote (AMD\DxcCache, NVIDIA\DXCache) ni ceux des autres moteurs.
        void DropOldMandyCaches()
        {
            try
            {
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Leonida\d3d12");
                if (!Directory.Exists(root)) return;
                // « cache » sans numéro = l'ancien format (avant cache-2, play-d3d12.ps1 : « does not fit its pipelines »).
                Func<string, int> version = d => { var name = Path.GetFileName(d); int v; return name == "cache" ? 1 : name.StartsWith("cache-") && int.TryParse(name.Substring(6), out v) ? v : 0; };
                var numbered = Directory.GetDirectories(root, "cache*").Where(d => version(d) > 0).OrderBy(version).ToList();
                foreach (var old in numbered.Take(Math.Max(0, numbered.Count - 1)))
                {
                    Directory.Delete(old, true);
                    Log(T("Ancien cache de mandy supprimé (plus utilisé) : ", "Old mandy cache removed (no longer used): ") + old);
                }
            }
            catch (Exception e) { Log(T("Anciens caches de mandy : ", "Old mandy caches: ") + e.Message); }
        }

        // Nos correctifs chez tous les joueurs : Mettre-a-jour-mandy.ps1 (dans l'exe ; chez nous, celui de « Notre lanceur »
        // passe devant) récupère mandy, y ajoute nos correctifs, compile et installe leonida.exe, dans une fenêtre visible.
        // Rend vrai quand leonida.exe est installé ; sinon l'exe d'avant reste en place et la raison va dans l'activité.
        bool UpdateMandyOurs()
        {
            try
            {
                var script = Path.Combine(root, "Notre lanceur", "Mettre-a-jour-mandy.ps1");
                if (!File.Exists(script))
                {
                    script = Path.Combine(Path.GetTempPath(), "leonida-nights-maj-mandy-" + Guid.NewGuid().ToString("N") + ".ps1");
                    using (var s = typeof(LauncherForm).Assembly.GetManifestResourceStream("Mettre-a-jour-mandy.ps1"))
                    using (var f = File.Create(script)) s.CopyTo(f);
                    File.WriteAllText(script, File.ReadAllText(script, Encoding.UTF8), new UTF8Encoding(true)); // PowerShell 5.1 : BOM pour les accents
                }
                // La fenêtre reste ouverte sur une erreur, pour qu'on la lise ; sinon elle se ferme seule.
                var command = "$Host.UI.RawUI.WindowTitle = '" + PsText(T("Leonida Nights - mise à jour de mandy avec nos correctifs", "Leonida Nights - updating mandy with our fixes"))
                    + "'; try { & '" + script.Replace("'", "''") + "' } catch { Write-Host $_ -ForegroundColor Red; $global:LASTEXITCODE = 1 }; $c = $LASTEXITCODE; if ($c -ne 0) { Read-Host '"
                    + PsText(T("Appuie sur Entrée pour fermer cette fenêtre", "Press Enter to close this window")) + "' | Out-Null }; exit $c";
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + command + "\"") { UseShellExecute = false, CreateNoWindow = false, WorkingDirectory = MandyDir };
                WithCargo(psi);
                var p = Process.Start(psi);
                p.WaitForExit();
                switch (p.ExitCode)
                {
                    case 0: Log(T("mandy est à jour, avec nos correctifs.", "mandy is up to date, with our fixes.")); return true;
                    case 2: Log(T("Un de nos correctifs ne s'applique plus sur la dernière version de mandy : ta version actuelle est gardée, une mise à jour de Leonida Nights le réglera.", "One of our fixes no longer applies to the latest mandy: your current version is kept; a Leonida Nights update will sort it out.")); break;
                    case 3: Log(T("La compilation de mandy a échoué : ta version actuelle est gardée. Journal : ", "mandy's build failed: your current version is kept. Log: ") + Path.Combine(Path.GetDirectoryName(script), "maj-mandy.log")); break;
                    case 4: Log(T("Le jeu tourne : ferme-le, puis appuie sur M.", "The game is running: close it, then press M.")); break;
                    default: Log(T("La mise à jour de mandy s'est arrêtée (code ", "The mandy update stopped (code ") + p.ExitCode + T(") : la raison est dans sa fenêtre.", "): the reason is in its window.")); break;
                }
            }
            catch (Exception e) { Log(T("Mise à jour de mandy : ", "mandy update: ") + e.Message); }
            return false;
        }

        // Un joueur dont mandy a été compilé sans nos correctifs (avant la 1.0.16) : une seule fois, au démarrage.
        // notre-version.txt est écrit par Mettre-a-jour-mandy.ps1 à côté du leonida.exe qu'il installe.
        void UpgradeMandyOnce()
        {
            if (!UseMandy || EngineExe == null || !Directory.Exists(Path.Combine(MandyDir, ".git"))) return;
            if (File.Exists(Path.Combine(MandyDir, "d3d12", "target", "diag", "notre-version.txt"))) return;
            Log(T("Ton mandy n'a pas encore nos correctifs : mise à jour (une seule fois).", "Your mandy does not have our fixes yet: updating it (once)."));
            LeoUpdateMandy();
        }

        // C « Caches » : une notice sur chaque cache, puis (après confirmation) la suppression de ceux des moteurs
        // NON choisis et des anciens caches de mandy. Jamais celui du moteur choisi, jamais celui du pilote.
        void CleanCaches()
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme d'abord le jeu (ou attends la fin de la préparation).", "Close the game first (or wait for the preparation to end).")); return; }
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var mandyRoot = Path.Combine(local, @"Leonida\d3d12");
            string mandyNow = null;
            try { mandyNow = Directory.GetDirectories(mandyRoot, "cache-*").OrderByDescending(Directory.GetLastWriteTime).FirstOrDefault(); } catch (Exception) { }
            // nom, dossier, supprimable
            var caches = new List<Tuple<string, string, bool>>
            {
                Tuple.Create("mandy", mandyNow, !UseMandy),
                Tuple.Create(VamdLabel, Path.Combine(VamdDir, "cache"), !UseVamd),
                Tuple.Create("edupode", cacheDir, EngineChoice != "edupode"),
                // LARP et VODKA traduisent les shaders chacun à sa façon : seul le cache du moteur choisi sert.
                Tuple.Create("LARP", Path.Combine(LarpHome, "cache"), !UseLarp || UseVodka),
                Tuple.Create("VODKA", Path.Combine(root, "vodka", "cache"), !UseLarp || !UseVodka),
                // Caches laissés par un LARP ou un VODKA lancé hors du lanceur (dossier par défaut %LOCALAPPDATA%\larp\cache).
                Tuple.Create(T("LARP hors lanceur", "LARP outside the launcher"), Path.Combine(local, @"larp\cache"), !string.Equals(Path.GetFullPath(Path.Combine(local, @"larp\cache")).TrimEnd('\\'), Path.GetFullPath(Path.Combine(LarpDir, "cache")).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)),
                Tuple.Create(T("pilote AMD (pipelines compilés)", "AMD driver (compiled pipelines)"), Path.Combine(local, @"AMD\DxcCache"), false),
                Tuple.Create(T("pilote NVIDIA (pipelines compilés)", "NVIDIA driver (compiled pipelines)"), Path.Combine(local, @"NVIDIA\DXCache"), false),
            };
            Log(T("Calcul de la taille des caches...", "Measuring the caches..."));
            new System.Threading.Thread(() => {
                Func<string, long> size = d => { try { return d != null && Directory.Exists(d) ? new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0; } catch (Exception) { return 0; } };
                var sizes = caches.Select(c => size(c.Item2)).ToArray();
                Post(() => {
                    var sb = new StringBuilder(T("Chaque moteur ne lit QUE son propre cache : supprimer ceux des autres libère de la place, mais ne rend pas le jeu plus fluide.\r\n\r\n",
                                                 "Each engine reads ONLY its own cache: removing the others frees disk space, but does not make the game smoother.\r\n\r\n"));
                    long freed = 0;
                    for (int i = 0; i < caches.Count; i++)
                    {
                        if (sizes[i] == 0) continue;
                        bool drop = caches[i].Item3;
                        if (drop) freed += sizes[i];
                        sb.AppendFormat("  {0}  {1,6:N1} {2}  ·  {3}\r\n", drop ? "✗" : "✓", sizes[i] / 1073741824.0, T("Go", "GB"), caches[i].Item1)
                          .Append(drop ? T("        supprimé : ce moteur n'est pas celui choisi\r\n", "        removed: not the chosen engine\r\n")
                                       : T("        gardé\r\n", "        kept\r\n"));
                    }
                    if (freed == 0) { MessageBox.Show(this, sb + T("Rien à supprimer.", "Nothing to remove."), T("Caches", "Caches"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                    sb.Append(T("\r\n⚠  Avertissement : un moteur nettoyé refera sa préparation (plusieurs minutes, parfois plus) la prochaine fois que tu le choisiras. Le cache du pilote n'est jamais touché : le vider ramènerait des saccades.\r\n\r\nSupprimer ",
                                "\r\n⚠  Warning: a cleaned engine prepares again (minutes, sometimes more) the next time you choose it. The driver's cache is never touched: emptying it would bring stutters back.\r\n\r\nRemove "))
                      .AppendFormat("{0:N1} {1} ?", freed / 1073741824.0, T("Go", "GB"));
                    if (MessageBox.Show(this, sb.ToString(), T("Nettoyer les caches", "Clean the caches"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                    foreach (var c in caches.Where(c => c.Item3 && c.Item2 != null && Directory.Exists(c.Item2)))
                        try { Directory.Delete(c.Item2, true); Log(T("Cache supprimé : ", "Cache removed: ") + c.Item2); }
                        catch (Exception e) { Log(T("Cache non supprimé (", "Cache not removed (") + c.Item1 + ") : " + e.Message); }
                    DropOldMandyCaches();
                    Refresh2();
                });
            }) { IsBackground = true }.Start();
        }

        // Rust fraîchement installé n'est pas encore dans le PATH du lanceur : on l'ajoute pour mandy (sa compilation).
        static void WithCargo(ProcessStartInfo psi)
        {
            var cargo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cargo", "bin");
            var path = psi.EnvironmentVariables["PATH"] ?? "";
            if (Directory.Exists(cargo) && path.IndexOf(cargo, StringComparison.OrdinalIgnoreCase) < 0) psi.EnvironmentVariables["PATH"] = cargo + ";" + path;
        }

        // P « Tout préparer », pour le moteur choisi seulement : rien d'un autre moteur n'est touché.
        // edupode : sa page Installation. mandy : son script (compilation si besoin, shaders, pipelines),
        // arrêté dès que la fenêtre du jeu s'ouvre. victory-amd : son propre mode -Warm.
        void PrepareEngine()
        {
            if (UseLarp) { Log(T("LARP prépare ses shaders au lancement ; aucune préparation séparée n’est lancée.", "LARP prepares shaders at launch; no separate warm-up is started.")); return; }
            if (!UseMandy && !UseVamd) { Show(PageSetup); return; }
            if (busyNow || State() != GameState.None) { Log(T("Le moteur travaille déjà (jeu ou préparation) : attends la fin.", "The engine is already working (game or preparation): wait for it to finish.")); return; }
            var dir = gameBox.Text.Trim();
            if (!File.Exists(GameExe)) { Log(T("Choisis d'abord le dossier du jeu.", "Choose the game folder first.")); return; }
            bool mandy = UseMandy;
            if (mandy) DropOldMandyCaches();
            var log = Path.Combine(dataRoot, "logs", "prepare-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            Log(T("Préparation de ", "Preparing ") + (mandy ? "mandy" : VamdLabel) + T(" : quelques secondes si tout est prêt, plusieurs minutes après une mise à jour. Log : ", ": seconds when all is ready, minutes after an update. Log: ") + log);
            Busy(true);
            new System.Threading.Thread(() => {
                try
                {
                    if (mandy) PlayMandy(dir, log, true);
                    else
                    {
                        VamdSet("GameDir", dir);
                        var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(VamdDir, VamdJaxe ? "jaxe.ps1" : "VIctory.ps1") + "\" -Warm")
                            { UseShellExecute = false, CreateNoWindow = false, WorkingDirectory = VamdDir }); // fenêtre visible : la progression des shaders
                        p.WaitForExit();
                        Log(p.ExitCode == 0 ? VamdLabel + T(" est prêt : appuie sur Entrée pour jouer.", " is ready: press Enter to play.") : T("La préparation de ", "") + VamdLabel + T(" s'est arrêtée (code ", "'s preparation stopped (code ") + p.ExitCode + T(") : voir ", "): see ") + Path.Combine(VamdDir, "logs"));
                    }
                }
                catch (Exception ex) { Log(T("Préparation : ", "Preparation: ") + ex.Message); }
                finally { try { if (busyNow) Busy(false); } catch (Exception) { } Post(Refresh2); }
            }) { IsBackground = true }.Start();
        }

        void PlayMandy(string gameDir, string log, bool prepareOnly = false)
        {
            var script = Path.Combine(MandyDir, "scripts", "play-d3d12.ps1");
            if (!File.Exists(script))
            {
                Log(T("mandy introuvable : ", "mandy not found: ") + script);
                return;
            }
            var fsr = Path.Combine(MandyDir, "d3d12", "amd-sdk", "FidelityFX", "bin", "amd_fidelityfx_upscaler_dx12.dll");
            // Les réglages de la page Jouer (thème Leonida) : upscaler, console simulée, images d'avance.
            var more = "LEONIDA_SUBMIT_FRAMES='" + MandyFrames + "'";
            // Cartes de moins de 10 Go : pas de fenêtres de la mémoire du titre dans la carte. mandy en met 3 Go sous 48 Go de RAM ;
            // sur une RTX 3050 et une RX 6600 de 8 Go la carte était pleine en 1 min 30 (6828/6824 Mo, puis 7187), la RAM partagée
            // à 5,9 Go et les images de 75 à 92 ms, 9-11 FPS la dernière minute (issue #11, 02/12/2026). Sous 24 Go de RAM elles restent :
            // dans la mémoire du PC elles dépassaient la moitié qu'il prête à la carte (0x8007000E, play-nvidia.ps1).
            if (vramGb > 0 && vramGb < 10 && ramGb >= 24) more += "; LEONIDA_WINDOWS_BAR_MB='0'";
            // Radeon : les constantes lues comme un buffer brut. Le pilote AMD charge les constantes prises dans le tas en lectures
            // vectorielles et les shaders traduits débordent leurs registres ; brutes, elles redeviennent scalaires
            // (RX 6600, 02/12/2026 : carte -2,3 ms et 10 % d'images les plus lentes -2,7 ms par image, image identique).
            if (hasRadeon && !hasNvidia) more += "; LEONIDA_PORT_CBV='1'";
            // FSR 3.1 PC : seulement si sa DLL est là (une installation neuve de mandy ne l'a pas).
            if (MandyFsr == "3.1" && File.Exists(fsr)) more += string.Format("; LEONIDA_FSR_DLL='{0}'; LEONIDA_FSR_VERSION='{1}'", fsr.Replace("'", "''"), MandyFsr);
            // DLSS : rien à passer, mandy le prend tout seul en Series S quand les fichiers NVIDIA sont là.
            // FSR ou aucun sur une NVIDIA : -NoDlss, sinon DLSS passerait devant (sur AMD il n'est jamais là).
            var flags = MandySeriesS ? " -SeriesS" : "";
            if (hasNvidia && !MandyDlss) flags += " -NoDlss";
            else if (MandyDlss && MandyFsr != "dlss") flags += " -Dlss " + MandyFsr.Substring(5); // balanced, performance, ultra
            if (MandyFg == "fsr") flags += " -FsrFrameGen";
            else if (MandyFg == "dlss") flags += " -FrameGen 2";
            else if (hasNvidia) flags += " -NoFrameGen"; // sinon mandy l'allume seul sur RTX 40/50
            // Préparer : -WarmOnly (#2956) quand le script de mandy le connaît, sinon arrêt à l'ouverture de la fenêtre.
            bool warmOnly = prepareOnly && File.ReadAllText(script).Contains("$WarmOnly");
            if (warmOnly) flags += " -WarmOnly";
            var command = string.Format("& '{0}' -Game '{1}'{2} -Log -More @{{{3}}}",
                script.Replace("'", "''"), gameDir.Replace("'", "''"), flags, more);
            // Tout préparer : une fenêtre temporaire montre la compilation et les shaders (sans elle, on croyait que rien ne se passait) ;
            // elle se ferme seule 5 secondes après la fin. Jouer : sans fenêtre, la sortie va dans le log.
            if (prepareOnly)
                command = "$Host.UI.RawUI.WindowTitle = '" + PsText(T("Leonida Nights - préparation des shaders de mandy (ne ferme pas cette fenêtre)", "Leonida Nights - preparing mandy's shaders (do not close this window)"))
                    + "'; " + command + "; $c = $LASTEXITCODE; Write-Host ''; Write-Host '" + PsText(T("Terminé. Cette fenêtre se ferme dans 5 secondes.", "Done. This window closes in 5 seconds.")) + "'; Start-Sleep 5; exit $c";
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + command + "\"")
            {
                UseShellExecute = false, RedirectStandardOutput = !prepareOnly, RedirectStandardError = !prepareOnly, CreateNoWindow = !prepareOnly, WorkingDirectory = MandyDir,
            };
            WithCargo(psi);
            Directory.CreateDirectory(Path.GetDirectoryName(log));
            using (var writer = new StreamWriter(log, true, new UTF8Encoding(false)) { AutoFlush = true })
            {
                var gate = new object();
                DataReceivedEventHandler keep = (s, e) => { if (e.Data != null) lock (gate) writer.WriteLine(e.Data); };
                Log(T("Moteur mandy : ", "mandy engine: ") + script);
                var p = new Process { StartInfo = psi };
                p.OutputDataReceived += keep;
                p.ErrorDataReceived += keep;
                p.Start();
                if (!prepareOnly) { p.BeginOutputReadLine(); p.BeginErrorReadLine(); }
                if (prepareOnly)
                {
                    // Prêt quand la fenêtre du jeu s'ouvre : le jeu n'a encore rien chargé ni écrit, on l'arrête là.
                    while (!p.WaitForExit(2000))
                    {
                        if (!Process.GetProcessesByName("leonida").Any(x => { try { return x.MainWindowHandle != IntPtr.Zero; } catch (Exception) { return false; } })) continue;
                        foreach (var x in Process.GetProcessesByName("leonida")) try { x.Kill(); } catch (Exception) { }
                        try { Process.Start(new ProcessStartInfo("taskkill", "/PID " + p.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true }).WaitForExit(); } catch (Exception) { }
                        Log(T("mandy est prêt (moteur, shaders et pipelines) : appuie sur Entrée pour jouer.", "mandy is ready (engine, shaders and pipelines): press Enter to play."));
                        return;
                    }
                    Log(warmOnly && p.ExitCode == 0 ? T("mandy est prêt (moteur, shaders et pipelines) : appuie sur Entrée pour jouer.", "mandy is ready (engine, shaders and pipelines): press Enter to play.")
                        : T("La préparation de mandy s'est arrêtée avant la fin (code ", "mandy's preparation stopped before the end (code ") + p.ExitCode + "). Log : " + log);
                    return;
                }
                var started = DateTime.Now;
                Busy(false);
                p.WaitForExit();
                Log(p.ExitCode == 0 ? T("Jeu fermé (mandy).", "Game closed (mandy).") : string.Format(T("mandy s'est arrêté avec le code {0}. Log : {1}", "mandy stopped with code {0}. Log: {1}"), p.ExitCode, log));
                if (p.ExitCode != 0) SendReport("crash", "mandy : code " + p.ExitCode, true, false);
                else if (TitleCrashed(started))
                {
                    // Le jeu a planté de lui-même (son rapport de plantage Breakpad, bloqué par mandy) mais mandy s'est terminé
                    // normalement : sans ça, « Jeu fermé » et aucun rapport (rapport #7, RTX 3050, 02/12/2026).
                    Log(T("Le jeu a planté (rapport de plantage du jeu dans le journal de mandy).", "The game crashed (the game's crash report is in mandy's log)."));
                    SendReport("crash", "mandy : plantage du jeu (Breakpad)", true, false);
                }
            }
        }
        // Le journal mandy de cette partie (play-*.log écrit depuis `since`) contient-il le rapport de plantage du jeu ?
        static bool TitleCrashed(DateTime since)
        {
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Leonida\logs");
                var log = new DirectoryInfo(dir).EnumerateFiles("play-*.log").Where(f => f.LastWriteTime >= since.AddMinutes(-1)).OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
                if (log == null) return false;
                using (var s = new FileStream(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (s.Length > (4L << 20)) s.Seek(-(4L << 20), SeekOrigin.End); // le plantage est à la fin
                    var t = new StreamReader(s).ReadToEnd();
                    return t.Contains("BacktraceBreakpad") || t.Contains("/minidump");
                }
            }
            catch (Exception) { return false; }
        }

        // TEMPORAIRE : prévention du premier lancement (latence, saccades, parfois 1 fps pendant que les shaders se font).
        // Signalé par un joueur le 01/12/2026. À supprimer, ce bloc et son appel dans Play (VIctoryLauncher.cs), quand
        // les moteurs ne ralentissent plus la première fois. Revient tant que les shaders du moteur ne sont pas prêts ;
        // une fois prêts, une seule fois par moteur.
        bool FirstLaunchWarning()
        {
            if (UseLarp) return true;
            var key = "first_warned_" + EngineChoice;
            bool prepared = ShadersReady();
            if (prepared && ReadSetting(key) == "1") return true;
            WriteSetting(key, "1"); SaveSettings();
            var engine = UseMandy ? "mandy" : UseVamd ? VamdLabel : "edupode";
            var msg = string.Format(T("Avant de jouer avec {0} :\r\n\r\n•  La première partie, et après chaque mise à jour du moteur, le jeu prépare ses shaders pendant que tu joues : grosse latence, saccades, parfois 1 fps pendant plusieurs minutes. Ce n'est pas ton PC qui est en panne.\r\n\r\n•  Pour l'éviter : « P · Tout préparer » d'abord (10 à 40 minutes, sans jouer), puis Entrée.\r\n\r\n",
                                      "Before playing with {0}:\r\n\r\n•  The first game, and after each engine update, the game prepares its shaders while you play: heavy latency, stutters, sometimes 1 fps for several minutes. Your PC is not broken.\r\n\r\n•  To avoid it: 'P · Prepare all' first (10 to 40 minutes, without playing), then Enter.\r\n\r\n"), engine);
            if (prepared)
            {
                MessageBox.Show(this, msg + T("Tes shaders sont déjà préparés : bonne partie !", "Your shaders are already prepared: have fun!"), T("Premier lancement", "First launch"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
            var r = MessageBox.Show(this, msg + T("Tes shaders ne sont pas encore préparés.\r\n\r\nOui : tout préparer maintenant (conseillé)\r\nNon : jouer quand même\r\nAnnuler : rien faire",
                                                  "Your shaders are not prepared yet.\r\n\r\nYes: prepare all now (recommended)\r\nNo: play anyway\r\nCancel: do nothing"),
                T("Premier lancement", "First launch"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (r == DialogResult.Yes) PrepareEngine();
            return r == DialogResult.No;
        }
    }
}
