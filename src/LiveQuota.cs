using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

// Run Read on a worker thread. QuotaRing does not read credentials or persist
// account responses. Codex itself manages its existing sign-in and service calls.
public static class LiveQuota
{
    const int TimeoutMs = 15000;
    const string Packages = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
    static readonly Regex PackageName = new Regex(
        @"^OpenAI\.Codex_(\d+\.\d+\.\d+\.\d+)_(?:x64|arm64|x86)__2p2nqsd0c76g0$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Only use executables inside the installed desktop application's package.
    // Never run an unqualified codex.exe, a shell command, or a PATH shim.
    static string FromPackage(string directory)
    {
        if (String.IsNullOrEmpty(directory)) return null;
        directory = Path.GetFullPath(directory).TrimEnd('\\');
        if (!PackageName.IsMatch(Path.GetFileName(directory))) return null;
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
            programs = Environment.GetEnvironmentVariable("ProgramW6432") ?? programs;
        if (String.IsNullOrEmpty(programs) || !String.Equals(Path.GetDirectoryName(directory),
            Path.Combine(programs, "WindowsApps"), StringComparison.OrdinalIgnoreCase)) return null;
        string exe = Path.Combine(directory, @"app\resources\codex.exe");
        return File.Exists(exe) ? exe : null;
    }

    public static string FindCli()
    {
        try
        {
            // The package key is readable even if listing WindowsApps is denied.
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Packages))
            {
                Version newest = null;
                string best = null;
                if (key != null) foreach (string name in key.GetSubKeyNames())
                {
                    Match m = PackageName.Match(name);
                    Version v;
                    if (!m.Success || !Version.TryParse(m.Groups[1].Value, out v)
                        || (newest != null && v <= newest)) continue;
                    using (RegistryKey pkg = key.OpenSubKey(name))
                    {
                        if (pkg == null) continue;
                        string exe = FromPackage(pkg.GetValue("PackageRootFolder") as string);
                        if (exe != null) { best = exe; newest = v; }
                    }
                }
                if (best != null) return best;
            }
        }
        catch { }
        try
        {
            string candidate = null;
            foreach (Process process in Process.GetProcessesByName("Codex"))
            {
                using (process) try
                {
                    if (candidate != null) continue;
                    DirectoryInfo folder = new FileInfo(process.MainModule.FileName).Directory;
                    if (folder.Name.Equals("resources", StringComparison.OrdinalIgnoreCase)) folder = folder.Parent;
                    if (folder.Name.Equals("app", StringComparison.OrdinalIgnoreCase))
                        candidate = FromPackage(folder.Parent.FullName);
                }
                catch { }
            }
            return candidate;
        }
        catch { return null; }
    }

    static void Send(Process p, string json)
    {
        byte[] line = Encoding.UTF8.GetBytes(json + "\n");
        Stream stream = p.StandardInput.BaseStream;
        stream.Write(line, 0, line.Length);
        stream.Flush();
    }

    static string Reply(Process p, int id, Stopwatch clock)
    {
        var parser = new JavaScriptSerializer();
        while (clock.ElapsedMilliseconds < TimeoutMs)
        {
            var read = p.StandardOutput.ReadLineAsync();
            if (!read.Wait(Math.Max(0, TimeoutMs - (int)clock.ElapsedMilliseconds))) return null;
            string line = read.Result;
            if (line == null) return null;
            var msg = parser.DeserializeObject(line) as Dictionary<string, object>;
            object messageId, result;
            if (msg == null || !msg.TryGetValue("id", out messageId)
                || !Object.Equals(messageId, id) || msg.ContainsKey("method")) continue;
            if (msg.ContainsKey("error") || !msg.TryGetValue("result", out result)
                || !(result is Dictionary<string, object>)) return null;
            return line;
        }
        return null;
    }

    static string Query(string exe, Stopwatch clock)
    {
        var info = new ProcessStartInfo(exe, "app-server --listen stdio://") {
            UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(exe),
            RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8
        };
        using (Process p = Process.Start(info))
        {
            if (p == null) return null;
            try
            {
                p.BeginErrorReadLine();  // Drain stderr without logging it.
                Send(p, @"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""quotaring"",""title"":""QuotaRing"",""version"":""1.0.0""}}}");
                if (Reply(p, 1, clock) == null) return null;
                Send(p, @"{""method"":""initialized""}");
                Send(p, @"{""id"":2,""method"":""account/rateLimits/read""}");
                return Reply(p, 2, clock);
            }
            finally
            {
                try { p.StandardInput.Close(); } catch { }
                try
                {
                    int wait = Math.Max(0, Math.Min(1500, TimeoutMs - (int)clock.ElapsedMilliseconds));
                    if (!p.WaitForExit(wait)) p.Kill();
                }
                catch { }
            }
        }
    }

    public static string Read()
    {
        bool available;
        return Read(out available);
    }

    public static string Read(out bool available)
    {
        available = false;
        try
        {
            Stopwatch clock = Stopwatch.StartNew();
            string exe = FindCli();
            available = exe != null;
            if (available && clock.ElapsedMilliseconds < TimeoutMs) return Query(exe, clock);
        }
        catch { }
        return null;
    }
}
