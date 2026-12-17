// Lanceur en administrateur (par exemple relancé ainsi pour le ventilateur NVIDIA) : le moteur ne doit jamais hériter de ces droits, il
// serait chargé depuis un dossier que l'utilisateur peut modifier. On le démarre donc avec le jeton NON élevé du bureau (celui d'explorer.exe,
// CreateProcessWithTokenW), la sortie du jeu étant écrite dans le journal par cmd.exe. Échec = pas de jeu : jamais de repli en administrateur.
using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace VIctoryLauncher
{
    static class Unelevated
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct STARTUPINFO
        {
            public int cb; public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr hWnd, out int pid);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("advapi32.dll", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr token, int access, IntPtr attrs, int impersonation, int type, out IntPtr dup);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr token, int cls, out int info, int length, out int returned);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CreateProcessWithTokenW(IntPtr token, int logonFlags, string app, StringBuilder cmd, int flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

        // cmd.exe écrit la sortie du jeu dans le journal ; /s retire le premier et le dernier guillemet.
        internal static string CommandLine(ProcessStartInfo psi, string log)
        {
            if (psi.FileName.IndexOf('%') >= 0 || (psi.Arguments ?? "").IndexOf('%') >= 0 || log.IndexOf('%') >= 0)
                throw new InvalidOperationException("Caractère « % » refusé dans la commande du moteur. / '%' refused in the engine command.");
            return "cmd.exe /d /s /c \"\"" + psi.FileName + "\" " + psi.Arguments + " >> \"" + log + "\" 2>&1\"";
        }

        internal static string EnvBlock(StringDictionary env)
        {
            var sb = new StringBuilder();
            foreach (var k in env.Keys.Cast<string>().OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) sb.Append(k).Append('=').Append(env[k]).Append('\0');
            return sb.Append('\0').ToString();
        }

        // Renvoie le numéro du processus (cmd.exe). Lève une exception si le jeton du bureau est introuvable, élevé lui aussi, ou refusé.
        internal static int Start(string commandLine, string workDir, string envBlock)
        {
            IntPtr proc = IntPtr.Zero, tok = IntPtr.Zero, dup = IntPtr.Zero, env = IntPtr.Zero;
            try
            {
                int pid; IntPtr shell = GetShellWindow();
                if (shell == IntPtr.Zero || GetWindowThreadProcessId(shell, out pid) == 0) throw new InvalidOperationException("Bureau Windows introuvable. / Windows desktop not found.");
                proc = OpenProcess(0x0400, false, pid); // PROCESS_QUERY_INFORMATION
                if (proc == IntPtr.Zero || !OpenProcessToken(proc, 0x0002, out tok)) throw new Win32Exception(Marshal.GetLastWin32Error());
                if (!DuplicateTokenEx(tok, 0xF01FF, IntPtr.Zero, 2, 1, out dup)) throw new Win32Exception(Marshal.GetLastWin32Error());
                int elevated, got;
                if (!GetTokenInformation(dup, 20, out elevated, 4, out got)) throw new Win32Exception(Marshal.GetLastWin32Error()); // TokenElevation
                if (elevated != 0) throw new InvalidOperationException("Le bureau lui-même est en administrateur : impossible de baisser les droits. / The desktop itself is elevated: cannot lower the rights.");
                var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
                env = Marshal.StringToHGlobalUni(envBlock);
                PROCESS_INFORMATION pi;
                if (!CreateProcessWithTokenW(dup, 0, null, new StringBuilder(commandLine), 0x08000400, env, workDir, ref si, out pi)) throw new Win32Exception(Marshal.GetLastWin32Error()); // CREATE_NO_WINDOW | CREATE_UNICODE_ENVIRONMENT
                CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
                return pi.dwProcessId;
            }
            finally
            {
                if (env != IntPtr.Zero) Marshal.FreeHGlobal(env);
                if (dup != IntPtr.Zero) CloseHandle(dup);
                if (tok != IntPtr.Zero) CloseHandle(tok);
                if (proc != IntPtr.Zero) CloseHandle(proc);
            }
        }
    }
}
