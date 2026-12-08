// Leonida Nights : le compilateur de shaders du menu Outils. Compile un shader GLSL (glslc) ou HLSL (DXC) du joueur
// en SPIR-V (Vulkan) ou en DXIL (Direct3D 12). Les deux outils viennent du Vulkan SDK, installé avec winget.
// Aucun shader n'est livré avec le lanceur : le joueur donne les siens, déjà lisibles sur disque.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // Le dossier Bin du Vulkan SDK : la variable VULKAN_SDK que son installeur pose, sinon le plus récent de C:\VulkanSDK.
        internal static string VulkanBin()
        {
            string sdk = Environment.GetEnvironmentVariable("VULKAN_SDK", EnvironmentVariableTarget.Machine) ?? Environment.GetEnvironmentVariable("VULKAN_SDK");
            if (string.IsNullOrEmpty(sdk) || !Directory.Exists(sdk))
            {
                try { sdk = Directory.GetDirectories(@"C:\VulkanSDK").OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase).FirstOrDefault(); }
                catch (Exception) { sdk = null; }
            }
            string bin = sdk == null ? null : Path.Combine(sdk, "Bin");
            return bin != null && Directory.Exists(bin) ? bin : null;
        }

        // Les arguments de glslc ou de dxc pour un fichier source ; null si l'extension n'est pas connue.
        // Un GLSL se reconnaît à .vert .frag .comp .geom .tesc .tese ; un HLSL à .hlsl (profil et point d'entrée demandés).
        internal static string ShaderArgs(string src, string outFile, string hlslProfile, string hlslEntry, bool spirv, out string tool)
        {
            string ext = Path.GetExtension(src).ToLowerInvariant();
            if (new[] { ".vert", ".frag", ".comp", ".geom", ".tesc", ".tese" }.Contains(ext))
            { tool = "glslc.exe"; return "\"" + src + "\" -o \"" + outFile + "\""; }
            if (ext == ".hlsl")
            {
                tool = "dxc.exe";
                if (!System.Text.RegularExpressions.Regex.IsMatch(hlslProfile ?? "", @"^(vs|ps|cs|gs|hs|ds)_6_[0-9]$") || !System.Text.RegularExpressions.Regex.IsMatch(hlslEntry ?? "", @"^[A-Za-z_][A-Za-z0-9_]*$")) return null;
                return "-T " + hlslProfile + " -E " + hlslEntry + (spirv ? " -spirv" : "") + " \"" + src + "\" -Fo \"" + outFile + "\"";
            }
            tool = null; return null;
        }

        void ShaderInstall()
        {
            if (VulkanBin() != null && MessageBox.Show(this, T("Le Vulkan SDK est déjà installé. Le réinstaller ou le mettre à jour ?", "The Vulkan SDK is already installed. Reinstall or update it?"), "Shaders", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Log(T("Installation du Vulkan SDK (glslc + DXC) avec winget…", "Installing the Vulkan SDK (glslc + DXC) with winget…"));
            new System.Threading.Thread(() =>
            {
                int rc = WingetRun("install --id KhronosGroup.VulkanSDK -e --silent --accept-source-agreements --accept-package-agreements", null);
                bool good = rc == 0 || WingetNothingToDo.Contains(rc);
                Log(good ? T("Vulkan SDK prêt. Rouvre le menu pour compiler un shader.", "Vulkan SDK ready. Reopen the menu to compile a shader.") : T("Le Vulkan SDK n'a pas pu s'installer (winget : code ", "The Vulkan SDK could not be installed (winget code ") + rc.ToString("X8") + ").");
            }) { IsBackground = true }.Start();
        }

        void ShaderCompile()
        {
            string bin = VulkanBin();
            if (bin == null) { MessageBox.Show(this, T("Le compilateur n'est pas installé : choisis d'abord « Installer le compilateur ».", "The compiler is not installed: choose \"Install the compiler\" first."), "Shaders", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string src;
            using (var dlg = new OpenFileDialog { Title = T("Shader à compiler", "Shader to compile"), Filter = "Shaders|*.vert;*.frag;*.comp;*.geom;*.tesc;*.tese;*.hlsl|*.*|*.*" })
            { if (dlg.ShowDialog(this) != DialogResult.OK) return; src = dlg.FileName; }
            string profile = null, entry = null; bool spirv = true;
            if (Path.GetExtension(src).Equals(".hlsl", StringComparison.OrdinalIgnoreCase))
            {
                profile = Microsoft.VisualBasic.Interaction.InputBox(T("Profil du shader (vs_6_0, ps_6_0, cs_6_0…)", "Shader profile (vs_6_0, ps_6_0, cs_6_0…)"), "HLSL", "ps_6_0");
                if (string.IsNullOrWhiteSpace(profile)) return;
                entry = Microsoft.VisualBasic.Interaction.InputBox(T("Point d'entrée", "Entry point"), "HLSL", "main");
                if (string.IsNullOrWhiteSpace(entry)) return;
                spirv = MessageBox.Show(this, T("Oui : SPIR-V (Vulkan). Non : DXIL (Direct3D 12).", "Yes: SPIR-V (Vulkan). No: DXIL (Direct3D 12)."), "HLSL", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            }
            string outFile = src + (spirv ? ".spv" : ".dxil"), tool;
            string args = ShaderArgs(src, outFile, profile == null ? null : profile.Trim(), entry == null ? null : entry.Trim(), spirv, out tool);
            if (args == null) { MessageBox.Show(this, T("Extension ou profil non reconnu (.vert .frag .comp .geom .tesc .tese .hlsl).", "Unknown extension or profile (.vert .frag .comp .geom .tesc .tese .hlsl)."), "Shaders", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            string exe = Path.Combine(bin, tool);
            if (!File.Exists(exe)) { MessageBox.Show(this, tool + T(" est introuvable dans ", " was not found in ") + bin, "Shaders", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            string text; int rc;
            using (var p = Process.Start(psi)) { text = p.StandardError.ReadToEnd() + p.StandardOutput.ReadToEnd(); p.WaitForExit(); rc = p.ExitCode; }
            Log("shader " + Path.GetFileName(src) + " : " + (rc == 0 ? "OK" : "code " + rc));
            MessageBox.Show(this, rc == 0 ? T("Compilé : ", "Compiled: ") + outFile + (text.Trim().Length > 0 ? "\n\n" + text.Trim() : "") : T("Échec de la compilation :\n\n", "Compilation failed:\n\n") + text.Trim(), "Shaders", MessageBoxButtons.OK, rc == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
    }
}
