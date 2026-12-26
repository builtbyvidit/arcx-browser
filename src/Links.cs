// Links from other apps: tracking removal, per-site mode rules and Windows browser registration.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Links
{
    // ---------- tracking removal ----------

    // Parameters that only identify the click or the campaign. Nothing a page needs to work.
    private static readonly HashSet<string> Trackers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "fbclid", "gclid", "dclid", "gbraid", "wbraid", "gclsrc", "msclkid", "yclid", "twclid", "ttclid", "li_fat_id",
        "igshid", "igsh", "mc_eid", "mc_cid", "mkt_tok", "_hsenc", "_hsmi", "vero_id", "oly_enc_id", "oly_anon_id", "srsltid", "epik"
    };

    // Removes tracking parameters and skips known "you are leaving" redirects. The rest of the URL is kept byte for byte.
    public static string Clean(string url)
    {
        for (int hop = 0; hop < 3; hop++)
        {
            string inner = Unwrap(url);
            if (inner == null) break;
            url = inner;
        }
        int hash = url.IndexOf('#');
        string fragment = hash >= 0 ? url.Substring(hash) : "";
        string head = hash >= 0 ? url.Substring(0, hash) : url;
        int mark = head.IndexOf('?');
        if (mark < 0) return url;
        var kept = new List<string>();
        foreach (string part in head.Substring(mark + 1).Split('&'))
        {
            string name = part.Split('=')[0];
            if (!Trackers.Contains(name) && !name.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)) kept.Add(part);
        }
        string query = string.Join("&", kept.ToArray());
        return head.Substring(0, mark) + (query.Length > 0 ? "?" + query : "") + fragment;
    }

    private static string Unwrap(string url)
    {
        Uri uri;
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return null;
        string host = uri.Host.ToLowerInvariant(), name = null;
        if (host.StartsWith("www.")) host = host.Substring(4);
        if (host == "google.com" && uri.AbsolutePath == "/url") name = "q|url";
        else if ((host == "l.facebook.com" || host == "lm.facebook.com" || host == "l.instagram.com") && (uri.AbsolutePath == "/l.php" || uri.AbsolutePath == "/")) name = "u";
        else if (host == "youtube.com" && uri.AbsolutePath == "/redirect") name = "q";
        if (name == null) return null;
        foreach (string part in uri.Query.TrimStart('?').Split('&'))
        {
            int eq = part.IndexOf('=');
            if (eq <= 0 || Array.IndexOf(name.Split('|'), part.Substring(0, eq)) < 0) continue;
            string target = Uri.UnescapeDataString(part.Substring(eq + 1));
            if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return Arcx.NormalizeUrl(target);
        }
        return null;
    }

    // ---------- site rules ----------

    private static string RulesFile { get { return Path.Combine(Path.GetDirectoryName(Arcx.SettingsFile), "sites.ini"); } }

    public static string Site(string url)
    {
        Uri uri;
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return "";
        string host = uri.Host.ToLowerInvariant();
        return host.StartsWith("www.") ? host.Substring(4) : host;
    }

    public static Dictionary<string, Mode> LoadRules()
    {
        var rules = new Dictionary<string, Mode>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(RulesFile))
                foreach (string line in File.ReadAllLines(RulesFile))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    foreach (var info in Arcx.Modes)
                        if (info.Key == line.Substring(eq + 1).Trim()) rules[line.Substring(0, eq).Trim()] = info.Mode;
                }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return rules;
    }

    public static void SetRule(string site, Mode mode)
    {
        var rules = LoadRules();
        rules[site] = mode;
        var lines = new List<string>();
        foreach (var rule in rules) lines.Add(rule.Key + "=" + Arcx.Modes[(int)rule.Value].Key);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(RulesFile));
            File.WriteAllLines(RulesFile, lines.ToArray());
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void ClearRules()
    {
        try { File.Delete(RulesFile); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // The mode this address must use, or null to ask. Onion sites only exist inside Tor.
    // A rule for example.com also covers its subdomains; the longest match wins.
    public static Mode? ModeFor(string url)
    {
        string site = Site(url);
        if (site.EndsWith(".onion")) return Mode.MaxPrivacy;
        string best = null;
        var rules = LoadRules();
        foreach (string rule in rules.Keys)
            if ((site == rule.ToLowerInvariant() || site.EndsWith("." + rule, StringComparison.OrdinalIgnoreCase)) && (best == null || rule.Length > best.Length)) best = rule;
        return best == null ? (Mode?)null : rules[best];
    }

    // ---------- Windows browser registration (current user only) ----------

    private const string ClientKey = @"Software\Clients\StartMenuInternet\arcX";
    private const string ClassKey = @"Software\Classes\arcXURL";

    private static string OpenCommand { get { return "\"" + Application.ExecutablePath + "\" --open \"%1\""; } }

    public static bool Registered
    {
        get
        {
            using (var key = Registry.CurrentUser.OpenSubKey(ClassKey + @"\shell\open\command"))
                return key != null && string.Equals(key.GetValue("") as string, OpenCommand, StringComparison.OrdinalIgnoreCase);
        }
    }

    // Lists arcX in Settings > Default apps. Windows only lets the user make the final choice there.
    public static bool Register()
    {
        try
        {
            string exe = Application.ExecutablePath;
            Set(ClassKey, "", "arcX URL");
            Set(ClassKey, "URL Protocol", "");
            Set(ClassKey + @"\DefaultIcon", "", exe + ",0");
            Set(ClassKey + @"\shell\open\command", "", OpenCommand);
            Set(ClientKey, "", "arcX");
            Set(ClientKey + @"\DefaultIcon", "", exe + ",0");
            Set(ClientKey + @"\shell\open\command", "", "\"" + exe + "\"");
            Set(ClientKey + @"\Capabilities", "ApplicationName", "arcX");
            Set(ClientKey + @"\Capabilities", "ApplicationDescription", "Opens each link in the browsing mode you choose.");
            Set(ClientKey + @"\Capabilities", "ApplicationIcon", exe + ",0");
            Set(ClientKey + @"\Capabilities\URLAssociations", "http", "arcXURL");
            Set(ClientKey + @"\Capabilities\URLAssociations", "https", "arcXURL");
            Set(@"Software\RegisteredApplications", "arcX", ClientKey + @"\Capabilities");
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (System.Security.SecurityException) { return false; }
    }

    public static void Unregister()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(ClassKey, false);
            Registry.CurrentUser.DeleteSubKeyTree(ClientKey, false);
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true))
                if (key != null) key.DeleteValue("arcX", false);
        }
        catch (UnauthorizedAccessException) { }
        catch (System.Security.SecurityException) { }
    }

    private static void Set(string path, string name, string value)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(path)) key.SetValue(name, value);
    }

    // Opens a help or download page. If arcX is the default browser, use Edge so that
    // "Get Brave" still works on a PC where no arcX mode can open yet.
    public static void OpenOutside(string url)
    {
        bool isDefault = false;
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"))
            isDefault = key != null && (key.GetValue("ProgId") as string) == "arcXURL";
        try { Process.Start((isDefault ? "microsoft-edge:" : "") + url); }
        catch (System.ComponentModel.Win32Exception) { Arcx.Fail("Open this address in a browser: " + url); }
    }
}
