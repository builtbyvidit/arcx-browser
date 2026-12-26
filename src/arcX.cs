// arcX Browser launcher for Windows. https://arcx.live
// Compiles with the C# compiler that ships with the .NET Framework (csc.exe v4, C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Security.AccessControl;
using System.Security.Principal;

[assembly: System.Reflection.AssemblyTitle("arcX Browser")]
[assembly: System.Reflection.AssemblyProduct("arcX Browser")]
[assembly: System.Reflection.AssemblyDescription("Five browsing modes on Tor and Brave. arcx.live")]
[assembly: System.Reflection.AssemblyVersion("0.6.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.6.0.0")]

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
            if (tips) form.ShowTips(true);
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

// Colors, type and shapes taken from the arcX site designs.
internal static class Theme
{
    public static bool Dark;
    public static Color Page = Color.FromArgb(251, 247, 248);
    public static Color Surface = Color.White;
    public static Color Hover = Color.FromArgb(253, 250, 252);
    public static Color Ink = Color.FromArgb(29, 29, 31);
    public static Color Muted = Color.FromArgb(98, 97, 104);
    public static Color Faint = Color.FromArgb(118, 115, 125);
    public static Color Hairline = Color.FromArgb(234, 229, 234);
    public static Color Edge = Color.FromArgb(208, 200, 211);
    public static Color Shadow = Color.FromArgb(214, 196, 210);
    public static Color Disabled = Color.FromArgb(222, 220, 226);
    public static Color DimOn = Color.FromArgb(232, 206, 224);
    public static readonly Color OnBrand = Color.FromArgb(24, 20, 28); // dark text stays readable on every brand color

    public static void UseDark()
    {
        Dark = true;
        Page = Color.FromArgb(22, 19, 25);
        Surface = Color.FromArgb(34, 30, 38);
        Hover = Color.FromArgb(43, 38, 48);
        Ink = Color.FromArgb(245, 242, 247);
        Muted = Color.FromArgb(184, 178, 191);
        Faint = Color.FromArgb(150, 143, 158);
        Hairline = Color.FromArgb(56, 50, 62);
        Edge = Color.FromArgb(92, 83, 101);
        Shadow = Color.Black;
        Disabled = Color.FromArgb(74, 67, 81);
        DimOn = Color.FromArgb(112, 78, 102);
    }

    // Follows Settings > Personalization > Colors > app mode.
    public static bool WindowsUsesDark()
    {
        if (SystemInformation.HighContrast) return false;
        try
        {
            object value = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return value is int && (int)value == 0;
        }
        catch (System.Security.SecurityException) { return false; }
        catch (IOException) { return false; }
    }

    // Primary action: cyan -> magenta -> coral. Active mode: amber -> coral -> periwinkle.
    public static readonly Color[] Brand = { Color.FromArgb(116, 220, 239), Color.FromArgb(233, 109, 208), Color.FromArgb(245, 75, 73) };
    public static readonly Color[] Active = { Color.FromArgb(246, 185, 39), Color.FromArgb(244, 86, 53), Color.FromArgb(114, 119, 241) };

    public static float Scale = 1f;
    public static int Px(float value) { return (int)Math.Round(value * Scale); }

    public static Font Font(float size) { return new Font("Segoe UI", size, FontStyle.Regular); }
    public static Font Strong(float size) { return new Font("Segoe UI Semibold", size, FontStyle.Regular); }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static LinearGradientBrush Gradient(Rectangle bounds, Color[] stops, float angle)
    {
        var brush = new LinearGradientBrush(new Rectangle(bounds.X - 1, bounds.Y - 1, bounds.Width + 2, bounds.Height + 2), stops[0], stops[stops.Length - 1], angle);
        var blend = new ColorBlend(stops.Length) { Colors = stops };
        var positions = new float[stops.Length];
        for (int i = 0; i < stops.Length; i++) positions[i] = i / (float)(stops.Length - 1);
        blend.Positions = positions;
        brush.InterpolationColors = blend;
        return brush;
    }

    // Line icons on a 24 x 24 grid, stroked with one color or a gradient.
    public static void DrawIcon(Graphics g, string name, RectangleF box, params Color[] stops)
    {
        var state = g.Save();
        g.TranslateTransform(box.X, box.Y);
        g.ScaleTransform(box.Width / 24f, box.Height / 24f);
        using (Brush brush = stops.Length > 1 ? (Brush)Gradient(new Rectangle(0, 0, 24, 24), stops, 45f) : new SolidBrush(stops[0]))
        using (var pen = new Pen(brush, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        using (var path = new GraphicsPath())
        {
            switch (name)
            {
                case "globe":
                    path.AddEllipse(3, 3, 18, 18); path.StartFigure(); path.AddEllipse(8, 3, 8, 18);
                    Line(path, 3, 12, 21, 12); break;
                case "shield":
                    path.AddBezier(12, 21.5f, 6, 19, 4, 15.5f, 4, 11.5f); path.AddLine(4, 11.5f, 4, 5.5f); path.AddLine(4, 5.5f, 12, 2.5f);
                    path.AddLine(12, 2.5f, 20, 5.5f); path.AddLine(20, 5.5f, 20, 11.5f); path.AddBezier(20, 11.5f, 20, 15.5f, 18, 19, 12, 21.5f);
                    path.CloseFigure(); Line(path, 8.5f, 12, 11, 14.5f, 15.5f, 9.5f); break;
                case "chip":
                    path.AddPath(Round(new RectangleF(6, 6, 12, 12), 2), false); path.AddRectangle(new RectangleF(10, 10, 4, 4));
                    foreach (float p in new[] { 9.5f, 14.5f }) { Line(path, p, 2.5f, p, 6); Line(path, p, 18, p, 21.5f); Line(path, 2.5f, p, 6, p); Line(path, 18, p, 21.5f, p); }
                    break;
                case "drive":
                    path.AddEllipse(4, 3, 16, 6); path.StartFigure(); path.AddArc(4, 9, 16, 6, 180, -180);
                    Line(path, 4, 6, 4, 18); path.StartFigure(); path.AddArc(4, 15, 16, 6, 180, -180); Line(path, 20, 6, 20, 18); break;
                case "bolt":
                    path.AddPolygon(new[] { new PointF(13, 2.5f), new PointF(5, 13.5f), new PointF(11, 13.5f), new PointF(10, 21.5f), new PointF(19, 9.8f), new PointF(13, 9.8f) }); break;
                case "person":
                    path.AddEllipse(8, 3.5f, 8, 8); path.StartFigure(); path.AddArc(4, 14.5f, 16, 13, 180, 180); break;
                case "split":
                    path.AddEllipse(2.5f, 8.5f, 7, 7); path.StartFigure(); path.AddEllipse(14.5f, 8.5f, 7, 7); Line(path, 12, 4, 12, 20); break;
                case "window":
                    path.AddPath(Round(new RectangleF(3, 4.5f, 18, 15), 2.5f), false); Line(path, 3, 9, 21, 9); break;
                case "download":
                    Line(path, 12, 3.5f, 12, 15); Line(path, 7, 10.5f, 12, 15.5f, 17, 10.5f); Line(path, 5, 20.5f, 19, 20.5f); break;
                case "refresh":
                    path.AddArc(4, 4, 16, 16, 20, 300); Line(path, 18.6f, 2.8f, 18.6f, 7.2f, 14.2f, 7.2f); break;
                case "eye":
                    path.AddBezier(2, 12, 7, 4.5f, 17, 4.5f, 22, 12); path.AddBezier(22, 12, 17, 19.5f, 7, 19.5f, 2, 12); path.CloseFigure(); path.AddEllipse(9, 9, 6, 6); break;
                case "search":
                    path.AddEllipse(4, 4, 12, 12); Line(path, 14.5f, 14.5f, 20, 20); break;
            }
            g.DrawPath(pen, path);
        }
        g.Restore(state);
    }

    private static void Line(GraphicsPath path, params float[] xy)
    {
        path.StartFigure();
        for (int i = 0; i + 3 < xy.Length; i += 2) path.AddLine(xy[i], xy[i + 1], xy[i + 2], xy[i + 3]);
        path.StartFigure();
    }

    // Soft drop shadow: stacked translucent rounded rects under the card.
    public static void DrawShadow(Graphics g, RectangleF card, float radius, int depth)
    {
        for (int i = depth; i > 0; i--)
        {
            int alpha = (int)(26f * (depth - i + 1) / depth);
            using (var brush = new SolidBrush(Color.FromArgb(alpha / 2 + 2, Shadow)))
            using (var path = Round(new RectangleF(card.X - i * 0.6f, card.Y - i * 0.2f + i * 0.5f, card.Width + i * 1.2f, card.Height + i * 0.9f), radius + i * 0.6f))
                g.FillPath(brush, path);
        }
    }

    // Icon for a web app: its first letter on a gradient picked from its name.
    public static Bitmap MakeLetter(string name, int size)
    {
        var looks = new[] {
            new[] { Color.FromArgb(116, 220, 239), Color.FromArgb(150, 170, 250) }, new[] { Color.FromArgb(240, 140, 215), Color.FromArgb(250, 120, 118) },
            new[] { Color.FromArgb(250, 200, 80), Color.FromArgb(248, 128, 98) }, new[] { Color.FromArgb(178, 160, 250), Color.FromArgb(236, 130, 212) },
            new[] { Color.FromArgb(130, 226, 180), Color.FromArgb(110, 200, 236) }
        };
        int sum = 0;
        foreach (char c in name) sum = (sum * 31 + c) & 0xFFFF;
        // "Google Calendar" shows C, so apps from one company stay easy to tell apart.
        int space = name.IndexOf(' ');
        char letter = space > 0 && space + 1 < name.Length && char.IsLetter(name[space + 1]) ? name[space + 1] : name[0];
        var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var path = Round(new RectangleF(0, 0, size - 1, size - 1), size * 0.26f))
            using (var brush = Gradient(new Rectangle(0, 0, size, size), looks[sum % looks.Length], 45f)) g.FillPath(brush, path);
            using (var font = new Font("Segoe UI Semibold", size * 0.52f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var ink = new SolidBrush(OnBrand))
            using (var center = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(letter.ToString().ToUpperInvariant(), font, ink, new RectangleF(0, 0, size, size), center);
        }
        return bitmap;
    }

    // The arcX mark: two arcs facing away from each other, like the "X" on the site.
    public static Bitmap MakeMark(int size, bool tile)
    {
        var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color ink = Ink;
            if (tile)
            {
                using (var path = Round(new RectangleF(0, 0, size - 1, size - 1), size * 0.26f))
                using (var brush = Gradient(new Rectangle(0, 0, size, size), Brand, 45f))
                    g.FillPath(brush, path);
                ink = Color.White;
            }
            float inset = tile ? size * 0.24f : size * 0.1f;
            float h = size - inset * 2, stroke = Math.Max(1.5f, size * (tile ? 0.085f : 0.095f));
            float c = size / 2f, arcW = h * 0.9f;
            using (var pen = new Pen(ink, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                // Two arcs whose apexes meet in the middle: the curved arcX "X".
                g.DrawArc(pen, c - arcW, inset, arcW, h, -58, 116);
                g.DrawArc(pen, c, inset, arcW, h, 122, 116);
            }
        }
        return bitmap;
    }
}

// A rounded card. Children should use the card's Fill as their BackColor.
internal class Card : Panel
{
    public float Radius = 18;
    public Color Fill = Theme.Surface, Border = Theme.Hairline;
    public int ShadowDepth;
    public string Icon; // optional line icon in the top-left corner

    public Card()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected RectangleF Body
    {
        get
        {
            float pad = ShadowDepth > 0 ? Theme.Px(ShadowDepth) : 0;
            return new RectangleF(pad, pad * 0.4f, Width - 1 - pad * 2, Height - 1 - pad * 1.6f);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Page);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var body = Body;
        float radius = Theme.Px(Radius);
        if (ShadowDepth > 0) Theme.DrawShadow(g, body, radius, Theme.Px(ShadowDepth));
        using (var path = Theme.Round(body, radius))
        {
            using (var brush = new SolidBrush(Fill)) g.FillPath(brush, path);
            if (Border.A > 0) using (var pen = new Pen(Border)) g.DrawPath(pen, path);
        }
        if (Icon != null) Theme.DrawIcon(g, Icon, new RectangleF(Theme.Px(16), Theme.Px(15), Theme.Px(22), Theme.Px(22)), Theme.Brand);
        base.OnPaint(e); // raises Paint, used for dividers and the search icon
    }
}

// One mode on the home screen: icon, name and a one-line summary. Behaves like a radio button.
internal sealed class ModeTile : Control
{
    public string Icon, Tagline;
    public event Action<int> Step; // arrow keys: -1 or +1
    private bool selected, hover;

    public ModeTile()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.RadioButton;
    }

    // Tab reaches only the chosen tile; arrow keys move between them.
    public bool Selected { get { return selected; } set { selected = value; TabStop = value; Invalidate(); } }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys key) { return key == Keys.Left || key == Keys.Right || base.IsInputKey(key); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Step != null && (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)) { Step(e.KeyCode == Keys.Left ? -1 : 1); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override AccessibleObject CreateAccessibilityInstance() { return new TileAccess(this); }
    private sealed class TileAccess : ControlAccessibleObject
    {
        private readonly ModeTile tile;
        public TileAccess(ModeTile owner) : base(owner) { tile = owner; }
        public override string Description { get { return tile.Tagline; } }
        public override AccessibleStates State { get { return base.State | (tile.selected ? AccessibleStates.Checked : AccessibleStates.None); } }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var body = new RectangleF(1.5f, 1.5f, Width - 4, Height - 4);
        using (var path = Theme.Round(body, Theme.Px(16)))
        {
            using (var brush = new SolidBrush(hover && !selected ? Theme.Hover : Theme.Surface)) g.FillPath(brush, path);
            if (selected)
            {
                var tint = new[] { Color.FromArgb(Theme.Dark ? 24 : 26, Theme.Active[0]), Color.FromArgb(Theme.Dark ? 24 : 26, Theme.Active[1]), Color.FromArgb(Theme.Dark ? 24 : 26, Theme.Active[2]) };
                using (var brush = Theme.Gradient(Rectangle.Round(body), tint, 0f)) g.FillPath(brush, path);
                using (var brush = Theme.Gradient(Rectangle.Round(body), Theme.Active, 0f))
                using (var pen = new Pen(brush, Theme.Px(2))) g.DrawPath(pen, path);
            }
            else using (var pen = new Pen(hover ? Theme.Edge : Theme.Hairline)) g.DrawPath(pen, path);
        }
        float size = Theme.Px(26);
        var icon = new RectangleF((Width - size) / 2f, Theme.Px(15), size, size);
        if (selected) Theme.DrawIcon(g, Icon, icon, Theme.Active);
        else Theme.DrawIcon(g, Icon, icon, hover ? Theme.Ink : Theme.Muted);

        const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        using (var title = Theme.Strong(10f)) TextRenderer.DrawText(g, Text, title, new Rectangle(0, Theme.Px(47), Width, Theme.Px(22)), Theme.Ink, flags);
        using (var small = Theme.Font(8.5f)) TextRenderer.DrawText(g, Tagline, small, new Rectangle(0, Theme.Px(68), Width, Theme.Px(18)), Theme.Muted, flags);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(Theme.Ink, Theme.Px(1)) { DashStyle = DashStyle.Dot })
            using (var ring = Theme.Round(new RectangleF(Theme.Px(5), Theme.Px(5), Width - Theme.Px(11), Height - Theme.Px(11)), Theme.Px(12))) g.DrawPath(pen, ring);
    }
}

// Buttons. Styles: Primary (gradient call to action), Ghost, Option (onboarding rows).
internal sealed class Pill : Control, IButtonControl
{
    public enum Kind { Primary, Ghost, Option }
    public Kind Style = Kind.Ghost;
    public string Icon; // Option only
    public float Radius = 999;
    private bool selected, hover, pressed;

    public Pill()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        Font = Theme.Strong(10f);
        TabStop = true;
    }

    public bool Selected { get { return selected; } set { selected = value; Invalidate(); } }
    public DialogResult DialogResult { get; set; }
    public void NotifyDefault(bool value) { }
    public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { PerformClick(); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float lift = Style == Kind.Primary ? Theme.Px(pressed ? 1 : 4) : 0;
        var body = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f - lift);
        if (pressed) body.Offset(0, 1);
        float radius = Math.Min(Theme.Px(Radius), body.Height / 2);
        Color text = Theme.Ink;

        using (var path = Theme.Round(body, radius))
        {
            if (Style == Kind.Primary)
            {
                if (Enabled)
                {
                    var glow = new RectangleF(body.X + body.Width * 0.08f, body.Y + lift, body.Width * 0.84f, body.Height);
                    using (var glowPath = Theme.Round(glow, radius))
                    using (var glowBrush = Theme.Gradient(Rectangle.Round(glow), new[] { Color.FromArgb(70, Theme.Brand[0]), Color.FromArgb(70, Theme.Brand[2]) }, 0f))
                        g.FillPath(glowBrush, glowPath);
                    using (var brush = Theme.Gradient(Rectangle.Round(body), Theme.Brand, 0f)) g.FillPath(brush, path);
                    if (hover)
                        using (var sheen = new SolidBrush(Color.FromArgb(30, Color.White))) g.FillPath(sheen, path);
                }
                else using (var brush = new SolidBrush(Theme.Disabled)) g.FillPath(brush, path);
                text = Theme.OnBrand;
            }
            else
            {
                Color fill = Style == Kind.Ghost ? (hover ? Theme.Surface : Theme.Page) : (hover && !selected ? Theme.Hover : Theme.Surface);
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (Style == Kind.Option && selected)
                {
                    using (var pen = new Pen(Theme.Gradient(Rectangle.Round(body), Theme.Brand, 0f), Theme.Px(1.6f))) g.DrawPath(pen, path);
                }
                else using (var pen = new Pen(hover ? Theme.Edge : Theme.Hairline)) g.DrawPath(pen, path);
            }
        }

        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        var textBox = new Rectangle(0, 0, Width, (int)(Height - lift));
        if (Style == Kind.Option)
        {
            // Icon of the suggested mode on the left, text after it.
            float d = Theme.Px(22);
            var icon = new RectangleF(Theme.Px(17), (Height - d) / 2f, d, d);
            if (selected) Theme.DrawIcon(g, Icon, icon, Theme.Brand); else Theme.DrawIcon(g, Icon, icon, Theme.Muted);
            textBox = new Rectangle(Theme.Px(50), 0, Width - Theme.Px(60), Height);
            flags |= TextFormatFlags.Left;
        }
        else flags |= TextFormatFlags.HorizontalCenter;
        TextRenderer.DrawText(g, Text, Font, textBox, Enabled ? text : Theme.Faint, flags);

        if (Focused && ShowFocusCues)
            using (var pen = new Pen(Color.FromArgb(120, Theme.Brand[1]), Theme.Px(1.5f)) { DashStyle = DashStyle.Dot })
            using (var ring = Theme.Round(new RectangleF(2, 2, Width - 5, Height - 5 - lift), Math.Max(0, radius - 2)))
                g.DrawPath(pen, ring);
    }
}

// iOS-style switch with a label.
internal sealed class Toggle : Control
{
    private bool on;
    public event EventHandler CheckedChanged;

    public Toggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand;
        Font = Theme.Font(9.75f);
        TabStop = true;
    }

    protected override AccessibleObject CreateAccessibilityInstance() { return new ToggleAccess(this); }
    private sealed class ToggleAccess : ControlAccessibleObject
    {
        private readonly Toggle toggle;
        public ToggleAccess(Toggle owner) : base(owner) { toggle = owner; }
        public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
        public override AccessibleStates State { get { return base.State | (toggle.on ? AccessibleStates.Checked : AccessibleStates.None); } }
    }

    public bool Checked
    {
        get { return on; }
        set { if (on == value) return; on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
    }

    protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space && Enabled) Checked = !Checked; base.OnKeyDown(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Page);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float h = Theme.Px(20), w = Theme.Px(36), y = (Height - h) / 2f;
        var track = new RectangleF(0.5f, y, w, h);
        using (var path = Theme.Round(track, h / 2))
        {
            if (on && Enabled)
                using (var brush = Theme.Gradient(Rectangle.Round(track), Theme.Brand, 0f)) g.FillPath(brush, path);
            else
                using (var brush = new SolidBrush(on ? Theme.DimOn : Theme.Disabled)) g.FillPath(brush, path);
        }
        float knob = h - Theme.Px(4);
        float kx = on ? track.Right - knob - Theme.Px(2) : track.X + Theme.Px(2);
        using (var shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillEllipse(shadow, kx, y + Theme.Px(2) + 0.8f, knob, knob);
        using (var brush = new SolidBrush(Color.White)) g.FillEllipse(brush, kx, y + Theme.Px(2), knob, knob);
        TextRenderer.DrawText(g, Text, Font, new Rectangle((int)w + Theme.Px(10), 0, Width - (int)w - Theme.Px(10), Height),
            Enabled ? Theme.Ink : Theme.Faint, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(Color.FromArgb(120, Theme.Brand[1])) { DashStyle = DashStyle.Dot })
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

// Search engine list in the arcX colors.
internal sealed class MenuPainter : ToolStripProfessionalRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Theme.Surface); }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using (var pen = new Pen(Theme.Edge)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        using (var brush = new SolidBrush(e.Item.Selected ? (Theme.Dark ? Theme.Hairline : Theme.Page) : Theme.Surface))
            e.Graphics.FillRectangle(brush, new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height));
    }
}

internal sealed class Menu : Form
{
    private readonly ModeTile[] tiles = new ModeTile[5];
    private readonly Label modeTitle, modeBody, subline, status, engineLabel;
    private readonly Label[] factLabels = new Label[3], factValues = new Label[3];
    private readonly Toggle forget, newTab, safest, hideTips, remember;
    private readonly TextBox query;
    private readonly Pill open, onboardContinue, tipsContinue, addApp;
    private readonly Panel home, onboarding, tips, settingsPanel, appsPanel;
    private readonly FlowLayoutPanel appGrid;
    private readonly TextBox appAddress;
    private readonly Label appStatus;
    private readonly string linkSite;
    private readonly Pill[] options = new Pill[Arcx.UseCases.Length];
    private readonly ContextMenuStrip engineMenu = new ContextMenuStrip();
    private readonly ToolTip hints = new ToolTip();
    private string getUrl; // set when the chosen mode's engine is missing
    private int selected, engineIndex, chosenUseCase = -1;
    private bool forgetPreference = true, newTabPreference = true, tipsPreference = true, tipsSeen;

    // link: an address another app asked arcX to open. The user picks the mode for it.
    public Menu(bool firstRun, string link = null)
    {
        SuspendLayout();
        using (var g = CreateGraphics()) Theme.Scale = g.DpiX / 96f;
        AutoScaleMode = AutoScaleMode.None; // layout is in 96-DPI units, scaled once below

        Text = "arcX";
        ClientSize = new Size(760, 600);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Theme.Page;
        ForeColor = Theme.Ink;
        Font = Theme.Font(9.75f);
        using (var mark = Theme.MakeMark(64, true)) Icon = Icon.FromHandle(mark.GetHicon());

        // ---------- header (shared) ----------
        var markBox = new PictureBox { Image = Theme.MakeMark(Theme.Px(30), false), SizeMode = PictureBoxSizeMode.CenterImage, Size = new Size(30, 30), Location = new Point(32, 22), BackColor = Theme.Page };
        var word = new Label { Text = "arcX", Font = Theme.Strong(15f), AutoSize = true, Location = new Point(64, 22), BackColor = Theme.Page };
        var site = new LinkLabel { Text = "arcx.live", Font = Theme.Font(9.75f), AutoSize = true, Location = new Point(676, 27), LinkColor = Theme.Muted, ActiveLinkColor = Theme.Ink, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Theme.Page };
        site.LinkClicked += delegate { Links.OpenOutside(Arcx.Website); };
        // Opens the download page. arcX itself never checks for updates in the background.
        var updates = new LinkLabel { Text = "Updates", Font = Theme.Font(9.75f), AutoSize = true, Location = new Point(606, 27), LinkColor = Theme.Muted, ActiveLinkColor = Theme.Ink, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Theme.Page };
        updates.LinkClicked += delegate { Links.OpenOutside(Arcx.Releases); };
        hints.SetToolTip(updates, "You have arcX " + Application.ProductVersion.Substring(0, Application.ProductVersion.LastIndexOf('.')) + ". See the latest version.");
        var settingsLink = new LinkLabel { Text = "Settings", Font = Theme.Font(9.75f), AutoSize = true, Location = new Point(538, 27), LinkColor = Theme.Muted, ActiveLinkColor = Theme.Ink, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Theme.Page };
        settingsLink.LinkClicked += delegate { ShowSettings(true); };
        var appsLink = new LinkLabel { Text = "Apps", Font = Theme.Font(9.75f), AutoSize = true, Location = new Point(490, 27), LinkColor = Theme.Muted, ActiveLinkColor = Theme.Ink, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Theme.Page };
        appsLink.LinkClicked += delegate { ShowApps(true); };
        hints.SetToolTip(appsLink, "Turn websites into Windows apps");

        // ---------- home ----------
        home = new Panel { Location = new Point(0, 64), Size = new Size(760, 536), BackColor = Theme.Page };
        var headline = new Label { Text = "How do you want to browse?", Font = Theme.Strong(21f), AutoSize = true, Location = new Point(28, 2), BackColor = Theme.Page };
        subline = new Label { Text = "Five modes, one browser. Switch any time.", ForeColor = Theme.Muted, Font = Theme.Font(10.5f), AutoSize = true, Location = new Point(32, 45), BackColor = Theme.Page };
        var linkColor = Theme.Dark ? Theme.Brand[1] : Color.FromArgb(178, 45, 150);
        var helpLink = new LinkLabel { Text = "Help me choose", Font = Theme.Font(9.75f), AutoSize = true, Location = new Point(628, 47), LinkColor = linkColor, ActiveLinkColor = Theme.Brand[2], LinkBehavior = LinkBehavior.HoverUnderline, BackColor = Theme.Page };
        helpLink.LinkClicked += delegate { ShowOnboarding(true); };

        for (int i = 0; i < tiles.Length; i++)
        {
            int index = i;
            tiles[i] = new ModeTile { Text = Arcx.Modes[i].Title, Icon = Arcx.Icons[i], Tagline = Arcx.Taglines[i], Location = new Point(32 + i * 141, 78), Size = new Size(132, 98), TabIndex = i };
            tiles[i].Click += delegate { tiles[index].Focus(); Choose(index); };
            tiles[i].DoubleClick += delegate { Launch(); };
            tiles[i].Step += delegate(int by) { int next = (index + by + tiles.Length) % tiles.Length; Choose(next); tiles[next].Focus(); };
            hints.SetToolTip(tiles[i], "Ctrl+" + (i + 1));
        }

        var card = new Card { Location = new Point(22, 182), Size = new Size(716, 154), ShadowDepth = 10, Radius = 20 };
        modeTitle = new Label { Font = Theme.Strong(14f), AutoSize = true, Location = new Point(32, 18), BackColor = Theme.Surface };
        modeBody = new Label { ForeColor = Theme.Muted, Font = Theme.Font(10f), AutoSize = false, Size = new Size(350, 80), Location = new Point(33, 50), BackColor = Theme.Surface };
        card.Controls.Add(modeTitle);
        card.Controls.Add(modeBody);
        for (int i = 0; i < 3; i++)
        {
            factLabels[i] = new Label { ForeColor = Theme.Faint, Font = Theme.Font(9f), AutoSize = false, Size = new Size(110, 20), Location = new Point(424, 23 + i * 36), BackColor = Theme.Surface };
            factValues[i] = new Label { ForeColor = Theme.Ink, Font = Theme.Strong(9.75f), AutoSize = false, Size = new Size(146, 20), Location = new Point(534, 22 + i * 36), BackColor = Theme.Surface, TextAlign = ContentAlignment.TopRight };
            card.Controls.Add(factLabels[i]);
            card.Controls.Add(factValues[i]);
        }
        card.Paint += delegate(object s, PaintEventArgs e)
        {
            // Hairlines between the facts.
            using (var pen = new Pen(Theme.Hairline))
                for (int i = 1; i < 3; i++)
                {
                    int y = Theme.Px(23 + i * 36 - 9);
                    e.Graphics.DrawLine(pen, Theme.Px(424), y, Theme.Px(680), y);
                }
        };

        // Search bar: engine picker | text field.
        var search = new Card { Location = new Point(32, 344), Size = new Size(696, 50), Radius = 25 };
        engineLabel = new Label { AutoSize = false, Size = new Size(132, 48), Location = new Point(16, 1), TextAlign = ContentAlignment.MiddleLeft, Font = Theme.Strong(9.75f), Cursor = Cursors.Hand, BackColor = Theme.Surface };
        engineLabel.Click += delegate { engineMenu.Show(engineLabel, new Point(0, engineLabel.Height)); };
        for (int i = 0; i < Arcx.Engines.Length; i++)
        {
            int index = i;
            engineMenu.Items.Add(Arcx.Engines[i].Name, null, delegate { SetEngine(index); });
        }
        engineMenu.Font = Theme.Font(9.75f);
        engineMenu.Renderer = new MenuPainter();
        engineMenu.ShowImageMargin = false;
        engineMenu.BackColor = Theme.Surface;
        foreach (ToolStripItem item in engineMenu.Items) { item.ForeColor = Theme.Ink; item.Padding = new Padding(4, 4, 4, 4); }
        search.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Theme.Edge)) e.Graphics.DrawLine(pen, Theme.Px(152), Theme.Px(15), Theme.Px(152), Theme.Px(35));
            Theme.DrawIcon(e.Graphics, "search", new RectangleF(Theme.Px(166), Theme.Px(16), Theme.Px(18), Theme.Px(18)), Theme.Faint);
        };
        query = new TextBox { BorderStyle = BorderStyle.None, Font = Theme.Font(11f), Location = new Point(194, 14), Width = 480, BackColor = Theme.Surface, ForeColor = Theme.Ink };
        // The system placeholder is unreadable on dark backgrounds, so draw our own.
        var cue = new Label { Text = "Search or type a web address", Font = query.Font, ForeColor = Theme.Faint, BackColor = Theme.Surface, AutoSize = true, Location = new Point(198, 14), Cursor = Cursors.IBeam };
        cue.Click += delegate { query.Focus(); };
        query.TextChanged += delegate { cue.Visible = query.TextLength == 0; };
        search.Controls.Add(cue);
        query.AccessibleName = "Search or type a web address";
        query.GotFocus += delegate { search.Border = linkColor; search.Invalidate(); };
        query.LostFocus += delegate { search.Border = Theme.Hairline; search.Invalidate(); };
        search.Click += delegate { query.Focus(); };
        search.Controls.Add(engineLabel);
        search.Controls.Add(query);

        forget = new Toggle { Text = "Forget everything when I close it", Location = new Point(34, 406), Size = new Size(290, 28) };
        forget.CheckedChanged += delegate { if (forget.Enabled) forgetPreference = forget.Checked; };
        newTab = new Toggle { Text = "BetterTab home page", Location = new Point(368, 406), Size = new Size(220, 28), Visible = Arcx.HasBetterTab };
        safest = new Toggle { Text = "Safest level (JavaScript off, some sites break)", Location = new Point(368, 406), Size = new Size(360, 28), Visible = false };
        newTab.CheckedChanged += delegate { if (newTab.Enabled) newTabPreference = newTab.Checked; };

        status = new Label { ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(470, 44), Location = new Point(32, 463), BackColor = Theme.Page };
        remember = new Toggle { Location = new Point(34, 469), Size = new Size(480, 28), Visible = false };
        open = new Pill { Style = Pill.Kind.Primary, Text = "Open arcX", Location = new Point(538, 456), Size = new Size(190, 54), Font = Theme.Strong(10.5f) };
        open.Click += delegate { Launch(); };

        home.Controls.AddRange(new Control[] { headline, subline, helpLink, card, search, forget, newTab, safest, status, remember, open });
        home.Controls.AddRange(tiles);

        // ---------- onboarding ----------
        onboarding = new Panel { Location = new Point(0, 64), Size = new Size(760, 536), BackColor = Theme.Page, Visible = false };
        var welcome = new Label { Text = "Welcome to arcX", Font = Theme.Strong(21f), AutoSize = true, Location = new Point(28, 2), BackColor = Theme.Page };
        var ask = new Label { Text = "What do you mainly use your browser for? We’ll suggest the best starting mode.\nYour answer stays on this PC and isn’t saved.", ForeColor = Theme.Muted, Font = Theme.Font(10.5f), AutoSize = true, Location = new Point(32, 48), BackColor = Theme.Page };
        onboarding.Controls.Add(welcome);
        onboarding.Controls.Add(ask);
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            options[i] = new Pill { Style = Pill.Kind.Option, Radius = 16, Icon = Arcx.Icons[(int)Arcx.UseCases[i].Mode], Text = Arcx.UseCases[i].Text, Font = Theme.Font(10.5f),
                Location = new Point(32 + (i % 2) * 354, 122 + (i / 2) * 98), Size = new Size(342, 86) };
            options[i].Click += delegate { PickUseCase(index); };
            options[i].DoubleClick += delegate { PickUseCase(index); FinishOnboarding(); };
            onboarding.Controls.Add(options[i]);
        }
        var skip = new Pill { Style = Pill.Kind.Ghost, Text = "Skip", Location = new Point(366, 456), Size = new Size(110, 50), Font = Theme.Strong(10f) };
        skip.Click += delegate { ShowOnboarding(false); };
        onboardContinue = new Pill { Style = Pill.Kind.Primary, Text = "Continue", Location = new Point(488, 456), Size = new Size(240, 54), Font = Theme.Strong(10.5f), Enabled = false };
        onboardContinue.Click += delegate { FinishOnboarding(); };
        onboarding.Controls.Add(skip);
        onboarding.Controls.Add(onboardContinue);

        // ---------- web apps ----------
        appsPanel = new Panel { Location = new Point(0, 64), Size = new Size(760, 536), BackColor = Theme.Page, Visible = false };
        appsPanel.Controls.Add(new Label { Text = "Apps", Font = Theme.Strong(21f), AutoSize = true, Location = new Point(28, 2), BackColor = Theme.Page });
        appsPanel.Controls.Add(new Label { Text = "Turn any website into its own Windows app, with its own window and sign-in.", ForeColor = Theme.Muted, Font = Theme.Font(10.5f), AutoSize = true, Location = new Point(32, 45), BackColor = Theme.Page });
        var address = new Card { Location = new Point(32, 80), Size = new Size(552, 48), Radius = 24 };
        appAddress = new TextBox { BorderStyle = BorderStyle.None, Font = Theme.Font(11f), Location = new Point(22, 13), Width = 500, BackColor = Theme.Surface, ForeColor = Theme.Ink, AccessibleName = "Web address of the new app" };
        var appCue = new Label { Text = "Add a website, such as notion.so", Font = appAddress.Font, ForeColor = Theme.Faint, BackColor = Theme.Surface, AutoSize = true, Location = new Point(26, 13), Cursor = Cursors.IBeam };
        appCue.Click += delegate { appAddress.Focus(); };
        address.Click += delegate { appAddress.Focus(); };
        appAddress.TextChanged += delegate { appCue.Visible = appAddress.TextLength == 0; };
        appAddress.GotFocus += delegate { address.Border = linkColor; address.Invalidate(); };
        appAddress.LostFocus += delegate { address.Border = Theme.Hairline; address.Invalidate(); };
        address.Controls.Add(appCue);
        address.Controls.Add(appAddress);
        addApp = new Pill { Style = Pill.Kind.Primary, Text = "Add app", Location = new Point(596, 80), Size = new Size(132, 52), Font = Theme.Strong(10f) };
        addApp.Click += delegate { AddApp(appAddress.Text, null); };
        appGrid = new FlowLayoutPanel { Location = new Point(32, 142), Size = new Size(724, 314), AutoScroll = true, BackColor = Theme.Page };
        appGrid.HandleCreated += delegate { if (Theme.Dark) SetWindowTheme(appGrid.Handle, "DarkMode_Explorer", null); };
        appStatus = new Label { ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(490, 40), Location = new Point(32, 472), BackColor = Theme.Page };
        var appsDone = new Pill { Style = Pill.Kind.Primary, Text = "Done", Location = new Point(538, 466), Size = new Size(190, 50), Font = Theme.Strong(10.5f) };
        appsDone.Click += delegate { ShowApps(false); };
        appsPanel.Controls.AddRange(new Control[] { address, addApp, appGrid, appStatus, appsDone });

        // ---------- settings ----------
        settingsPanel = new Panel { Location = new Point(0, 64), Size = new Size(760, 536), BackColor = Theme.Page, Visible = false };
        settingsPanel.Controls.Add(new Label { Text = "Settings", Font = Theme.Strong(21f), AutoSize = true, Location = new Point(28, 2), BackColor = Theme.Page });
        var saved = Arcx.LoadSettings();
        var links = SettingsButton(0, "globe", "Links from other apps", "Add arcX to the Windows list of browsers, so other apps can open links with it.", Links.Registered ? "Remove" : "Set up");
        links.Click += delegate
        {
            if (Links.Registered) { Links.Unregister(); links.Text = "Set up"; return; }
            if (!Links.Register()) { links.Text = "Couldn’t add"; return; }
            links.Text = "Remove";
            Process.Start("ms-settings:defaultapps?registeredAppUser=arcX");
        };
        SettingsToggle(1, "split", "Ask which mode to use", "When another app opens a link. Off: use the mode you opened last.", "ask", saved);
        SettingsToggle(2, "refresh", "Clean links", "Remove tracking codes such as utm_source and fbclid before a page opens.", "clean", saved);
        int sites = Links.LoadRules().Count;
        var rules = SettingsButton(3, "window", "Remembered sites", sites == 0 ? "None yet. Choose “Always use this mode” when a link opens." : sites + (sites == 1 ? " site always opens" : " sites always open") + " in the mode you chose. The list is kept on this PC.", "Clear");
        rules.Enabled = sites > 0;
        rules.Click += delegate { Links.ClearRules(); rules.Enabled = false; rules.Text = "Cleared"; };
        var assistant = SettingsButton(4, "chip", "AI assistants", "Give Claude, Cursor and other MCP apps a private browser without your logins.", "Copy setup");
        assistant.Click += delegate
        {
            string exe = Application.ExecutablePath.Replace("\\", "\\\\");
            try { Clipboard.SetText("{\r\n  \"mcpServers\": {\r\n    \"arcx\": { \"command\": \"" + exe + "\", \"args\": [\"--mcp\"] }\r\n  }\r\n}"); assistant.Text = "Copied ✓"; }
            catch (ExternalException) { assistant.Text = "Try again"; }
        };
        hints.SetToolTip(assistant, "Paste it into your assistant’s MCP settings, then restart the assistant");
        var shortcut = SettingsButton(5, "download", "Shortcuts", "Put arcX on your desktop and in the Start menu.", "Add");
        shortcut.Click += delegate { shortcut.Text = Arcx.AddShortcuts() ? "Added ✓" : "Couldn’t add"; };
        var done = new Pill { Style = Pill.Kind.Primary, Text = "Done", Location = new Point(538, 466), Size = new Size(190, 50), Font = Theme.Strong(10.5f) };
        done.Click += delegate { ShowSettings(false); };
        settingsPanel.Controls.Add(done);

        // ---------- Max Privacy tips ----------
        tips = new Panel { Location = new Point(0, 64), Size = new Size(760, 536), BackColor = Theme.Page, Visible = false };
        tips.Controls.Add(new Label { Text = "Before you open Max Privacy", Font = Theme.Strong(21f), AutoSize = true, Location = new Point(28, 2), BackColor = Theme.Page });
        tips.Controls.Add(new Label { Text = "Tor hides your IP address. These things can still give you away.", ForeColor = Theme.Muted, Font = Theme.Font(10.5f), AutoSize = true, Location = new Point(32, 45), BackColor = Theme.Page });
        for (int i = 0; i < Arcx.Tips.Length / 2; i++)
        {
            var tip = new Card { Location = new Point(32 + (i % 2) * 354, 88 + (i / 2) * 116), Size = new Size(342, 104), Radius = 16, Icon = Arcx.TipIcons[i] };
            tip.Controls.Add(new Label { Text = Arcx.Tips[i * 2], Font = Theme.Strong(10f), AutoSize = false, Size = new Size(276, 22), Location = new Point(50, 14), BackColor = Theme.Surface });
            tip.Controls.Add(new Label { Text = Arcx.Tips[i * 2 + 1], ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(276, 58), Location = new Point(50, 38), BackColor = Theme.Surface });
            tips.Controls.Add(tip);
        }
        hideTips = new Toggle { Text = "Don’t show this again", Location = new Point(34, 468), Size = new Size(240, 28) };
        var back = new Pill { Style = Pill.Kind.Ghost, Text = "Back", Location = new Point(416, 456), Size = new Size(110, 50), Font = Theme.Strong(10f) };
        back.Click += delegate { ShowTips(false); };
        tipsContinue = new Pill { Style = Pill.Kind.Primary, Text = "Open Max Privacy", Location = new Point(538, 456), Size = new Size(190, 54), Font = Theme.Strong(10.5f) };
        tipsContinue.Click += delegate { tipsSeen = true; tipsPreference = !hideTips.Checked; ShowTips(false); Launch(); };
        tips.Controls.AddRange(new Control[] { hideTips, back, tipsContinue });

        Controls.AddRange(new Control[] { markBox, word, appsLink, settingsLink, updates, site, home, onboarding, tips, settingsPanel, appsPanel });
        AcceptButton = open;
        ActiveControl = query; // start typing right away

        var settings = Arcx.LoadSettings();
        int value;
        string raw;
        if (settings.TryGetValue("engine", out raw) && int.TryParse(raw, out value) && value >= 0 && value < Arcx.Engines.Length) engineIndex = value;
        if (settings.TryGetValue("forget", out raw)) forgetPreference = raw != "0";
        if (settings.TryGetValue("newtab", out raw)) newTabPreference = raw != "0";
        if (settings.TryGetValue("tips", out raw)) tipsPreference = raw != "0";
        if (settings.TryGetValue("mode", out raw) && int.TryParse(raw, out value) && value >= 0 && value < Arcx.Modes.Length) selected = value;
        SetEngine(engineIndex);
        Choose(selected);
        if (link != null)
        {
            linkSite = Links.Site(link);
            headline.Text = "Open this link in…";
            subline.Text = linkSite.Length > 60 ? linkSite.Substring(0, 60) + "…" : linkSite;
            query.Text = link;
            ActiveControl = open; // Enter opens it
            helpLink.Visible = status.Visible = false;
            remember.Text = "Always use this mode for this site";
            remember.Visible = true;
        }
        else if (firstRun) ShowOnboarding(true);

        if (Theme.Scale != 1f)
        {
            foreach (Control c in Controls) c.Scale(new SizeF(Theme.Scale, Theme.Scale));
            ClientSize = new Size(Theme.Px(760), Theme.Px(600));
        }
        query.Top = (search.Height - query.Height) / 2;
        cue.Top = (search.Height - cue.Height) / 2;
        appAddress.Top = (address.Height - appAddress.Height) / 2;
        appCue.Top = (address.Height - appCue.Height) / 2;
        engineLabel.Top = Theme.Px(4);
        engineLabel.Height = search.Height - Theme.Px(8);

        ResumeLayout(false);
        PerformLayout();
    }

    private Card SettingsRow(int row, string icon, string title, string text)
    {
        // BackColor is what the controls inside paint behind themselves.
        var card = new Card { Location = new Point(32, 54 + row * 67), Size = new Size(696, 60), Radius = 14, Icon = icon, BackColor = Theme.Surface };
        card.Controls.Add(new Label { Text = title, Font = Theme.Strong(10f), AutoSize = false, Size = new Size(480, 20), Location = new Point(52, 10), BackColor = Theme.Surface });
        card.Controls.Add(new Label { Text = text, ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(500, 20), Location = new Point(52, 31), BackColor = Theme.Surface });
        settingsPanel.Controls.Add(card);
        return card;
    }

    private Pill SettingsButton(int row, string icon, string title, string text, string button)
    {
        var pill = new Pill { Style = Pill.Kind.Ghost, Text = button, AccessibleDescription = title, Location = new Point(566, 12), Size = new Size(114, 36), Font = Theme.Strong(9.5f) };
        SettingsRow(row, icon, title, text).Controls.Add(pill);
        return pill;
    }

    private void SettingsToggle(int row, string icon, string title, string text, string name, Dictionary<string, string> saved)
    {
        var toggle = new Toggle { AccessibleName = title, Checked = Arcx.IsOn(saved, name), Location = new Point(642, 16), Size = new Size(40, 28) };
        toggle.CheckedChanged += delegate { Arcx.SaveSettings(name, toggle.Checked ? "1" : "0"); };
        SettingsRow(row, icon, title, text).Controls.Add(toggle);
    }

    public void ShowSettings(bool show)
    {
        settingsPanel.Visible = show;
        home.Visible = !show;
        onboarding.Visible = tips.Visible = appsPanel.Visible = false;
        AcceptButton = show ? null : open;
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr window, string app, string ids);

    public void ShowApps(bool show)
    {
        if (show) { FillApps(); appStatus.Text = "Each app keeps its own sign-in, so you can add a site twice for two accounts. Sites can see your IP."; }
        appsPanel.Visible = show;
        home.Visible = !show;
        onboarding.Visible = tips.Visible = settingsPanel.Visible = false;
        AcceptButton = show ? addApp : open;
        if (show) appAddress.Focus();
    }

    // Added apps first, then suggestions that aren't added yet.
    private void FillApps()
    {
        var apps = Apps.Load();
        var shown = new List<WebApp>(apps);
        foreach (var idea in Apps.Suggestions) if (!apps.Exists(a => a.Url == idea.Url)) shown.Add(idea);
        appGrid.SuspendLayout();
        while (appGrid.Controls.Count > 0) appGrid.Controls[0].Dispose();
        foreach (var item in shown)
        {
            var app = item;
            var tile = new AppTile(app);
            tile.MouseClick += delegate
            {
                // Adding rebuilds the grid, so let this click finish first.
                if (app.Id == null) BeginInvoke((Action)delegate { AddApp(app.Url, app.Name); });
                else if (Apps.Open(app.Id)) Close();
            };
            tile.MenuWanted += delegate { AppMenu(app).Show(tile, new Point(tile.Width - Theme.Px(30), Theme.Px(26))); };
            appGrid.Controls.Add(tile);
        }
        appGrid.ResumeLayout();
    }

    private void AddApp(string address, string name)
    {
        if (address.Trim().Length == 0) { appStatus.Text = "Type or paste the address of a website first."; appAddress.Focus(); return; }
        var app = Apps.Add(address, name);
        if (app == null) { appStatus.Text = "That doesn’t look like a web address. Try something like notion.so."; appAddress.Focus(); return; }
        appAddress.Text = "";
        FillApps();
        appStatus.Text = app.Name + " is ready. Click it to open it, or find it in the Start menu.";
    }

    private ContextMenuStrip AppMenu(WebApp app)
    {
        var menu = new ContextMenuStrip { Font = Theme.Font(9.75f), Renderer = new MenuPainter(), ShowImageMargin = false, BackColor = Theme.Surface };
        menu.Items.Add("Open", null, delegate { if (Apps.Open(app.Id)) Close(); });
        menu.Items.Add("Put on desktop", null, delegate { appStatus.Text = Apps.Shortcut(app, Apps.DesktopLink(app)) ? app.Name + " is on your desktop." : "Couldn’t add the shortcut."; });
        menu.Items.Add("Remove…", null, delegate
        {
            if (MessageBox.Show(this, "Remove " + app.Name + "? This also deletes its sign-in and everything it saved on this PC.", "arcX", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            bool gone = Apps.Remove(app);
            FillApps();
            appStatus.Text = gone ? app.Name + " was removed." : "Close " + app.Name + " first, then remove it.";
        });
        foreach (ToolStripItem item in menu.Items) { item.ForeColor = Theme.Ink; item.Padding = new Padding(4); }
        return menu;
    }

    private void Save()
    {
        Arcx.SaveSettings("mode", selected.ToString(), "engine", engineIndex.ToString(), "forget", forgetPreference ? "1" : "0",
            "newtab", newTabPreference ? "1" : "0", "tips", tipsPreference ? "1" : "0");
    }

    private void SetEngine(int index)
    {
        engineIndex = index;
        engineLabel.Text = Arcx.Engines[index].Name + "  ▾";
        for (int i = 0; i < engineMenu.Items.Count; i++) engineMenu.Items[i].Font = i == index ? Theme.Strong(9.75f) : Theme.Font(9.75f);
    }

    public void Choose(int index)
    {
        selected = index;
        for (int i = 0; i < tiles.Length; i++) tiles[i].Selected = i == index;
        var info = Arcx.Modes[index];
        var mode = info.Mode;
        modeTitle.Text = info.Title;
        modeBody.Text = info.Description;
        for (int i = 0; i < 3; i++) { factLabels[i].Text = info.Facts[i * 2]; factValues[i].Text = info.Facts[i * 2 + 1]; }

        forget.Enabled = !Arcx.AlwaysForgets(mode);
        forget.Checked = Arcx.AlwaysForgets(mode) || forgetPreference;
        newTab.Enabled = Arcx.SupportsBetterTab(mode);
        newTab.Checked = newTab.Enabled && newTabPreference;
        open.Text = "Open " + info.Title;
        // Max Privacy has no BetterTab, so its security switch takes that place.
        bool tor = mode == Mode.MaxPrivacy && Arcx.HasTor;
        newTab.Visible = !tor && Arcx.HasBetterTab;
        safest.Visible = tor;
        if (tor) safest.Checked = Arcx.TorLevel() == 1;

        getUrl = mode == Mode.MaxPrivacy ? (Arcx.HasTor ? null : Arcx.Website) : (Arcx.FindBrave() != null ? null : "https://brave.com/download/");
        if (getUrl != null) open.Text = mode == Mode.MaxPrivacy ? "Get the full build" : "Get Brave";

        if (mode == Mode.MaxPrivacy)
            status.Text = Arcx.HasTor
                ? "Connect on Tor’s welcome screen. If Tor drops, pages stop loading. Nothing falls back to your normal connection."
                : "The Tor engine isn’t in this build. Get the full arcX build from arcx.live for Max Privacy.";
        else if (getUrl != null)
            status.Text = "This mode runs on the Brave engine, which isn’t installed yet. Install it, then come back to arcX.";
        else if (mode == Mode.LowStorage)
            status.Text = "Runs in a throwaway profile that arcX deletes when you close the window.";
        else
            status.Text = "Runs in its own arcX profile, separate from your normal Brave. Sites can see your IP in this mode.";
    }

    private void ShowOnboarding(bool show)
    {
        onboarding.Visible = show;
        home.Visible = !show;
        AcceptButton = show ? onboardContinue : open;
    }

    // Ctrl+1..5 picks a mode, Ctrl+L jumps to the search box, Esc goes back.
    protected override bool ProcessCmdKey(ref Message msg, Keys keys)
    {
        if (home.Visible && open.Enabled)
        {
            int number = (int)keys - (int)(Keys.Control | Keys.D1);
            if (number >= 0 && number < tiles.Length) { Choose(number); return true; }
            if (keys == (Keys.Control | Keys.L)) { query.Focus(); query.SelectAll(); return true; }
        }
        if (keys == Keys.Escape && tips.Visible) { ShowTips(false); return true; }
        if (keys == Keys.Escape && appsPanel.Visible) { ShowApps(false); return true; }
        if (keys == Keys.Escape && settingsPanel.Visible) { ShowSettings(false); return true; }
        if (keys == Keys.Escape && onboarding.Visible) { ShowOnboarding(false); return true; }
        return base.ProcessCmdKey(ref msg, keys);
    }

    // Coming back after installing a missing engine: look for it again.
    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (getUrl != null) Choose(selected);
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int dark = Theme.Dark ? 1 : 0, caption = Theme.Page.R | Theme.Page.G << 8 | Theme.Page.B << 16;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);    // dark title bar (Windows 10 2004+)
            DwmSetWindowAttribute(Handle, 35, ref caption, 4); // title bar in the page color (Windows 11)
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    public void ShowTips(bool show)
    {
        tips.Visible = show;
        home.Visible = !show;
        AcceptButton = show ? tipsContinue : open;
    }

    private void PickUseCase(int index)
    {
        chosenUseCase = index;
        for (int i = 0; i < options.Length; i++) options[i].Selected = i == index;
        onboardContinue.Enabled = true;
        onboardContinue.Text = "Continue with " + Arcx.Modes[(int)Arcx.UseCases[index].Mode].Title;
    }

    private void FinishOnboarding()
    {
        if (chosenUseCase < 0) return;
        var useCase = Arcx.UseCases[chosenUseCase];
        Choose((int)useCase.Mode);
        subline.Text = "Suggested for " + useCase.Short + ": " + Arcx.Modes[(int)useCase.Mode].Title + ". Switch any time.";
        ShowOnboarding(false);
        Save();
    }

    private void Launch()
    {
        if (!open.Enabled) return;
        if (getUrl != null) { Links.OpenOutside(getUrl); return; }
        var mode = (Mode)selected;
        bool tor = mode == Mode.MaxPrivacy && Arcx.HasTor;
        if (tor && tipsPreference && !tipsSeen) { ShowTips(true); return; }
        bool? level = tor ? safest.Checked : (bool?)null;
        bool betterTab = newTab.Checked && Arcx.SupportsBetterTab(mode) && Arcx.HasBetterTab;
        // With nothing typed, BetterTab or Tor Browser's own page is the start page.
        string target = (betterTab || tor) && query.Text.Trim().Length == 0 ? null : Arcx.BuildTarget(Arcx.Engines[engineIndex], query.Text);
        if (target != null && Arcx.IsOn(Arcx.LoadSettings(), "clean")) target = Links.Clean(target);
        if (linkSite != null && remember.Checked) Links.SetRule(linkSite, mode);
        bool wipe = forget.Checked;
        bool useNewTab = newTab.Checked;
        Save();

        open.Enabled = false;
        open.Text = "Opening…";
        var worker = new Thread(delegate()
        {
            bool ok = Arcx.LaunchAndWait(mode, target, wipe, useNewTab, level, delegate { BeginInvoke((Action)Hide); });
            BeginInvoke((Action)delegate
            {
                if (ok) Close();
                else { open.Enabled = true; Choose(selected); Show(); }
            });
        });
        worker.IsBackground = false; // keep running until the throwaway profile is deleted
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }
}
