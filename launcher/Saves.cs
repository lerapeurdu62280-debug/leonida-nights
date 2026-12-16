// Game saves to share: the title's save folder (data\7952987A\saves, a few hundred KB) exported to a zip on the
// Desktop, or a friend's zip imported over it. The emulated console user is the same on every PC, so a save
// made on one plays on another. Before an import the current saves are kept in a zip of their own
// (%LOCALAPPDATA%\VIctory\save-backups), and nothing is touched while the game runs.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        const string TitleId = "7952987A";

        // Leonida Nights : chaque moteur a ses sauvegardes et ses copies de sécurité, jamais mélangées.
        string SavesDir
        {
            get
            {
                if (UseLarp) return Path.Combine(LarpDataDir, TitleId, "saves");
                if (UseMandy) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Leonida\d3d12\data", TitleId, "saves");
                if (UseVamd) return Path.Combine(VamdDir, "data", TitleId, "saves");
                return Path.Combine(dataDir, TitleId, "saves");
            }
        }
        string SaveBackups { get { return Path.Combine(Path.GetDirectoryName(dataRoot), "save-backups" + (UseLarp ? "-larp" : UseMandy ? "-mandy" : UseVamd ? "-victory-amd" : "")); } }

        // The section on the Hardware & ID page; returns the y below it.
        int SavesSection(Control page, int X, int y, int W)
        {
            page.Controls.Add(new Heading(L("Game saves", "Saves do jogo", "Sauvegardes du jeu")) { Location = new Point(X, y), Width = W });
            y += 34;
            var card = new RoundCard { Location = new Point(X, y), Width = W };
            int cy = 16;
            var intro = Kit.Text(L("Share your progress or play a friend's: export makes a zip on your Desktop; import puts a friend's zip in place (your own saves are kept in a backup first).",
                         "Partilha o teu progresso ou joga o de um amigo: exportar cria um zip no Ambiente de trabalho; importar poe o zip de um amigo no lugar (os teus saves ficam primeiro numa copia de seguranca).",
                         "Partage ta progression ou joue celle d'un ami : exporter crée un zip sur ton Bureau ; importer met le zip d'un ami à la place (tes sauvegardes sont d'abord gardées dans une copie de sécurité)."),
                         Theme.Ui(9.25f), Theme.Soft, Theme.Card, 20, cy, W - 40);
            card.Controls.Add(intro);
            cy += intro.Height + 10;
            // What is there now (read again each time the page is shown).
            var mark = new StatusMark { Location = new Point(20, cy + 2), Size = new Size(20, 20), Kind = 3 };
            var status = new Label { Location = new Point(50, cy), Size = new Size(W - 70, 24), Font = Theme.UiBold(9.25f), BackColor = Theme.Card, ForeColor = Theme.Dim, UseMnemonic = false, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
            card.Controls.Add(mark); card.Controls.Add(status);
            Action showSaves = () => {
                DateTime last = DateTime.MinValue;
                try { if (HasFiles(SavesDir)) last = Directory.EnumerateFiles(SavesDir, "*", SearchOption.AllDirectories).Select(f => File.GetLastWriteTime(f)).Max(); } catch (Exception) { }
                if (last == DateTime.MinValue)
                {
                    mark.Set(3, "");
                    status.ForeColor = Theme.Dim;
                    status.Text = L("No save yet: play until the game saves once.", "Ainda nao ha save: joga ate o jogo gravar uma vez.", "Pas encore de sauvegarde : joue jusqu'à ce que le jeu sauvegarde une fois.");
                }
                else
                {
                    mark.Set(1, "");
                    status.ForeColor = Theme.Text;
                    status.Text = (UseMandy ? T("Moteur mandy · ", "mandy engine · ") : UseVamd ? T("Moteur victory-amd · ", "victory-amd engine · ") : "") + string.Format(L("Your save: last written {0}", "O teu save: ultima gravacao {0}", "Ta sauvegarde : dernière écriture {0}"), last.ToString("g"));
                }
            };
            showSaves();
            card.VisibleChanged += (s, e) => { if (card.Visible) showSaves(); };
            cy += 24 + 14;
            var export = new Pill { Text = L("Export my save", "Exportar o meu save", "Exporter ma sauvegarde"), Size = new Size(200, 38) };
            export.Click += (s, e) => ExportSave();
            var import = new Pill { Text = L("Import a save...", "Importar um save...", "Importer une sauvegarde..."), Size = new Size(200, 38) };
            import.Click += (s, e) => ImportSave();
            var open = new Pill { Text = L("Open the saves folder", "Abrir a pasta dos saves", "Ouvrir le dossier"), Size = new Size(200, 38) };
            open.Click += (s, e) => { Directory.CreateDirectory(SavesDir); try { Process.Start("explorer.exe", "\"" + SavesDir + "\""); } catch (Exception) { } };
            var gallery = new Pill { Text = L("Open the save gallery", "Abrir a galeria de saves", "Ouvrir la galerie"), Size = new Size(200, 38) };
            gallery.Click += (s, e) => OpenUrl(GalleryUrl);
            var restore = new Pill { Text = L("Restore a backup...", "Restaurar uma copia...", "Restaurer une copie..."), Size = new Size(200, 38) };
            restore.Click += (s, e) => RestoreBackup();
            cy = Kit.Row(card, 20, cy, W - 40, export, import, open, gallery, restore);
            // La galerie est celle d'edupode, pour son moteur : cachée avec mandy et victory-amd.
            Action galleryShown = () => { gallery.Visible = !UseLarp && !UseMandy && !UseVamd; };
            galleryShown();
            card.VisibleChanged += (s, e) => { if (card.Visible) galleryShown(); };
            card.Height = cy + 18;
            page.Controls.Add(card);
            return y + card.Height + 16;
        }

        // The public save gallery (server/hardware-worker): to download saves; Leonida Nights sends none.
        const string GalleryUrl = "https://vi-hardware.edupodept.workers.dev/saves";

        static bool HasFiles(string dir) { return Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Any(); }

        // ---------------------------------------------------------------- what a save may hold
        // Exactly the layout the emulator's save module writes (crates\victory-hle\src\modules\xgamesave.rs):
        //   <console user, 16 hex>/<title's GUID>/<container name~16 hex>/v<version>/<0, 1, 2...| manifest>
        // Nothing else is exported or imported: no other name, extension or folder, nothing outside the
        // saves folder, no program or script whatever its name, nothing large. A shared zip with anything
        // more is refused whole, so a save from a stranger cannot bring a virus along (27/11/2026).
        static readonly System.Text.RegularExpressions.Regex SavePath = new System.Text.RegularExpressions.Regex(
            @"^[0-9A-Fa-f]{16}/[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}/[A-Za-z0-9_]{1,64}~[0-9A-Fa-f]{16}/v[0-9]{1,5}/([0-9]{1,4}|manifest)$");
        const string SaveHashes = "vi-save.sha256";
        const long MaxSaveFile = 32L << 20, MaxSaveTotal = 96L << 20;
        const int MaxSaveFiles = 400;

        // Why these bytes cannot be a save file, or null. Programs and scripts are refused by their content,
        // whatever their name: Windows programs (MZ), zips (PK), Linux programs, shortcuts, scripts.
        static string NotSaveBytes(string name, byte[] head, long length)
        {
            if (length > (name.EndsWith("manifest") ? 64 * 1024 : MaxSaveFile)) return "too large";
            if (head.Length >= 2 && head[0] == (byte)'M' && head[1] == (byte)'Z') return "a Windows program";
            if (head.Length >= 2 && head[0] == (byte)'P' && head[1] == (byte)'K') return "an archive";
            if (head.Length >= 4 && head[0] == 0x7F && head[1] == (byte)'E' && head[2] == (byte)'L' && head[3] == (byte)'F') return "a program";
            if (head.Length >= 4 && head[0] == 0x4C && head[1] == 0 && head[2] == 0 && head[3] == 0) return "a shortcut";
            if (head.Length >= 2 && head[0] == (byte)'#' && head[1] == (byte)'!') return "a script";
            var start = System.Text.Encoding.ASCII.GetString(head).TrimStart().ToLowerInvariant();
            foreach (var s in new[] { "@echo", "<script", "<html", "powershell", "function ", "set ws", "createobject(" })
                if (start.StartsWith(s)) return "a script";
            return null;
        }

        static byte[] Head(Stream s, int n)
        {
            var b = new byte[n];
            int got = 0, r;
            while (got < n && (r = s.Read(b, got, n - got)) > 0) got += r;
            Array.Resize(ref b, got);
            return b;
        }

        static string Sha256Of(Stream s)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return string.Concat(sha.ComputeHash(s).Select(x => x.ToString("x2")).ToArray());
        }

        void ExportSave()
        {
            if (!HasFiles(SavesDir)) { MessageBox.Show(this, L("There is no save yet: play until the game saves once.", "Ainda nao ha save: joga ate o jogo gravar uma vez.", "Pas encore de sauvegarde : joue jusqu'à ce que le jeu sauvegarde une fois."), "Leonida Nights"); return; }
            var zip = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "VI-save-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip");
            try
            {
                if (File.Exists(zip)) File.Delete(zip);
                var hashes = new System.Text.StringBuilder();
                int n = 0;
                using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                {
                    foreach (var f in Directory.EnumerateFiles(SavesDir, "*", SearchOption.AllDirectories))
                    {
                        var rel = f.Substring(SavesDir.Length).TrimStart('\\').Replace('\\', '/');
                        // Only the save module's own files go out (a stray file in the folder stays home).
                        if (!SavePath.IsMatch(rel)) continue;
                        z.CreateEntryFromFile(f, rel, CompressionLevel.Optimal);
                        using (var s = File.OpenRead(f)) hashes.Append(Sha256Of(s)).Append("  ").Append(rel).Append('\n');
                        n++;
                    }
                    var e = z.CreateEntry(SaveHashes);
                    using (var w = new StreamWriter(e.Open())) w.Write(hashes.ToString());
                }
                if (n == 0) { File.Delete(zip); MessageBox.Show(this, L("There is no save yet: play until the game saves once.", "Ainda nao ha save: joga ate o jogo gravar uma vez.", "Pas encore de sauvegarde : joue jusqu'à ce que le jeu sauvegarde une fois."), "Leonida Nights"); return; }
                Log(L("Save exported: ", "Save exportado: ", "Sauvegarde exportée : ") + zip);
                try { Process.Start("explorer.exe", "/select,\"" + zip + "\""); } catch (Exception) { }
            }
            catch (Exception ex) { MessageBox.Show(this, L("The save could not be exported: ", "Nao deu para exportar o save: ", "Impossible d'exporter la sauvegarde : ") + ex.Message, "Leonida Nights"); }
        }

        void ImportSave()
        {
            if (State() != GameState.None) { MessageBox.Show(this, L("Close the game first.", "Fecha o jogo primeiro.", "Ferme d'abord le jeu."), "Leonida Nights"); return; }
            string zip;
            using (var d = new OpenFileDialog { Filter = "Zip (*.zip)|*.zip", Title = L("A save exported by the launcher", "Um save exportado pelo launcher", "Une sauvegarde exportée par le launcher") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                zip = d.FileName;
            }
            Directory.CreateDirectory(SaveBackups);
            var incoming = Path.Combine(SaveBackups, "incoming-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            try
            {
                // Every entry checked before anything is written where the game reads.
                string refused = null;
                using (var z = ZipFile.OpenRead(zip))
                {
                    var files = z.Entries.Where(e => !e.FullName.EndsWith("/")).ToList();
                    if (files.Count == 0 || files.Count > MaxSaveFiles + 1) refused = L("it holds no save, or far too many files", "nao tem save, ou tem ficheiros a mais", "il ne contient pas de sauvegarde, ou beaucoup trop de fichiers");
                    else if (files.Sum(e => e.Length) > MaxSaveTotal) refused = L("it is far larger than a save", "e muito maior do que um save", "il est bien plus gros qu'une sauvegarde");
                    Dictionary<string, string> listed = null;
                    var hashEntry = files.FirstOrDefault(e => e.FullName == SaveHashes);
                    if (refused == null && hashEntry != null)
                    {
                        listed = new Dictionary<string, string>(StringComparer.Ordinal);
                        using (var r = new StreamReader(hashEntry.Open()))
                            foreach (var line in r.ReadToEnd().Split('\n'))
                            {
                                var parts = line.Trim().Split(new[] { "  " }, 2, StringSplitOptions.None);
                                if (parts.Length == 2) listed[parts[1]] = parts[0];
                            }
                    }
                    var full = Path.GetFullPath(incoming) + Path.DirectorySeparatorChar;
                    foreach (var e in files)
                    {
                        if (refused != null) break;
                        if (e == hashEntry) continue;
                        var rel = e.FullName.Replace('\\', '/');
                        if (!SavePath.IsMatch(rel)) { refused = string.Format(L("\"{0}\" is not a save file", "\"{0}\" nao e um ficheiro de save", "\"{0}\" n'est pas un fichier de sauvegarde"), rel); break; }
                        string why;
                        using (var s = e.Open()) why = NotSaveBytes(rel, Head(s, 64), e.Length);
                        if (why != null) { refused = string.Format(L("\"{0}\" is {1}", "\"{0}\" e {1}", "\"{0}\" est {1}"), rel, why); break; }
                        var to = Path.GetFullPath(Path.Combine(incoming, rel.Replace('/', Path.DirectorySeparatorChar)));
                        if (!to.StartsWith(full, StringComparison.OrdinalIgnoreCase)) { refused = rel; break; }
                        Directory.CreateDirectory(Path.GetDirectoryName(to));
                        e.ExtractToFile(to, false);
                        if (listed != null)
                        {
                            string want, have;
                            using (var s = File.OpenRead(to)) have = Sha256Of(s);
                            if (!listed.TryGetValue(rel, out want) || want != have) { refused = string.Format(L("\"{0}\" was changed after it was exported", "\"{0}\" foi alterado depois de exportado", "\"{0}\" a été modifié après l'export"), rel); break; }
                        }
                    }
                    if (refused == null && !Directory.Exists(incoming)) refused = L("it holds no save", "nao tem save", "il ne contient pas de sauvegarde");
                }
                if (refused != null)
                {
                    try { if (Directory.Exists(incoming)) Directory.Delete(incoming, true); } catch (Exception) { }
                    Log(L("Save refused: ", "Save recusado: ", "Sauvegarde refusée : ") + refused);
                    MessageBox.Show(this, L("This zip was refused, nothing was changed: ", "Este zip foi recusado, nada foi mudado: ", "Ce zip a été refusé, rien n'a changé : ") + refused + ".\r\n\r\n"
                        + L("Only saves exported by Leonida Nights are taken.", "So sao aceites saves exportados pelo Leonida Nights.", "Seules les sauvegardes exportées par Leonida Nights sont acceptées."), "Leonida Nights", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                var ask = L("Replace your saves with this one? Yours are kept in a backup first (", "Substituir os teus saves por este? Os teus ficam primeiro numa copia de seguranca (", "Remplacer tes sauvegardes par celle-ci ? Les tiennes sont d'abord gardées dans une copie de sécurité (") + SaveBackups + ").";
                if (MessageBox.Show(this, ask, "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { Directory.Delete(incoming, true); return; }
                if (HasFiles(SavesDir))
                {
                    var backup = Path.Combine(SaveBackups, "saves-before-import-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
                    ZipFile.CreateFromDirectory(SavesDir, backup, CompressionLevel.Optimal, false);
                    Directory.Delete(SavesDir, true);
                    Log(L("Your saves were kept in ", "Os teus saves ficaram em ", "Tes sauvegardes sont gardées dans ") + backup);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(SavesDir));
                MoveDirectory(incoming, SavesDir);
                Log(L("Save imported. Press PLAY and load it from the game's menu.", "Save importado. Carrega em JOGAR e abre-o no menu do jogo.", "Sauvegarde importée. Appuie sur PLAY et charge-la depuis le menu du jeu."));
                MessageBox.Show(this, L("Save imported. Press PLAY and load it from the game's menu.", "Save importado. Carrega em JOGAR e abre-o no menu do jogo.", "Sauvegarde importée. Appuie sur PLAY et charge-la depuis le menu du jeu."), "Leonida Nights");
            }
            catch (Exception ex)
            {
                try { if (Directory.Exists(incoming)) Directory.Delete(incoming, true); } catch (Exception) { }
                MessageBox.Show(this, L("The save could not be imported: ", "Nao deu para importar o save: ", "Impossible d'importer la sauvegarde : ") + ex.Message, "Leonida Nights");
            }
        }

        // ---------------------------------------------------------------- automatic backups
        // Before every game the saves are copied to save-backups\auto-<time>.zip (a few hundred KB each; the
        // newest 15 are kept), so a save the game breaks, a crash while it writes, or an import gone wrong can
        // be undone from "Restore a backup...". Nothing is written if the saves did not change since the last one.
        const int AutoBackupsKept = 15;

        // Copie d'avant partie : à part des copies toutes les 5 minutes, pour qu'une session longue ne l'évince jamais.
        void BackupSavesBeforePlay() { BackupSaves("avant-partie", 3); }
        void BackupSavesPeriodic() { BackupSaves("auto", AutoBackupsKept); }

        void BackupSaves(string prefix, int keep)
        {
            string tmp = null;
            try
            {
                if (!HasFiles(SavesDir)) return;
                Directory.CreateDirectory(SaveBackups);
                // Skipped when nothing changed since the newest backup of this kind.
                var newest = new DirectoryInfo(SaveBackups).EnumerateFiles(prefix + "-*.zip").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
                var changed = Directory.EnumerateFiles(SavesDir, "*", SearchOption.AllDirectories).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max();
                if (newest != null && newest.LastWriteTimeUtc >= changed) return;
                var zip = Path.Combine(SaveBackups, prefix + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
                tmp = zip + ".tmp"; // un fichier verrouillé par le jeu ne laisse jamais un zip partiel qui passerait pour la copie la plus récente
                ZipFile.CreateFromDirectory(SavesDir, tmp, CompressionLevel.Optimal, false);
                File.Move(tmp, zip); tmp = null;
                foreach (var old in new DirectoryInfo(SaveBackups).EnumerateFiles(prefix + "-*.zip").OrderByDescending(f => f.LastWriteTimeUtc).Skip(keep))
                    try { old.Delete(); } catch (Exception) { }
            }
            catch (Exception e) { Log(L("Save backup: ", "Copia dos saves: ", "Copie des sauvegardes : ") + e.Message); }
            finally { try { if (tmp != null && File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
        }

        // Directory.Move échoue entre deux disques : on copie puis on supprime. Les fichiers prennent l'heure d'aujourd'hui,
        // sinon la copie d'avant partie les croirait inchangés (ils gardent la date du zip importé).
        static void MoveDirectory(string from, string to)
        {
            try { Directory.Move(from, to); }
            catch (IOException)
            {
                foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(d.Replace(from, to));
                foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(f, f.Replace(from, to), true);
                Directory.Delete(from, true);
            }
            foreach (var f in Directory.GetFiles(to, "*", SearchOption.AllDirectories)) File.SetLastWriteTimeUtc(f, DateTime.UtcNow);
        }

        void RestoreBackup()
        {
            if (State() != GameState.None) { MessageBox.Show(this, L("Close the game first.", "Fecha o jogo primeiro.", "Ferme d'abord le jeu."), "Leonida Nights"); return; }
            var backups = Directory.Exists(SaveBackups) ? new DirectoryInfo(SaveBackups).EnumerateFiles("*.zip").OrderByDescending(f => f.LastWriteTime).ToList() : new List<FileInfo>();
            if (backups.Count == 0) { MessageBox.Show(this, L("There is no backup yet: one is made before every game.", "Ainda nao ha copias: e feita uma antes de cada jogo.", "Pas encore de copie : une est faite avant chaque partie."), "Leonida Nights"); return; }
            using (var f = Dialog(L("Restore a backup", "Restaurar uma copia", "Restaurer une copie"), 580, 520))
            {
                const int pad = 24, fw = 532;
                var intro = Kit.Text(L("Your saves as they were before each game (newest first). The current ones are kept in a backup too.",
                             "Os teus saves como estavam antes de cada jogo (os mais recentes primeiro). Os atuais tambem ficam numa copia.",
                             "Tes sauvegardes telles qu'avant chaque partie (les plus récentes d'abord). Les actuelles sont aussi gardées."),
                             Theme.Ui(9.5f), Theme.Soft, Theme.Back, pad, 20, fw);
                f.Controls.Add(intro);
                int ly = 20 + intro.Height + 12;
                var listCard = new RoundCard { Location = new Point(pad, ly), Size = new Size(fw, 330) };
                var list = new ThemedList { Location = new Point(8, 8), Size = new Size(fw - 16, 314) };
                listCard.Controls.Add(list);
                f.Controls.Add(listCard);
                foreach (var b in backups)
                    list.Items.Add(b.LastWriteTime.ToString("g") + "   " + (b.Name.StartsWith("auto-") || b.Name.StartsWith("avant-partie-") ? L("before a game", "antes de um jogo", "avant une partie") : L("before an import", "antes de importar", "avant un import")) + "   " + Math.Max(1, b.Length / 1024) + " KB");
                list.SelectedIndex = 0;
                var ok = new Pill { Main = true, Text = L("Restore", "Restaurar", "Restaurer"), Size = new Size(180, 40) };
                var cancel = new Pill { Text = L("Cancel", "Cancelar", "Annuler"), Size = new Size(150, 40) };
                ok.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                cancel.Click += (s, e) => f.Close();
                int by = Kit.Row(f, pad, listCard.Bottom + 16, fw, ok, cancel);
                f.ClientSize = new Size(580, by + 22);
                if (f.ShowDialog(this) != DialogResult.OK || list.SelectedIndex < 0) return;
                var chosen = backups[list.SelectedIndex].FullName;
                try
                {
                    if (HasFiles(SavesDir))
                    {
                        var keep = Path.Combine(SaveBackups, "saves-before-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
                        ZipFile.CreateFromDirectory(SavesDir, keep, CompressionLevel.Optimal, false);
                        Directory.Delete(SavesDir, true);
                    }
                    Directory.CreateDirectory(SavesDir);
                    ZipFile.ExtractToDirectory(chosen, SavesDir);
                    Log(L("Saves restored from ", "Saves restaurados de ", "Sauvegardes restaurées depuis ") + Path.GetFileName(chosen));
                    MessageBox.Show(this, L("Saves restored. Press PLAY and load from the game's menu.", "Saves restaurados. Carrega em JOGAR e abre-os no menu do jogo.", "Sauvegardes restaurées. Appuie sur PLAY et charge-les depuis le menu du jeu."), "Leonida Nights");
                }
                catch (Exception ex) { MessageBox.Show(this, L("The backup could not be restored: ", "Nao deu para restaurar a copia: ", "Impossible de restaurer la copie : ") + ex.Message, "Leonida Nights"); }
            }
        }
    }
}
