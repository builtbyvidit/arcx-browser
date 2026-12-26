// Web apps: any website in its own window, with its own sign-in, icon and Start menu entry.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

internal sealed class WebApp
{
    public string Id, Name, Url; // Id is null for a suggestion that isn't added yet
    public WebApp(string id, string name, string url) { Id = id; Name = name; Url = url; }
}

internal static class Apps
{
    // Popular services without a full Windows app of their own.
    public static readonly WebApp[] Suggestions = {
        new WebApp(null, "Gmail", "https://mail.google.com/"),
        new WebApp(null, "Google Calendar", "https://calendar.google.com/"),
        new WebApp(null, "Google Docs", "https://docs.google.com/"),
        new WebApp(null, "Google Keep", "https://keep.google.com/"),
        new WebApp(null, "Google Meet", "https://meet.google.com/"),
        new WebApp(null, "Google Maps", "https://www.google.com/maps"),
        new WebApp(null, "YouTube", "https://www.youtube.com/"),
        new WebApp(null, "YouTube Music", "https://music.youtube.com/"),
        new WebApp(null, "LinkedIn", "https://www.linkedin.com/"),
        new WebApp(null, "Reddit", "https://www.reddit.com/"),
        new WebApp(null, "Pinterest", "https://www.pinterest.com/"),
        new WebApp(null, "X", "https://x.com/")
    };

    private static string Root { get { return Path.Combine(Path.GetDirectoryName(Arcx.SettingsFile), "apps"); } }
    private static string ListFile { get { return Path.Combine(Root, "apps.ini"); } }
    private static string Folder(WebApp app) { return Path.Combine(Root, app.Id); }
    public static string StartMenuLink(WebApp app) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), app.Name + " (arcX).lnk"); }
    public static string DesktopLink(WebApp app) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), app.Name + " (arcX).lnk"); }

    public static List<WebApp> Load()
    {
        var apps = new List<WebApp>();
        try
        {
            if (File.Exists(ListFile))
                foreach (string line in File.ReadAllLines(ListFile))
                {
                    string[] part = line.Split(new[] { '|' }, 3);
                    // The id becomes a folder name, so accept only what Add creates.
                    if (part.Length == 3 && part[0].Length == 12 && part[0].Trim("0123456789abcdef".ToCharArray()).Length == 0 && Arcx.NormalizeUrl(part[2]) != null)
                        apps.Add(new WebApp(part[0], part[1], part[2]));
                }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return apps;
    }

    private static void Save(List<WebApp> apps)
    {
        var lines = new List<string>();
        foreach (var app in apps) lines.Add(app.Id + "|" + app.Name + "|" + app.Url);
        Directory.CreateDirectory(Root);
        File.WriteAllLines(ListFile, lines.ToArray());
    }

    // Adds an app and its Start menu entry. The same site can be added again for a second account.
    public static WebApp Add(string address, string name)
    {
        string url = Arcx.NormalizeUrl(address);
        if (url == null) return null;
        url = Links.Clean(url);
        if (name == null) name = NameFor(url);
        var apps = Load();
        string unique = name;
        for (int i = 2; apps.Exists(a => string.Equals(a.Name, unique, StringComparison.OrdinalIgnoreCase)); i++) unique = name + " " + i;
        var app = new WebApp(Guid.NewGuid().ToString("N").Substring(0, 12), unique, url);
        try
        {
            Directory.CreateDirectory(Folder(app));
            string icon = Path.Combine(Folder(app), "app.ico");
            Arcx.WriteIcon(icon, size => Theme.MakeLetter(app.Name, size));
            apps.Add(app);
            Save(apps);
            Shortcut(app, StartMenuLink(app));
            return app;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public static bool Shortcut(WebApp app, string path)
    {
        return Arcx.CreateShortcut(path, "--app " + app.Id, Path.Combine(Folder(app), "app.ico"), app.Name + " in its own window");
    }

    // A readable name from the address: known services by name, otherwise the main part of the host.
    public static string NameFor(string url)
    {
        string site = Links.Site(url);
        foreach (var known in Suggestions) if (Links.Site(known.Url) == site && (site != "google.com" || url.StartsWith(known.Url))) return known.Name;
        string[] part = site.Split('.');
        string word = part[0];
        if (part.Length > 2 && Array.IndexOf(new[] { "app", "web", "my", "m", "mail", "login", "go", "en", "in" }, word) >= 0) word = part[1];
        foreach (char bad in Path.GetInvalidFileNameChars()) word = word.Replace(bad, '-');
        return word.Length == 0 ? "App" : char.ToUpperInvariant(word[0]) + word.Substring(1);
    }

    public static bool Open(string id)
    {
        var app = Load().Find(a => a.Id == id);
        if (app == null) { Arcx.Fail("This app was removed from arcX. You can delete its shortcut."); return false; }
        string brave = Arcx.FindBrave();
        if (brave == null) { Arcx.Fail("Apps run on the Brave engine. Install Brave from brave.com/download, then try again."); return false; }
        var start = new ProcessStartInfo(brave, "--user-data-dir=\"" + Path.Combine(Folder(app), "profile") + "\" --no-first-run --no-default-browser-check --app=\"" + app.Url + "\"") {
            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(brave)
        };
        try { using (Process.Start(start)) return true; }
        catch (System.ComponentModel.Win32Exception error) { Arcx.Fail("Could not open " + app.Name + ": " + error.Message); return false; }
    }

    // Deletes the app, its sign-in and its shortcuts. False if its window is still open.
    public static bool Remove(WebApp app)
    {
        string running = Path.Combine(Folder(app), "profile", "lockfile");
        try { if (File.Exists(running)) using (new FileStream(running, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        try
        {
            var apps = Load();
            apps.RemoveAll(a => a.Id == app.Id);
            Save(apps);
            File.Delete(StartMenuLink(app));
            File.Delete(DesktopLink(app));
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        Arcx.DeleteProfile(Folder(app));
        return true;
    }
}

// One web app, or a suggestion to add. The "…" corner opens its menu.
internal sealed class AppTile : Control
{
    public readonly WebApp App;
    public event Action MenuWanted;
    private readonly Bitmap icon;
    private bool hover;

    public AppTile(WebApp app)
    {
        App = app;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = new Size(Theme.Px(132), Theme.Px(94));
        Margin = new Padding(0, 0, Theme.Px(9), Theme.Px(10));
        Cursor = Cursors.Hand;
        icon = Theme.MakeLetter(app.Name, Theme.Px(34));
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = (app.Id == null ? "Add " : "Open ") + app.Name;
    }

    private bool Added { get { return App.Id != null; } }
    private Rectangle Corner { get { return new Rectangle(Width - Theme.Px(32), 0, Theme.Px(32), Theme.Px(28)); } }

    protected override void Dispose(bool disposing) { if (disposing) icon.Dispose(); base.Dispose(disposing); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (Added && MenuWanted != null && (e.Button == MouseButtons.Right || Corner.Contains(e.Location))) MenuWanted();
        else if (e.Button == MouseButtons.Left) base.OnMouseClick(e);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { base.OnMouseClick(new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0)); e.Handled = true; }
        else if (Added && MenuWanted != null && (e.KeyCode == Keys.Apps || e.KeyCode == Keys.Delete)) { MenuWanted(); e.Handled = true; }
        base.OnKeyDown(e);
    }
    protected override bool IsInputKey(Keys key) { return key == Keys.Enter || base.IsInputKey(key); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Page);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Theme.Round(new RectangleF(1, 1, Width - 3, Height - 3), Theme.Px(16)))
        {
            if (Added || hover) using (var brush = new SolidBrush(hover ? Theme.Hover : Theme.Surface)) g.FillPath(brush, path);
            using (var pen = new Pen(hover || Focused ? Theme.Edge : Theme.Hairline)) { if (!Added) pen.DashStyle = DashStyle.Dash; g.DrawPath(pen, path); }
        }
        g.DrawImage(icon, new Rectangle((Width - icon.Width) / 2, Theme.Px(11), icon.Width, icon.Height));
        const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        int edge = Theme.Px(6);
        using (var title = Theme.Strong(9.5f)) TextRenderer.DrawText(g, App.Name, title, new Rectangle(edge, Theme.Px(48), Width - edge * 2, Theme.Px(20)), Theme.Ink, flags);
        using (var small = Theme.Font(8.5f)) TextRenderer.DrawText(g, Added ? Links.Site(App.Url) : "+ Add", small, new Rectangle(edge, Theme.Px(67), Width - edge * 2, Theme.Px(17)), Theme.Muted, flags);
        if (Added)
            using (var brush = new SolidBrush(Theme.Muted))
                for (int i = 0; i < 3; i++) g.FillEllipse(brush, Width - Theme.Px(26) + i * Theme.Px(5), Theme.Px(13), Theme.Px(3), Theme.Px(3));
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(Theme.Ink) { DashStyle = DashStyle.Dot })
            using (var ring = Theme.Round(new RectangleF(Theme.Px(4), Theme.Px(4), Width - Theme.Px(9), Height - Theme.Px(9)), Theme.Px(12))) g.DrawPath(pen, ring);
    }
}
