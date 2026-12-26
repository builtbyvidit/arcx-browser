// The arcX window: modes, Apps and Settings in a sidebar, the chosen page beside it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal sealed class Menu : Form
{
    // Layout is in 96-DPI units, scaled once at the end of the constructor.
    private const int RailWidth = 244, PageWidth = 656, WindowHeight = 584, Margin32 = 32, Inner = PageWidth - Margin32 * 2;

    private readonly RailItem[] modes = new RailItem[Arcx.Modes.Length];
    private readonly RailItem appsItem, settingsItem;
    private readonly Banner banner;
    private readonly Label status;
    private readonly Label[] factLabels = new Label[3], factValues = new Label[3];
    private readonly Toggle forget, newTab, safest, hideTips, remember;
    private readonly TextBox query, appAddress;
    private readonly Pill open, enginePicker, onboardContinue, tipsContinue, addApp;
    private readonly Panel home, onboarding, tips, settingsPage, appsPage;
    private readonly FlowLayoutPanel appList;
    private readonly Label appStatus, suggestion;
    private readonly string linkSite;
    private readonly Pill[] options = new Pill[Arcx.UseCases.Length];
    private readonly ContextMenuStrip engineMenu = NewMenu();
    private readonly ToolTip hints = new ToolTip();
    private string getUrl; // set when the chosen mode's engine is missing
    private int selected, engineIndex, chosenUseCase = -1;
    private bool forgetPreference = true, newTabPreference = true, tipsPreference = true, tipsSeen;

    // link: an address another app asked arcX to open. The user picks the mode for it.
    public Menu(bool firstRun, string link = null)
    {
        SuspendLayout();
        using (var g = CreateGraphics()) Theme.Scale = g.DpiX / 96f;
        AutoScaleMode = AutoScaleMode.None;

        Text = "arcX";
        ClientSize = new Size(RailWidth + PageWidth, WindowHeight);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Theme.Page;
        ForeColor = Theme.Ink;
        Font = Theme.Font(9.75f);
        using (var mark = Theme.MakeMark(64, true)) Icon = Icon.FromHandle(mark.GetHicon());
        if (link != null) linkSite = Links.Site(link);

        // ---------- sidebar ----------
        var rail = new Panel { Location = Point.Empty, Size = new Size(RailWidth, WindowHeight), BackColor = Theme.Rail };
        rail.Controls.Add(new PictureBox { Image = Theme.MakeMark(Theme.Px(30), true), SizeMode = PictureBoxSizeMode.CenterImage, Size = new Size(30, 30), Location = new Point(23, 20) });
        rail.Controls.Add(new Label { Text = "arcX", Font = Theme.Display(14.5f), AutoSize = true, Location = new Point(61, 21) });
        rail.Controls.Add(new Label { Text = link == null ? "Browse in" : "Open " + linkSite + " in", ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, AutoEllipsis = true, Size = new Size(204, 20), Location = new Point(20, 70) });
        for (int i = 0; i < modes.Length; i++)
        {
            int index = i;
            modes[i] = new RailItem { Text = Arcx.Modes[i].Title, Icon = Arcx.Icons[i], Tagline = Arcx.Taglines[i], Tone = Theme.Tone(Arcx.Modes[i].Mode), Location = new Point(12, 94 + i * 55), Size = new Size(220, 52), TabIndex = i };
            modes[i].Click += delegate { Choose(index); ShowPage(home); };
            modes[i].DoubleClick += delegate { Launch(); };
            modes[i].Step += delegate(int by) { int next = (index + by + modes.Length) % modes.Length; Choose(next); ShowPage(home); modes[next].Focus(); };
            hints.SetToolTip(modes[i], "Ctrl+" + (i + 1));
        }
        rail.Controls.AddRange(modes);
        var help = NewLink("Help me choose", 21, 374, Theme.Rail);
        help.LinkClicked += delegate { ShowOnboarding(); };
        rail.Controls.Add(help);
        appsItem = new RailItem { Text = "Apps", Icon = "grid", Location = new Point(12, 448), Size = new Size(220, 40), TabIndex = 6 };
        appsItem.Click += delegate { ShowApps(); };
        hints.SetToolTip(appsItem, "Turn websites into Windows apps");
        settingsItem = new RailItem { Text = "Settings", Icon = "sliders", Location = new Point(12, 490), Size = new Size(220, 40), TabIndex = 7 };
        settingsItem.Click += delegate { ShowSettings(); };
        rail.Controls.Add(appsItem);
        rail.Controls.Add(settingsItem);
        // Opens the download page. arcX itself never checks for updates in the background.
        string version = Application.ProductVersion.Substring(0, Application.ProductVersion.LastIndexOf('.'));
        var updates = NewLink("Version " + version, 21, 547, Theme.Rail);
        updates.LinkClicked += delegate { Links.OpenOutside(Arcx.Releases); };
        hints.SetToolTip(updates, "See the latest version");
        var site = NewLink("arcx.live", 160, 547, Theme.Rail);
        site.LinkClicked += delegate { Links.OpenOutside(Arcx.Website); };
        rail.Controls.Add(updates);
        rail.Controls.Add(site);

        // ---------- the chosen mode ----------
        home = NewPage();
        banner = new Banner { Location = new Point(Margin32, 24), Size = new Size(Inner, 210) };
        suggestion = new Label { ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(Inner, 18), Location = new Point(Margin32, 3), Visible = false };

        var search = new Card { Location = new Point(Margin32, 252), Size = new Size(Inner, 56) };
        enginePicker = new Pill { Chevron = true, Font = Theme.Strong(9.5f), Location = new Point(8, 8), Size = new Size(134, 40), TabIndex = 1, AccessibleDescription = "Search engine" };
        enginePicker.Click += delegate { engineMenu.Show(enginePicker, new Point(0, enginePicker.Height + Theme.Px(6))); };
        for (int i = 0; i < Arcx.Engines.Length; i++)
        {
            int index = i;
            engineMenu.Items.Add(Arcx.Engines[i].Name, null, delegate { SetEngine(index); });
        }
        foreach (ToolStripItem item in engineMenu.Items) { item.ForeColor = Theme.Ink; item.Padding = new Padding(4); }
        search.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Theme.Edge)) e.Graphics.DrawLine(pen, Theme.Px(148), Theme.Px(17), Theme.Px(148), Theme.Px(39));
        };
        query = NewField("Search or type a web address", search, 162, 296);
        query.TabIndex = 0;
        open = new Pill { Style = Pill.Kind.Primary, Text = "Open", Location = new Point(Inner - 124, 7), Size = new Size(117, 42), Font = Theme.Strong(10.5f), TabIndex = 2 };
        open.Click += delegate { Launch(); };
        search.Controls.Add(enginePicker);
        search.Controls.Add(open);

        for (int i = 0; i < 3; i++)
        {
            factLabels[i] = new Label { ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(180, 19), Location = new Point(Margin32 - 3 + i * 202, 328) };
            factValues[i] = new Label { Font = Theme.Strong(10.5f), AutoSize = false, Size = new Size(190, 24), Location = new Point(Margin32 - 3 + i * 202, 347) };
            home.Controls.Add(factLabels[i]);
            home.Controls.Add(factValues[i]);
        }

        forget = NewToggle("Forget everything when I close it", 0);
        forget.CheckedChanged += delegate { if (forget.Enabled) forgetPreference = forget.Checked; };
        newTab = NewToggle("Start on the BetterTab home page", 1);
        newTab.CheckedChanged += delegate { if (newTab.Enabled) newTabPreference = newTab.Checked; };
        safest = NewToggle("Safest level (turns JavaScript off, so some sites break)", 1);
        remember = NewToggle("Always use this mode for this site", 1);
        home.Paint += delegate(object s, PaintEventArgs e)
        {
            using (var pen = new Pen(Theme.Hairline))
                foreach (int y in new[] { 384, 432 }) e.Graphics.DrawLine(pen, Theme.Px(Margin32), Theme.Px(y), Theme.Px(Margin32 + Inner), Theme.Px(y));
        };
        status = new Label { ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(Inner, 40), Location = new Point(Margin32 - 3, 524) };
        home.Controls.AddRange(new Control[] { banner, suggestion, search, forget, newTab, safest, remember, status });

        // ---------- help me choose ----------
        onboarding = NewPage();
        Heading(onboarding, "What do you use a browser for?", "arcX suggests a mode to start with. Your answer stays on this PC and isn’t saved.");
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            options[i] = new Pill { Style = Pill.Kind.Option, Icon = Arcx.Icons[(int)Arcx.UseCases[i].Mode], Text = Arcx.UseCases[i].Text, Font = Theme.Font(10.5f), Location = new Point(Margin32, 116 + i * 58), Size = new Size(Inner, 50) };
            options[i].Click += delegate { PickUseCase(index); };
            options[i].DoubleClick += delegate { PickUseCase(index); FinishOnboarding(); };
        }
        onboarding.Controls.AddRange(options);
        var skip = new Pill { Text = "Skip", Location = new Point(Margin32 + Inner - 332, 492), Size = new Size(92, 44) };
        skip.Click += delegate { ShowPage(home); };
        onboardContinue = new Pill { Style = Pill.Kind.Primary, Text = "Continue", Location = new Point(Margin32 + Inner - 230, 492), Size = new Size(230, 44), Enabled = false };
        onboardContinue.Click += delegate { FinishOnboarding(); };
        onboarding.Controls.Add(skip);
        onboarding.Controls.Add(onboardContinue);

        // ---------- web apps ----------
        appsPage = NewPage();
        Heading(appsPage, "Apps", "Turn any website into its own Windows app, with its own window and sign-in.");
        var address = new Card { Location = new Point(Margin32, 112), Size = new Size(Inner, 56) };
        appAddress = NewField("Add a website, such as notion.so", address, 18, 430);
        addApp = new Pill { Style = Pill.Kind.Primary, Text = "Add app", Location = new Point(Inner - 124, 7), Size = new Size(117, 42) };
        addApp.Click += delegate { AddApp(appAddress.Text, null); };
        address.Controls.Add(addApp);
        appList = new FlowLayoutPanel { Location = new Point(Margin32, 182), Size = new Size(Inner + 28, 340), AutoScroll = true, BackColor = Theme.Page };
        appList.HandleCreated += delegate { if (Theme.Dark) SetWindowTheme(appList.Handle, "DarkMode_Explorer", null); };
        appStatus = new Label { ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(Inner, 36), Location = new Point(Margin32 - 3, 534) };
        appsPage.Controls.AddRange(new Control[] { address, appList, appStatus });

        // ---------- settings ----------
        settingsPage = NewPage();
        Heading(settingsPage, "Settings", null);
        var saved = Arcx.LoadSettings();
        var links = SettingsButton(0, "link", "Links from other apps", "Open links from mail, chat and other apps in arcX.", Links.Registered ? "Remove" : "Set up");
        links.Click += delegate
        {
            if (Links.Registered) { Links.Unregister(); links.Text = "Set up"; return; }
            if (!Links.Register()) { links.Text = "Couldn’t add"; return; }
            links.Text = "Remove";
            Process.Start("ms-settings:defaultapps?registeredAppUser=arcX");
        };
        SettingsToggle(1, "split", "Ask which mode to use", "When another app opens a link. Off: use the mode you opened last.", "ask", saved);
        SettingsToggle(2, "eye", "Clean links", "Remove tracking codes such as utm_source and fbclid before a page opens.", "clean", saved);
        int sites = Links.LoadRules().Count;
        var rules = SettingsButton(3, "window", "Remembered sites", sites == 0 ? "None yet. Turn on “Always use this mode” when a link opens." : sites + (sites == 1 ? " site always opens" : " sites always open") + " in the mode you chose. The list stays on this PC.", "Clear");
        rules.Enabled = sites > 0;
        rules.Click += delegate { Links.ClearRules(); rules.Enabled = false; rules.Text = "Cleared"; };
        var assistant = SettingsButton(4, "spark", "AI assistants", "Give Claude, Cursor and other AI apps their own private browser.", "Copy setup");
        assistant.Click += delegate
        {
            string exe = Application.ExecutablePath.Replace("\\", "\\\\");
            try { Clipboard.SetText("{\r\n  \"mcpServers\": {\r\n    \"arcx\": { \"command\": \"" + exe + "\", \"args\": [\"--mcp\"] }\r\n  }\r\n}"); assistant.Text = "Copied"; }
            catch (ExternalException) { assistant.Text = "Try again"; }
        };
        hints.SetToolTip(assistant, "Paste it into your assistant’s MCP settings, then restart the assistant");
        var shortcut = SettingsButton(5, "download", "Shortcuts", "Put arcX on your desktop and in the Start menu.", "Add");
        shortcut.Click += delegate { shortcut.Text = Arcx.AddShortcuts() ? "Added" : "Couldn’t add"; };

        // ---------- Max Privacy tips ----------
        tips = NewPage();
        Heading(tips, "Before you open Max Privacy", "Tor hides your IP address. These things can still give you away.");
        for (int i = 0; i < Arcx.Tips.Length / 2; i++)
        {
            int x = Margin32 + (i % 2) * 304, y = 122 + (i / 2) * 116;
            tips.Controls.Add(new IconBox(Arcx.TipIcons[i]) { Location = new Point(x, y), Size = new Size(24, 24) });
            tips.Controls.Add(new Label { Text = Arcx.Tips[i * 2], Font = Theme.Strong(10.5f), AutoSize = false, Size = new Size(250, 22), Location = new Point(x + 34, y) });
            tips.Controls.Add(new Label { Text = Arcx.Tips[i * 2 + 1], ForeColor = Theme.Muted, Font = Theme.Font(9.5f), AutoSize = false, Size = new Size(248, 78), Location = new Point(x + 34, y + 25) });
        }
        hideTips = new Toggle { Text = "Don’t show this again", Location = new Point(Margin32, 494), Size = new Size(220, 40) };
        var back = new Pill { Text = "Back", Location = new Point(Margin32 + Inner - 286, 492), Size = new Size(92, 44) };
        back.Click += delegate { ShowPage(home); };
        tipsContinue = new Pill { Style = Pill.Kind.Primary, Text = "Open Max Privacy", Location = new Point(Margin32 + Inner - 184, 492), Size = new Size(184, 44) };
        tipsContinue.Click += delegate { tipsSeen = true; tipsPreference = !hideTips.Checked; ShowPage(home); Launch(); };
        tips.Controls.AddRange(new Control[] { hideTips, back, tipsContinue });

        Controls.AddRange(new Control[] { home, onboarding, tips, settingsPage, appsPage, rail });

        int value;
        string raw;
        if (saved.TryGetValue("engine", out raw) && int.TryParse(raw, out value) && value >= 0 && value < Arcx.Engines.Length) engineIndex = value;
        if (saved.TryGetValue("forget", out raw)) forgetPreference = raw != "0";
        if (saved.TryGetValue("newtab", out raw)) newTabPreference = raw != "0";
        if (saved.TryGetValue("tips", out raw)) tipsPreference = raw != "0";
        if (saved.TryGetValue("mode", out raw) && int.TryParse(raw, out value) && value >= 0 && value < Arcx.Modes.Length) selected = value;

        if (Theme.Scale != 1f)
        {
            foreach (Control c in Controls) c.Scale(new SizeF(Theme.Scale, Theme.Scale));
            ClientSize = new Size(Theme.Px(RailWidth + PageWidth), Theme.Px(WindowHeight));
        }
        foreach (var field in new[] { query, appAddress })
        {
            field.Top = (field.Parent.Height - field.Height) / 2;
            var cue = (Label)field.Tag;
            cue.Location = new Point(field.Left + Theme.Px(1), (field.Parent.Height - cue.Height) / 2);
        }

        SetEngine(engineIndex);
        Choose(selected);
        ShowPage(home);
        if (link != null)
        {
            query.Text = link;
            ActiveControl = open; // Enter opens it
            help.Visible = false;
        }
        else if (firstRun) ShowOnboarding();
        else ActiveControl = query; // start typing right away

        ResumeLayout(false);
        PerformLayout();
    }

    // ---------- building blocks ----------
    private static Panel NewPage()
    {
        return new Panel { Location = new Point(RailWidth, 0), Size = new Size(PageWidth, WindowHeight), BackColor = Theme.Page, Visible = false };
    }

    private static void Heading(Panel page, string title, string text)
    {
        page.Controls.Add(new Label { Text = title, Font = Theme.Display(20f), AutoSize = true, Location = new Point(Margin32 - 5, 26) });
        if (text != null) page.Controls.Add(new Label { Text = text, ForeColor = Theme.Muted, Font = Theme.Font(10.5f), AutoSize = true, Location = new Point(Margin32 - 3, 68) });
    }

    private static LinkLabel NewLink(string text, int x, int y, Color back)
    {
        return new LinkLabel { Text = text, Font = Theme.Font(9f), AutoSize = true, Location = new Point(x, y), LinkColor = Theme.Muted, ActiveLinkColor = Theme.Ink, LinkBehavior = LinkBehavior.HoverUnderline, BackColor = back };
    }

    private static ContextMenuStrip NewMenu()
    {
        return new ContextMenuStrip { Font = Theme.Font(9.75f), Renderer = new MenuPainter(), ShowImageMargin = false, BackColor = Theme.Field };
    }

    // The system placeholder is unreadable on dark backgrounds, so each field gets its own label.
    private static TextBox NewField(string hint, Card holder, int x, int width)
    {
        var field = new TextBox { BorderStyle = BorderStyle.None, Font = Theme.Font(11f), Location = new Point(x, 16), Width = width, BackColor = Theme.Field, ForeColor = Theme.Ink, AccessibleName = hint };
        var cue = new Label { Text = hint, Font = field.Font, ForeColor = Theme.Faint, BackColor = Theme.Field, AutoSize = true, Location = new Point(x, 16), Cursor = Cursors.IBeam };
        field.Tag = cue;
        cue.Click += delegate { field.Focus(); };
        holder.Click += delegate { field.Focus(); };
        field.TextChanged += delegate { cue.Visible = field.TextLength == 0; };
        field.GotFocus += delegate { holder.Border = Theme.AccentInk; holder.BorderWidth = 2; holder.Invalidate(); };
        field.LostFocus += delegate { holder.Border = Theme.Edge; holder.BorderWidth = 1; holder.Invalidate(); };
        holder.Controls.Add(cue);
        holder.Controls.Add(field);
        return field;
    }

    private static Toggle NewToggle(string text, int row) { return new Toggle { Text = text, Location = new Point(Margin32, 387 + row * 48), Size = new Size(Inner, 43) }; }

    private Panel SettingsRow(int row, string icon, string title, string text)
    {
        var line = new Panel { Location = new Point(Margin32, 82 + row * 78), Size = new Size(Inner, 78), BackColor = Theme.Page };
        line.Controls.Add(new IconBox(icon) { Location = new Point(0, 18), Size = new Size(24, 24) });
        line.Controls.Add(new Label { Text = title, Font = Theme.Strong(10.5f), AutoSize = false, Size = new Size(400, 22), Location = new Point(38, 14) });
        line.Controls.Add(new Label { Text = text, ForeColor = Theme.Muted, Font = Theme.Font(9f), AutoSize = false, Size = new Size(420, 34), Location = new Point(38, 37) });
        if (row > 0) line.Paint += delegate(object s, PaintEventArgs e) { using (var pen = new Pen(Theme.Hairline)) e.Graphics.DrawLine(pen, 0, 0, line.Width, 0); };
        settingsPage.Controls.Add(line);
        return line;
    }

    private Pill SettingsButton(int row, string icon, string title, string text, string button)
    {
        var pill = new Pill { Text = button, AccessibleDescription = title, Location = new Point(Inner - 112, 20), Size = new Size(112, 38), Font = Theme.Strong(9.5f) };
        SettingsRow(row, icon, title, text).Controls.Add(pill);
        return pill;
    }

    private void SettingsToggle(int row, string icon, string title, string text, string name, Dictionary<string, string> saved)
    {
        var toggle = new Toggle { AccessibleName = title, Checked = Arcx.IsOn(saved, name), Location = new Point(Inner - 48, 22), Size = new Size(48, 34) };
        toggle.CheckedChanged += delegate { Arcx.SaveSettings(name, toggle.Checked ? "1" : "0"); };
        SettingsRow(row, icon, title, text).Controls.Add(toggle);
    }

    // ---------- pages ----------
    private void ShowPage(Panel page)
    {
        page.Visible = true;
        foreach (var other in new[] { home, onboarding, tips, settingsPage, appsPage }) if (other != page) other.Visible = false;
        appsItem.Selected = page == appsPage;
        settingsItem.Selected = page == settingsPage;
        for (int i = 0; i < modes.Length; i++)
        {
            modes[i].Selected = i == selected && page != appsPage && page != settingsPage;
            modes[i].TabStop = i == selected; // Tab reaches the chosen mode, arrow keys move between them
        }
        AcceptButton = page == home ? open : page == appsPage ? addApp : page == tips ? tipsContinue : page == onboarding ? onboardContinue : null;
    }

    public void ShowSettings() { ShowPage(settingsPage); }
    public void ShowTips() { ShowPage(tips); }
    public void ShowOnboarding() { ShowPage(onboarding); }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr window, string app, string ids);

    public void ShowApps()
    {
        FillApps();
        appStatus.Text = "Add a site twice to use two accounts. Sites can see your IP address.";
        ShowPage(appsPage);
        appAddress.Focus();
    }

    // Added apps first, then suggestions that aren't added yet.
    private void FillApps()
    {
        var apps = Apps.Load();
        appList.SuspendLayout();
        while (appList.Controls.Count > 0) appList.Controls[0].Dispose();
        if (apps.Count > 0) AddTiles("Your apps", apps);
        var ideas = new List<WebApp>();
        foreach (var idea in Apps.Suggestions) if (!apps.Exists(a => a.Url == idea.Url)) ideas.Add(idea);
        if (ideas.Count > 0) AddTiles("Suggestions", ideas);
        appList.ResumeLayout();
    }

    private void AddTiles(string title, List<WebApp> list)
    {
        appList.Controls.Add(new Label { Text = title, ForeColor = Theme.Muted, Font = Theme.Strong(9.5f), AutoSize = false, Size = new Size(Theme.Px(Inner - 8), Theme.Px(28)), Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft });
        for (int i = 0; i < list.Count; i++)
        {
            var app = list[i];
            var tile = new AppTile(app);
            tile.MouseClick += delegate
            {
                // Adding rebuilds the list, so let this click finish first.
                if (app.Id == null) BeginInvoke((Action)delegate { AddApp(app.Url, app.Name); });
                else if (Apps.Open(app.Id)) Close();
            };
            tile.MenuWanted += delegate { AppMenu(app).Show(tile, new Point(tile.Width - Theme.Px(40), Theme.Px(44))); };
            if (i == list.Count - 1) appList.SetFlowBreak(tile, true);
            appList.Controls.Add(tile);
        }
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
        var menu = NewMenu();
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

    // ---------- choosing and opening a mode ----------
    private void Save()
    {
        Arcx.SaveSettings("mode", selected.ToString(), "engine", engineIndex.ToString(), "forget", forgetPreference ? "1" : "0",
            "newtab", newTabPreference ? "1" : "0", "tips", tipsPreference ? "1" : "0");
    }

    private void SetEngine(int index)
    {
        engineIndex = index;
        enginePicker.Text = Arcx.Engines[index].Name;
        for (int i = 0; i < engineMenu.Items.Count; i++) engineMenu.Items[i].Font = i == index ? Theme.Strong(9.75f) : Theme.Font(9.75f);
    }

    public void Choose(int index)
    {
        selected = index;
        var info = Arcx.Modes[index];
        var mode = info.Mode;
        Theme.Accent = Theme.Tone(mode);
        banner.Show(info);
        for (int i = 0; i < 3; i++) { factLabels[i].Text = info.Facts[i * 2]; factValues[i].Text = info.Facts[i * 2 + 1]; }

        forget.Enabled = !Arcx.AlwaysForgets(mode);
        forget.Checked = Arcx.AlwaysForgets(mode) || forgetPreference;
        // The second row fits the mode: Tor's security switch, or the home page.
        bool tor = mode == Mode.MaxPrivacy && Arcx.HasTor, homePage = Arcx.SupportsBetterTab(mode) && Arcx.HasBetterTab && linkSite == null;
        newTab.Enabled = Arcx.SupportsBetterTab(mode);
        newTab.Checked = newTab.Enabled && newTabPreference;
        newTab.Visible = homePage;
        safest.Visible = tor;
        if (tor) safest.Checked = Arcx.TorLevel() == 1;
        remember.Visible = linkSite != null;
        remember.Top = Theme.Px(387 + (tor ? 2 : 1) * 48);

        getUrl = mode == Mode.MaxPrivacy ? (Arcx.HasTor ? null : Arcx.Website) : (Arcx.FindBrave() != null ? null : "https://brave.com/download/");
        open.Text = getUrl == null ? "Open" : mode == Mode.MaxPrivacy ? "Get full arcX" : "Get Brave";
        open.AccessibleName = getUrl == null ? "Open " + info.Title : open.Text;
        status.Top = Theme.Px(linkSite != null && tor ? 536 : homePage || tor || linkSite != null ? 492 : 444);

        if (mode == Mode.MaxPrivacy)
            status.Text = Arcx.HasTor
                ? "Connect on Tor’s welcome screen. If Tor drops, pages stop loading. Nothing falls back to your normal connection."
                : "This copy of arcX doesn’t include the Tor engine. Get the full build from arcx.live for Max Privacy.";
        else if (getUrl != null)
            status.Text = "This mode runs on the Brave engine, which isn’t installed yet. Install it, then come back to arcX.";
        else if (mode == Mode.LowStorage)
            status.Text = "Sites can see your IP address in this mode.";
        else
            status.Text = "Kept separate from your normal Brave. Sites can see your IP address in this mode.";
        // The accent color changed.
        foreach (var field in new[] { query, appAddress }) if (field.Focused) ((Card)field.Parent).Border = Theme.AccentInk;
        Invalidate(true);
    }

    // Ctrl+1..5 picks a mode, Ctrl+L jumps to the search box, Esc goes back.
    protected override bool ProcessCmdKey(ref Message msg, Keys keys)
    {
        if (open.Enabled)
        {
            int number = (int)keys - (int)(Keys.Control | Keys.D1);
            if (number >= 0 && number < modes.Length) { Choose(number); ShowPage(home); return true; }
            if (keys == (Keys.Control | Keys.L)) { ShowPage(home); query.Focus(); query.SelectAll(); return true; }
            if (keys == Keys.Escape && !home.Visible) { ShowPage(home); return true; }
        }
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
            int dark = Theme.Dark ? 1 : 0, caption = Theme.Rail.R | Theme.Rail.G << 8 | Theme.Rail.B << 16;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);    // dark title bar (Windows 10 2004+)
            DwmSetWindowAttribute(Handle, 35, ref caption, 4); // title bar in the sidebar color (Windows 11)
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    private void PickUseCase(int index)
    {
        chosenUseCase = index;
        for (int i = 0; i < options.Length; i++) options[i].Selected = i == index;
        onboardContinue.Enabled = true;
        onboardContinue.Text = "Continue with " + Arcx.Modes[(int)Arcx.UseCases[index].Mode].Title;
        Choose((int)Arcx.UseCases[index].Mode);
        ShowPage(onboarding); // moves the sidebar highlight to the suggested mode
    }

    private void FinishOnboarding()
    {
        if (chosenUseCase < 0) return;
        var useCase = Arcx.UseCases[chosenUseCase];
        Choose((int)useCase.Mode);
        suggestion.Text = "Suggested for " + useCase.Short + ". Pick another mode on the left any time.";
        suggestion.Visible = true;
        ShowPage(home);
        query.Focus();
        Save();
    }

    private void Launch()
    {
        if (!open.Enabled) return;
        if (getUrl != null) { Links.OpenOutside(getUrl); return; }
        var mode = (Mode)selected;
        bool tor = mode == Mode.MaxPrivacy && Arcx.HasTor;
        if (tor && tipsPreference && !tipsSeen) { ShowTips(); return; }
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

// A small line icon in the accent color.
internal sealed class IconBox : Control
{
    private readonly string icon;

    public IconBox(string name)
    {
        icon = name;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
        AccessibleRole = AccessibleRole.Graphic;
        TabStop = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Theme.DrawIcon(e.Graphics, icon, new RectangleF(1, 1, Width - 3, Height - 3), Theme.AccentInk);
    }
}
