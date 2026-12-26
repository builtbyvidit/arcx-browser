// arcX Browser launcher for Windows. https://arcx.live
// Compiles with the C# compiler that ships with the .NET Framework (csc.exe v4, C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Security.AccessControl;
using System.Security.Principal;

[assembly: System.Reflection.AssemblyTitle("arcX Browser")]
[assembly: System.Reflection.AssemblyProduct("arcX Browser")]
[assembly: System.Reflection.AssemblyDescription("Five browsing modes on Tor and Brave. arcx.live")]
[assembly: System.Reflection.AssemblyVersion("0.7.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.7.0.0")]

internal enum Mode { Daily = 0, MaxPrivacy = 1, LowRam = 2, LowStorage = 3, Power = 4 }

internal sealed class ModeInfo
{
    public Mode Mode;
    public string Key, Title, Description;
    public string[] Facts; // label, value, label, value, ...
    public ModeInfo(Mode mode, string key, string title, string description, params string[] facts)
    {
        Mode = mode; Key = key; Title = title; Description = description; Facts = facts;
    }
}

internal sealed class SearchEngine
{
    public string Name, Home, Query;
    public SearchEngine(string name, string home, string query) { Name = name; Home = home; Query = query; }
}

internal sealed class UseCase
{
    public string Text, Short;
    public Mode Mode;
    public UseCase(string text, string shortText, Mode mode) { Text = text; Short = shortText; Mode = mode; }
}

internal static class Arcx
{
    public const string Website = "https://arcx.live";
    public const string Releases = "https://github.com/builtbyvidit/arcx-browser/releases/latest";

    // Puts arcX on the desktop and in the Start menu. Running it again points both at this copy.
    public static bool AddShortcuts()
    {
        foreach (var folder in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs })
            if (!CreateShortcut(Path.Combine(Environment.GetFolderPath(folder), "arcX.lnk"), "", Application.ExecutablePath, "arcX Browser")) return false;
        return true;
    }

    public static bool CreateShortcut(string path, string arguments, string icon, string description)
    {
        try
        {
            string exe = Application.ExecutablePath;
            Type type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) return false;
            object link = type.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, Activator.CreateInstance(type), new object[] { path });
            SetComProperty(link, "TargetPath", exe);
            SetComProperty(link, "Arguments", arguments);
            SetComProperty(link, "WorkingDirectory", Path.GetDirectoryName(exe));
            SetComProperty(link, "IconLocation", icon + ",0");
            SetComProperty(link, "Description", description);
            link.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, link, null);
            return true;
        }
        catch (System.Reflection.TargetInvocationException) { return false; }
        catch (COMException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private static void SetComProperty(object target, string name, string value)
    {
        target.GetType().InvokeMember(name, System.Reflection.BindingFlags.SetProperty, null, target, new object[] { value });
    }

    public static readonly ModeInfo[] Modes = {
        new ModeInfo(Mode.Daily, "daily", "Daily Use",
            "Balanced browsing for everyday tasks, streaming, shopping and research. Ads and trackers are blocked before they load.",
            "Engine", "Brave · Shields on", "Your IP", "Visible to sites", "Ads", "Blocked"),
        new ModeInfo(Mode.MaxPrivacy, "max", "Max Privacy",
            "Every page goes through three Tor relays. Your Wi-Fi can’t see where you go and sites can’t see your IP. Slower, and some sites block Tor.",
            "Engine", "Tor · Firefox", "Your IP", "Hidden from sites", "History", "Never kept"),
        new ModeInfo(Mode.LowRam, "lowram", "Low RAM",
            "For older laptops and long sessions with many tabs. Fewer background processes keep memory use down under load.",
            "Engine", "Brave · Shields on", "Processes", "Capped at 3", "Ads", "Blocked"),
        new ModeInfo(Mode.LowStorage, "lowstorage", "Low Storage",
            "For nearly full drives. A small cache in a throwaway profile, and arcX deletes all of it when you close the window.",
            "Engine", "Brave · Shields on", "Disk cache", "16 MB max", "On close", "Everything deleted"),
        new ModeInfo(Mode.Power, "power", "Power",
            "For dev tools, heavy web apps and video work. GPU rasterization is on and background tabs are never throttled.",
            "Engine", "Brave · Shields on", "GPU", "Rasterization on", "Background tabs", "Full speed")
    };

    // Tile icon and one-line summary for each mode, in Modes order.
    public static readonly string[] Icons = { "globe", "shield", "chip", "drive", "bolt" };
    public static readonly string[] Taglines = { "Everyday browsing", "Hides your IP", "Older laptops", "Nearly full drives", "Heavy web apps" };
    public static readonly string[] TipIcons = { "person", "split", "window", "download", "refresh", "eye" };

    public static readonly SearchEngine[] Engines = {
        new SearchEngine("DuckDuckGo", "https://duckduckgo.com/", "https://duckduckgo.com/?q="),
        new SearchEngine("Brave Search", "https://search.brave.com/", "https://search.brave.com/search?q="),
        new SearchEngine("Startpage", "https://www.startpage.com/", "https://www.startpage.com/do/search?q="),
        new SearchEngine("Mojeek", "https://www.mojeek.com/", "https://www.mojeek.com/search?q="),
        new SearchEngine("Google", "https://www.google.com/", "https://www.google.com/search?q="),
        new SearchEngine("Bing", "https://www.bing.com/", "https://www.bing.com/search?q=")
    };

    // Onboarding answers. Only used to pick a starting mode: never saved, never sent.
    public static readonly UseCase[] UseCases = {
        new UseCase("Journalism or sensitive research", "sensitive research", Mode.MaxPrivacy),
        new UseCase("Everyday browsing, streaming, or shopping", "everyday browsing", Mode.Daily),
        new UseCase("Studying on a low-memory laptop", "a low-memory laptop", Mode.LowRam),
        new UseCase("Development, design, or marketing", "development and design", Mode.Power),
        new UseCase("Office work or handling multiple clients", "office work", Mode.Daily),
        new UseCase("A device running out of disk space", "a nearly full drive", Mode.LowStorage)
    };

    private static string DataRoot
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "arcX"); }
    }

    private static string SessionsRoot { get { return Path.Combine(DataRoot, "sessions"); } }
    public static string SettingsFile { get { return Path.Combine(DataRoot, "settings.ini"); } }
    private static string AppRoot { get { return AppDomain.CurrentDomain.BaseDirectory; } }

    public static string TorBrowser { get { return Path.Combine(AppRoot, "engines", "tor", "Browser", "firefox.exe"); } }
    private static string TorDaemon { get { return Path.Combine(AppRoot, "engines", "tor", "Browser", "TorBrowser", "Tor", "tor.exe"); } }
    public static bool HasTor { get { return File.Exists(TorBrowser) && File.Exists(TorDaemon); } }

    // BetterTab (MIT, by Rahul Codes) is the home page in Daily Use and Power.
    public static string BetterTabDir { get { return Path.Combine(AppRoot, "extensions", "bettertab"); } }
    public static bool HasBetterTab { get { return File.Exists(Path.Combine(BetterTabDir, "manifest.json")); } }

    public static bool SupportsBetterTab(Mode mode) { return mode == Mode.Daily || mode == Mode.Power; }
    public static bool AlwaysForgets(Mode mode) { return mode == Mode.MaxPrivacy || mode == Mode.LowStorage; }

    // Ways people are identified even though Tor hides their IP address. Title, text, title, text, ...
    public static readonly string[] Tips = {
        "Don’t sign in as yourself", "A login or your real name tells the site who you are, whatever your IP address is.",
        "Keep your lives apart", "Don’t do personal and private browsing at the same time. Matching times can link the two.",
        "Leave the window as it is", "Don’t resize it or add extensions. Looking like every other Tor user is what protects you.",
        "Be careful with downloads", "Files opened in other apps can connect without Tor and reveal your IP. Go offline first.",
        "Start fresh between tasks", "Use New Identity in Tor’s menu before you switch to something unrelated.",
        "Your network can see Tor", "Only that you use Tor, not which sites. A bridge, in Tor’s connection settings, helps hide that."
    };

    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--mcp")
        {
            SweepStaleSessions();
            return AgentServer.Run(args.Length > 1 && args[1] == "--headless");
        }
        if (args.Length == 2 && args[0] == "--app") return Apps.Open(args[1]) ? 0 : 1;
        // From Windows, when another app opens a link. Everything after --open is the address, never an option.
        string opened = args.Length > 1 && args[0] == "--open" ? string.Join(" ", args, 1, args.Length - 1) : null;
        if (opened != null) args = new string[0];

        string mode = null, url = null, render = null, theme = null;
        bool onboarding = false, tips = false, safest = false;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a == "--check-install") return HasTor ? 0 : 1;
            if (a == "--write-icon" && i + 1 < args.Length) { WriteIcon(args[++i], size => Theme.MakeMark(size, true)); return 0; }
            if (a == "--mode" && i + 1 < args.Length) mode = args[++i];
            else if (a == "--url" && i + 1 < args.Length) url = args[++i];
            else if (a == "--render" && i + 1 < args.Length) render = args[++i];
            else if (a == "--theme" && i + 1 < args.Length) theme = args[++i];
            else if (a == "--onboarding") onboarding = true;
            else if (a == "--tips") tips = true;
            else if (a == "--safest") safest = true;
        }

        if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        SweepStaleSessions();
        if (theme != null ? theme == "dark" : Theme.WindowsUsesDark()) Theme.UseDark();

        if (opened != null) return OpenLink(opened);
        if (render != null) return RenderMenu(render, onboarding, tips, mode);

        if (mode != null)
        {
            // Direct launch for shortcuts: arcX.exe --mode daily|max|lowram|lowstorage|power [--url https://...] [--safest]
            ModeInfo info = null;
            foreach (var m in Modes) if (string.Equals(m.Key, mode, StringComparison.OrdinalIgnoreCase)) info = m;
            if (info == null) { Fail("Unknown mode \"" + mode + "\". Use daily, max, lowram, lowstorage or power."); return 2; }
            string target = null;
            if (url != null && (target = NormalizeUrl(url)) == null) { Fail("arcX only opens http and https addresses."); return 2; }
            return LaunchAndWait(info.Mode, target, AlwaysForgets(info.Mode), true, safest ? true : (bool?)null, null) ? 0 : 1;
        }

        Application.Run(new Menu(!File.Exists(SettingsFile) || onboarding));
        return 0;
    }

    private static int OpenLink(string address)
    {
        string url = NormalizeUrl(address);
        if (url == null) { Fail("arcX only opens http and https addresses."); return 2; }
        var settings = LoadSettings();
        if (IsOn(settings, "clean")) url = Links.Clean(url);
        Mode? mode = Links.ModeFor(url);
        if (mode == null && !IsOn(settings, "ask"))
        {
            string raw;
            int value;
            mode = settings.TryGetValue("mode", out raw) && int.TryParse(raw, out value) && value >= 0 && value < Modes.Length ? (Mode)value : Mode.Daily;
        }
        if (mode == null) { Application.Run(new Menu(false, url)); return 0; }
        return LaunchAndWait(mode.Value, url, AlwaysForgets(mode.Value) || IsOn(settings, "forget"), IsOn(settings, "newtab"), null, null) ? 0 : 1;
    }

    // Every switch in arcX is on until the user turns it off.
    public static bool IsOn(Dictionary<string, string> settings, string name)
    {
        string raw;
        return !settings.TryGetValue(name, out raw) || raw != "0";
    }

    private static int RenderMenu(string path, bool onboarding, bool tips, string mode)
    {
        using (var form = new Menu(onboarding))
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-6000, -6000);
            form.ShowInTaskbar = false;
            form.Show();
            for (int i = 0; i < Modes.Length; i++) if (string.Equals(Modes[i].Key, mode, StringComparison.OrdinalIgnoreCase)) form.Choose(i);
            if (tips) form.ShowTips();
            Application.DoEvents();
            using (var bitmap = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                Point client = form.PointToScreen(Point.Empty);
                var area = new Rectangle(client.X - form.Left, client.Y - form.Top, form.ClientSize.Width, form.ClientSize.Height);
                using (var content = bitmap.Clone(area, bitmap.PixelFormat)) content.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            form.Close();
        }
        return 0;
    }

    // Writes an .ico with PNG entries, for arcX.exe itself and for web apps.
    public static void WriteIcon(string path, Func<int, Bitmap> draw)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        var images = new List<byte[]>();
        foreach (int size in sizes)
            using (var bitmap = draw(size))
            using (var ms = new MemoryStream())
            {
                bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                images.Add(ms.ToArray());
            }
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                byte dim = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                w.Write(dim); w.Write(dim); w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (var image in images) w.Write(image);
        }
    }

    public static void Fail(string message)
    {
        MessageBox.Show(message, "arcX", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // Turns typed text into an http(s) URL: an address if it looks like one, otherwise a search.
    public static string BuildTarget(SearchEngine engine, string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) return engine.Home;
        string asUrl = NormalizeUrl(text);
        if (asUrl != null) return asUrl;
        return engine.Query + Uri.EscapeDataString(text);
    }

    public static string NormalizeUrl(string text)
    {
        text = text.Trim();
        if (text.IndexOf(' ') >= 0) return null;
        bool hasScheme = text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                      || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (!hasScheme && (text.IndexOf('.') <= 0 || text.IndexOf("://", StringComparison.Ordinal) >= 0)) return null;
        Uri uri;
        if (!Uri.TryCreate(hasScheme ? text : "https://" + text, UriKind.Absolute, out uri)) return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return null;
        if (!hasScheme && uri.Host.IndexOf('.') < 0) return null;
        // AbsoluteUri is percent-encoded, so it can't break out of the quoted argument.
        return uri.AbsoluteUri;
    }

    public static string FindBrave()
    {
        foreach (var folder in new[] {
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.LocalApplicationData })
        {
            string root = Environment.GetFolderPath(folder);
            if (string.IsNullOrEmpty(root)) continue;
            string exe = Path.Combine(root, "BraveSoftware", "Brave-Browser", "Application", "brave.exe");
            if (File.Exists(exe)) return exe;
        }
        return null;
    }

    // Starts the chosen mode. When the session uses a throwaway profile, blocks until the
    // browser closes and then deletes that profile. onStarted runs once the browser is up.
    // safest: true/false switches Tor's Safest level on/off first; null leaves Tor's own setting alone.
    public static bool LaunchAndWait(Mode mode, string target, bool forget, bool betterTab, bool? safest, Action onStarted)
    {
        string tempProfile = null;
        ProcessStartInfo start;

        if (mode == Mode.MaxPrivacy)
        {
            if (!HasTor)
            {
                Fail("This arcX build doesn't include the Tor engine. Get the full build from arcx.live for Max Privacy.");
                return false;
            }
            NormalizeTorPermissions();
            // Never open at a weaker level than the one asked for.
            if (safest.HasValue && !SetTorSafest(safest.Value)) return false;
            start = new ProcessStartInfo(TorBrowser, target == null ? "" : Quote(target));
            // Keep Tor's bundled network configuration even if the shell has TOR_* overrides.
            var remove = new List<string>();
            foreach (string key in start.EnvironmentVariables.Keys)
                if (key.StartsWith("TOR_", StringComparison.OrdinalIgnoreCase)) remove.Add(key);
            foreach (string key in remove) start.EnvironmentVariables.Remove(key);
        }
        else
        {
            string brave = FindBrave();
            if (brave == null)
            {
                Fail("This mode runs on the Brave engine. Install Brave from brave.com/download, then open arcX again.");
                return false;
            }

            string profile;
            if (forget || AlwaysForgets(mode))
            {
                tempProfile = NewSessionFolder();
                profile = tempProfile;
            }
            else
            {
                profile = Path.Combine(DataRoot, "profiles", mode == Mode.Power ? "power" : mode == Mode.LowRam ? "lowram" : "daily");
            }
            Directory.CreateDirectory(profile);

            var a = new List<string> { "--user-data-dir=" + Quote(profile), "--no-first-run", "--no-default-browser-check" };
            bool loadBetterTab = betterTab && SupportsBetterTab(mode) && HasBetterTab;
            // Brave turns extensions off in private windows. With BetterTab on, the throwaway
            // profile opens as a normal window instead; arcX still deletes it on close.
            if (tempProfile != null && !loadBetterTab) a.Add("--incognito");
            if (loadBetterTab) a.Add("--load-extension=" + Quote(BetterTabDir));

            if (mode == Mode.LowRam)
            {
                a.Add("--renderer-process-limit=3");
            }
            else if (mode == Mode.LowStorage)
            {
                a.Add("--disk-cache-size=16777216");
                a.Add("--disable-gpu-shader-disk-cache");
            }
            else if (mode == Mode.Power)
            {
                a.Add("--enable-gpu-rasterization");
                a.Add("--enable-zero-copy");
                a.Add("--disable-renderer-backgrounding");
                a.Add("--disable-background-timer-throttling");
            }
            if (target != null) a.Add(Quote(target));
            start = new ProcessStartInfo(brave, string.Join(" ", a.ToArray()));
        }

        start.UseShellExecute = false;
        start.WorkingDirectory = Path.GetDirectoryName(start.FileName);

        Process process;
        try { process = Process.Start(start); }
        catch (System.ComponentModel.Win32Exception error)
        {
            Fail("Could not open arcX: " + error.Message);
            DeleteProfile(tempProfile);
            return false;
        }
        if (onStarted != null) onStarted();

        if (tempProfile != null && process != null)
        {
            using (process) process.WaitForExit();
            DeleteProfile(tempProfile);
        }
        else if (process != null)
        {
            process.Dispose();
        }
        return true;
    }

    // Tor Browser's sandboxed helper processes fail to start when the engine inherits unusual
    // permissions (for example app-container entries other software adds to the user folder).
    // Give arcX's own engine folder the standard set once. The sandbox itself stays on.
    private static void NormalizeTorPermissions()
    {
        string folder = Path.GetDirectoryName(TorBrowser);
        try
        {
            if (Directory.GetAccessControl(folder).AreAccessRulesProtected) return;
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            var inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            Action<IdentityReference, FileSystemRights> allow = (who, rights) =>
                security.AddAccessRule(new FileSystemAccessRule(who, rights, inherit, PropagationFlags.None, AccessControlType.Allow));
            allow(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl);
            allow(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl);
            allow(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute);
            using (var me = WindowsIdentity.GetCurrent()) allow(me.User, FileSystemRights.FullControl);
            Directory.SetAccessControl(folder, security);
        }
        // Not ours to change (e.g. installed by an administrator) or no ACL support (FAT/USB): start as is.
        catch (SystemException) { }
    }

    private const string TorLevelPref = "browser.security_level.security_slider";
    private static string TorPrefs
    {
        get { return Path.Combine(AppRoot, "engines", "tor", "Browser", "TorBrowser", "Data", "Browser", "profile.default", "prefs.js"); }
    }

    // Tor Browser's saved security level: 1 = Safest, 2 = Safer, 4 = Standard.
    public static int TorLevel()
    {
        try
        {
            if (File.Exists(TorPrefs))
                foreach (string line in File.ReadAllLines(TorPrefs))
                {
                    int level;
                    string start = "user_pref(\"" + TorLevelPref + "\", ";
                    if (line.StartsWith(start, StringComparison.Ordinal) && int.TryParse(line.Substring(start.Length).TrimEnd(')', ';', ' '), out level)) return level;
                }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return 4;
    }

    private static bool IsTorRunning()
    {
        bool running = false;
        foreach (var process in Process.GetProcessesByName("firefox"))
            using (process)
                try { running |= string.Equals(process.MainModule.FileName, Path.GetFullPath(TorBrowser), StringComparison.OrdinalIgnoreCase); }
                catch (System.ComponentModel.Win32Exception) { } // another user's process
                catch (InvalidOperationException) { } // it just closed
        return running;
    }

    // Writes Tor Browser's own Safest (or Standard) level the way its settings page does: the level plus
    // every preference bound to it (kSecuritySettings in SecurityLevel.sys.mjs). If a later Tor release
    // changes that list, Tor Browser notices the mismatch at startup, corrects it and asks to restart.
    // A "Safer" level chosen inside Tor Browser is kept when the switch is off.
    private static bool SetTorSafest(bool on)
    {
        if (on == (TorLevel() == 1)) return true;
        string low = on ? "false" : "true", high = on ? "true" : "false";
        var prefs = new Dictionary<string, string> {
            { TorLevelPref, on ? "1" : "4" },
            { "browser.security_level.security_custom", "false" },
            { "browser.security_level.noscript_inited", "false" }, // makes NoScript load the new level
            { "javascript.options.ion", low },
            { "javascript.options.baselinejit", low },
            { "javascript.options.native_regexp", low },
            { "mathml.disabled", high },
            { "gfx.font_rendering.graphite.enabled", low },
            { "gfx.font_rendering.opentype_svg.enabled", low },
            { "svg.disabled", high },
            { "javascript.options.asmjs", "false" },
            { "javascript.options.wasm", "true" }
        };
        try
        {
            // The lock file appears a few seconds after launch, so check for the process as well.
            if (IsTorRunning()) throw new IOException("Tor Browser is open.");
            string profile = Path.GetDirectoryName(TorPrefs), lockFile = Path.Combine(profile, "parent.lock");
            Directory.CreateDirectory(profile);
            // A running Tor Browser holds this lock and would overwrite the change when it closes.
            if (File.Exists(lockFile))
                using (new FileStream(lockFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }

            var lines = new List<string>();
            if (File.Exists(TorPrefs))
                foreach (string line in File.ReadAllLines(TorPrefs))
                {
                    bool replaced = false;
                    foreach (string name in prefs.Keys)
                        if (line.StartsWith("user_pref(\"" + name + "\",", StringComparison.Ordinal)) replaced = true;
                    if (!replaced) lines.Add(line);
                }
            foreach (var pref in prefs) lines.Add("user_pref(\"" + pref.Key + "\", " + pref.Value + ");");
            string temp = TorPrefs + ".arcx";
            File.WriteAllLines(temp, lines.ToArray());
            if (File.Exists(TorPrefs)) File.Replace(temp, TorPrefs, null);
            else File.Move(temp, TorPrefs);
            return true;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        Fail("arcX couldn’t change Tor’s security level. Close any open Tor Browser window and try again.");
        return false;
    }

    private static string Quote(string value) { return "\"" + value.Replace("\"", "") + "\""; }

    public static string NewSessionFolder()
    {
        string folder = Path.Combine(SessionsRoot, Guid.NewGuid().ToString("N").Substring(0, 12));
        Directory.CreateDirectory(folder);
        return folder;
    }

    public static void DeleteProfile(string path)
    {
        if (path == null) return;
        // Helper processes can hold files for a moment after the main window closes.
        for (int attempt = 0; attempt < 20 && Directory.Exists(path); attempt++)
        {
            try { Directory.Delete(path, true); }
            catch (IOException) { Thread.Sleep(500); }
            catch (UnauthorizedAccessException) { Thread.Sleep(500); }
        }
    }

    // Removes throwaway profiles left behind by a crash or power cut. A profile whose
    // browser is still running keeps its Chromium "lockfile" open and is skipped.
    private static void SweepStaleSessions()
    {
        if (!Directory.Exists(SessionsRoot)) return;
        foreach (string dir in Directory.GetDirectories(SessionsRoot))
        {
            string lockFile = Path.Combine(dir, "lockfile");
            try
            {
                if (File.Exists(lockFile))
                    using (new FileStream(lockFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            DeleteProfile(dir);
        }
    }

    // Remembers the mode, search engine and switches. Never the onboarding answer.
    public static Dictionary<string, string> LoadSettings()
    {
        var settings = new Dictionary<string, string>();
        try
        {
            if (!File.Exists(SettingsFile)) return settings;
            foreach (string line in File.ReadAllLines(SettingsFile))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) settings[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return settings;
    }

    // Name, value, name, value, ... Other saved settings are kept.
    public static void SaveSettings(params string[] pairs)
    {
        var settings = LoadSettings();
        for (int i = 0; i < pairs.Length; i += 2) settings[pairs[i]] = pairs[i + 1];
        var lines = new List<string>();
        foreach (var pair in settings) lines.Add(pair.Key + "=" + pair.Value);
        try
        {
            Directory.CreateDirectory(DataRoot);
            File.WriteAllLines(SettingsFile, lines.ToArray());
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
