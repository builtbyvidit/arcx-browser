using System; using System.IO; using Microsoft.Win32;
class T { static int bad; static void Eq(string n, object got, object want) { bool ok = Equals(got, want); if (!ok) bad++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : "  got " + got + " want " + want)); }
 static void Main() {
  Eq("strip utm and fbclid", Links.Clean("https://a.com/p?utm_source=x&id=5&fbclid=z&q=a%20b#top"), "https://a.com/p?id=5&q=a%20b#top");
  Eq("only trackers", Links.Clean("https://a.com/?gclid=1"), "https://a.com/");
  Eq("nothing to clean", Links.Clean("https://a.com/?b=&c&d=%2F"), "https://a.com/?b=&c&d=%2F");
  Eq("question mark in fragment", Links.Clean("https://a.com/#/x?utm_source=1"), "https://a.com/#/x?utm_source=1");
  Eq("google redirect", Links.Clean("https://www.google.com/url?sa=t&url=https%3A%2F%2Fb.org%2Fx%3Futm_medium%3Dq%26k%3D1&ved=2"), "https://b.org/x?k=1");
  Eq("facebook redirect", Links.Clean("https://l.facebook.com/l.php?u=https%3A%2F%2Fb.org%2F&h=AT0"), "https://b.org/");
  Eq("redirect to script ignored", Links.Clean("https://www.google.com/url?q=javascript:alert(1)"), "https://www.google.com/url?q=javascript:alert(1)");
  Eq("google search untouched", Links.Clean("https://www.google.com/search?q=utm_source"), "https://www.google.com/search?q=utm_source");
  string f = Path.Combine(Path.GetDirectoryName(Arcx.SettingsFile), "sites.ini"); if (File.Exists(f)) { Console.WriteLine("sites.ini exists, rules not tested"); return; }
  Eq("no rule", Links.ModeFor("https://bank.com/"), null); Eq("onion", Links.ModeFor("http://abc.onion/x"), Mode.MaxPrivacy);
  Links.SetRule("bank.com", Mode.LowStorage); Links.SetRule("dev.bank.com", Mode.Power);
  Eq("rule", Links.ModeFor("https://www.bank.com/a"), Mode.LowStorage); Eq("subdomain", Links.ModeFor("https://my.bank.com/"), Mode.LowStorage); Eq("longest wins", Links.ModeFor("https://dev.bank.com/"), Mode.Power); Eq("lookalike", Links.ModeFor("https://notbank.com/"), null);
  Links.ClearRules(); Eq("cleared", Links.ModeFor("https://bank.com/"), null);
  Eq("not registered at first", Links.Registered, false); Eq("register", Links.Register(), true); Eq("registered", Links.Registered, true);
  using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Clients\StartMenuInternet\arcX\Capabilities\URLAssociations")) Eq("https handler", k.GetValue("https"), "arcXURL");
  Links.Unregister(); Eq("unregistered", Links.Registered, false); using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Clients\StartMenuInternet\arcX")) Eq("keys removed", k, null);
  Console.WriteLine("FAILURES " + bad); Environment.ExitCode = bad > 0 ? 1 : 0; } }
