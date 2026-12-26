# arcX Browser

**The right browser mode for every link, for you and your AI assistant.** arcX picks the mode, remembers it per site,
strips tracking from links, and gives AI assistants a private browser of their own. It is built on two open-source engines:
**Tor Browser** (Firefox) for Max Privacy, and **Brave** (Chromium, with Shields) for everything else.
The home page is [BetterTab](extensions/bettertab/README.md). Website: [arcx.live](https://arcx.live)

![arcX in dark mode with Max Privacy selected](https://raw.githubusercontent.com/builtbyvidit/arcx-browser/main/docs/home-dark.png)

## Download

| Package | For |
|---|---|
| [**arcX for Windows (64-bit)**](https://github.com/builtbyvidit/arcx-browser/releases/latest/download/arcX-Windows-x64.zip) | Most people. Includes Tor Browser. |
| [Without Tor](https://github.com/builtbyvidit/arcx-browser/releases/latest/download/arcX-Windows-NoTor.zip) | Small download, no Max Privacy mode. |

1. Extract the whole zip into a folder you want to keep, such as Documents. Don't run arcX from inside the zip.
2. Open `arcX.exe`. It isn't code-signed yet, so Windows may show a warning the first time.
3. Open **Settings** and click **Add** next to Shortcuts to put arcX on your desktop and in the Start menu.

## Modes

| Mode | Engine | What it does |
|---|---|---|
| **Daily Use** | Brave + Shields | Everyday browsing, streaming, shopping. Ads and trackers blocked. Sites can see your IP. |
| **Max Privacy** | Tor Browser | Three Tor relays per connection. Your Wi‑Fi/ISP can't see which sites you visit; sites see a Tor exit IP, not yours. Site lookups go through Tor instead of the Windows DNS cache. If Tor drops, pages stop loading — no fallback to your normal connection. |
| **Low RAM** | Brave + Shields | At most 3 renderer processes, for older laptops and many tabs. |
| **Low Storage** | Brave + Shields | 16 MB disk cache, no shader cache, throwaway profile deleted on close. |
| **Power** | Brave + Shields | GPU rasterization, no background-tab throttling. For dev tools and heavy web apps. |

## Links from other apps

In **Settings > Links from other apps**, click **Set up** and choose arcX as your default browser in Windows.
Links from mail, chat and documents then come to arcX first:

- **Pick a mode** for the link, or turn on **Always use this mode for this site** to skip the question next time.
- **`.onion` links always open in Max Privacy.** They never go to a normal browser.
- **Tracking is removed** before the page opens: `utm_*`, `fbclid`, `gclid` and similar codes, plus Google, Facebook, Instagram and YouTube redirect links.

Remembered sites are stored as plain text in `%LOCALAPPDATA%\arcX\sites.ini`. Don't use the switch for sites you want no trace of.

![Choosing a mode for a link](https://raw.githubusercontent.com/builtbyvidit/arcx-browser/main/docs/link-dark.png)

## Websites as apps

In **Apps**, turn any website into its own Windows app: Gmail, Google Calendar, YouTube, or any address you type.
Each app gets its own window, taskbar entry, Start menu entry and sign-in, kept apart from the arcX modes and your normal browser.
Add the same site twice to use two accounts side by side. Removing an app deletes everything it saved on the PC.

Apps run on Brave, so they need an internet connection unless the website itself works offline.

![The Apps screen](https://raw.githubusercontent.com/builtbyvidit/arcx-browser/main/docs/apps-dark.png)

## AI assistants (MCP)

arcX is also an [MCP](https://modelcontextprotocol.io) server, so Claude, Cursor and other assistants can browse with it.
In **Settings > AI assistants**, click **Copy setup** and paste it into your assistant's MCP settings. For Claude Code:

```powershell
claude mcp add arcx -- "C:\path\to\arcX.exe" --mcp
```

| The assistant can | The assistant can't |
|---|---|
| Open and read pages, click, type, go back, take screenshots | See your logins, history or normal browser windows |
| Show you a page in the arcX mode you want | Fill in password, card or one-time-code fields that a site marks as such |
| | Open local files or download files |

It works in its own Brave window that you can watch. The profile is deleted when the assistant disconnects.
Add `--headless` after `--mcp` to hide the window. Web pages can still try to mislead an assistant, so check important actions yourself.
Pages inside frames and some custom controls can't be read yet.

## Features
- **Onboarding:** "What do you mainly use your browser for?" suggests a starting mode. The answer is never saved or sent.
- **Forget on close:** a throwaway profile that arcX deletes when the window closes. It's always on in Max Privacy and Low Storage. Profiles left behind by a crash are removed the next time arcX opens.
- **Separate profiles:** arcX never touches your normal Brave profile.
- **Search engines:** DuckDuckGo, Brave Search, Startpage, Mojeek, Google, Bing. Type words to search or an address to go straight there.
- **BetterTab home page** in Daily Use and Power. Toggle it off to get Brave's own new tab.
- **Safest level** switch in Max Privacy: turns on Tor Browser's own "Safest" setting, which disables JavaScript. Many sites break. It is off by default.
- **Before you open Max Privacy:** a short screen with the habits that can identify you even over Tor. It can be turned off.
- **Shortcuts:** `arcX.exe --mode daily|max|lowram|lowstorage|power [--safest] [--url https://…]`, or `arcX.exe --open https://…` to use your site rules
- **Light and dark:** follows the Windows app mode.
- **Keyboard:** Ctrl+1 to Ctrl+5 pick a mode, Ctrl+L jumps to the search box, Enter opens, Esc goes back.
- **No telemetry, no accounts, no ads** in arcX itself.

| Light mode | Before Max Privacy opens |
|---|---|
| ![arcX in light mode](https://raw.githubusercontent.com/builtbyvidit/arcx-browser/main/docs/home-light.png) | ![Six tips for staying private](https://raw.githubusercontent.com/builtbyvidit/arcx-browser/main/docs/tips-dark.png) |

## What arcX does not do

Be honest with your users about these:

- Only **Max Privacy** hides your IP. In every other mode, sites see your real IP.
- Your Wi‑Fi owner can still see *that* you use Tor, and when — just not which sites.
- Logging in to a site identifies you to that site in any mode.
- Max Privacy is Tor Browser, so it is as private as Tor Browser, not more. Someone who can watch both your connection and the site can match the timing.
- "Safest" is stricter against attacks, but it does not hide you better from the sites you log in to.
- Spyware or monitoring software on the PC can see everything, in any browser.
- Some sites block Tor or show CAPTCHAs in Max Privacy.
- **BetterTab makes its own network requests**: app icons (Google favicon service, Brandfetch), weather (Open‑Meteo, only if you add the widget), a daily update check (api.github.com), and Gmail/Calendar widgets if you add them. Turn BetterTab off for a home page that makes no requests.

## Folder permissions

The first time Max Privacy opens, arcX gives its own `engines\tor\Browser` folder standard Windows permissions
(system, administrators and you: full; other users: read). Unusual permissions inherited from the parent folder
can stop Tor Browser's sandbox from starting. arcX changes no other folder and never turns the sandbox off.

## Requirements

- Windows 10 or 11
- [Brave](https://brave.com/download/) installed, for Daily Use, Low RAM, Low Storage and Power
- The Tor engine, bundled in the full build, for Max Privacy

## Build

Needs the .NET Framework 4 compiler (built into Windows), 7‑Zip, and Git for Windows (for `gpg`).

```powershell
# Launcher + BetterTab, no Tor engine
.\Build.ps1

# Full build: download the Tor Browser portable installer and its .asc signature from
# https://www.torproject.org/download/ and the signing key from
# https://support.torproject.org/tor-browser/getting-started/verifying-tor-browser/
.\Build.ps1 -Installer .\tor-browser-windows-x86_64-portable-16.0.4.exe -SigningKey .\tor-browser-signing-key.asc
```

The build checks the Tor installer against the pinned Tor Browser Developers key
(`EF6E286DDA85EA2A4BA7DE684E2C6E8793298290`) and refuses to package it if the signature doesn't match.
Output goes to `dist\` with a `.sha256` file.

Project layout:

```
src/arcX.cs               modes, settings and launching (C# 5)
src/Menu.cs               the arcX window (WinForms)
src/Controls.cs           sidebar, banner, buttons and switches
src/Theme.cs              colors, type and icons
src/Links.cs              link cleaning, site rules, Windows browser registration
src/Apps.cs               websites as Windows apps
src/Agent.cs              MCP server and the private browser for AI assistants
tests/Run-Tests.ps1       automated tests
extensions/bettertab/     BetterTab new tab page (MIT, Rahul Codes)
Build.ps1                 build + Tor signature check
Check-DnsCache.ps1        privacy check for the Windows DNS cache
```

## Verify the privacy claims

1. **DNS:** in Max Privacy, visit a fresh hostname you control, then run
   `.\Check-DnsCache.ps1 -Hostname test.yourdomain.com`. It should report no entry.
2. **IP:** in Max Privacy, open <https://check.torproject.org/>. It should say you're using Tor.
3. **Kill switch:** block Tor (e.g. disconnect it in Tor's settings), load a new hostname, and confirm with a packet capture that no direct connection or plaintext DNS query leaves the PC.
4. **Forget on close:** in Low Storage, sign in to a test site, close the window, and check that `%LOCALAPPDATA%\arcX\sessions` is empty.

## Updates

**Updates** in arcX opens the download page. arcX never checks for updates in the background.
Tor Browser and Brave update themselves. Rebuild arcX when a new Tor Browser release comes out, so the bundled engine gets security fixes.

## Licenses

arcX launcher: © 2026 arcX. BetterTab: MIT, © 2026 Rahul Codes (see `extensions/bettertab/LICENSE`).
Tor Browser: see the Tor Project's licenses. Brave is installed separately and is not redistributed.
arcX is an independent project, not made or endorsed by the Tor Project or Brave.
