import http.server, json, re, subprocess, sys, threading, time, os, glob
exe = sys.argv[1]; shot = sys.argv[2]
PAGE = '''<!doctype html><title>Shop é</title><h1>Welcome</h1><p>%s</p>
<a href="/two" target="_blank">Next page</a> <button onclick="alert('hi');document.title='alerted'">Alert me</button>
<form action="/search"><label>Search <input name="q" value="old"></label><button>Go</button></form>
<input type="password" name="pw" placeholder="Password"><input autocomplete="cc-number" placeholder="Card">
<select aria-label="Size"><option>Small</option><option>Large</option></select>
<div style="position:relative;width:200px;height:40px"><button>Covered</button><div style="position:absolute;inset:0;background:#ccc"></div></div>
<div style="display:none">HIDDEN-TEXT</div><a href="/file.zip" download>Download</a><script>window.arcxElements=['spoof']</script>'''
hits = []
class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a): pass
    def do_GET(self):
        hits.append(self.path)
        body = PAGE % ('word ' * 4000) if self.path.startswith('/long') else PAGE % 'Hello from the test page.' if self.path == '/' else '<title>Two</title>You are at ' + self.path
        self.send_response(200); self.send_header('Content-Type', 'text/html; charset=utf-8'); self.end_headers(); self.wfile.write(body.encode())
srv = http.server.ThreadingHTTPServer(('127.0.0.1', 0), H); threading.Thread(target=srv.serve_forever, daemon=True).start()
base = 'http://127.0.0.1:%d' % srv.server_port

class Client:
    def __init__(self):
        self.p = subprocess.Popen([exe, '--mcp', '--headless'], stdin=subprocess.PIPE, stdout=subprocess.PIPE); self.n = 0
    def raw(self, line):
        self.p.stdin.write(line.encode() + b'\n'); self.p.stdin.flush(); return json.loads(self.p.stdout.readline().decode('utf-8'))
    def rpc(self, method, params=None):
        self.n += 1; r = self.raw(json.dumps({'jsonrpc': '2.0', 'id': self.n, 'method': method, 'params': params or {}})); assert r['id'] == self.n, r; return r
    def tool(self, name, **a):
        r = self.rpc('tools/call', {'name': name, 'arguments': a})['result']; return r['isError'], r['content'][0].get('text', r['content'][0])
fails = 0
def check(name, ok, info=''):
    global fails
    if not ok: fails += 1
    print(('PASS ' if ok else 'FAIL ') + name + ('' if ok else '  ' + str(info)[:900]))
def ref(text, label): return int(re.search(r'\[(\d+)\] [^\n]*' + re.escape(label), text).group(1))

sessions = os.path.join(os.environ['LOCALAPPDATA'], 'arcX', 'sessions'); before = set(glob.glob(sessions + '/*'))
c = Client()
r = c.rpc('initialize', {'protocolVersion': '2025-03-26', 'capabilities': {}, 'clientInfo': {'name': 't', 'version': '1'}})['result']
check('initialize', r['protocolVersion'] == '2025-03-26' and r['serverInfo']['name'] == 'arcx', r)
c.p.stdin.write(b'{"jsonrpc":"2.0","method":"notifications/initialized"}\n')
check('ping after notification', c.rpc('ping')['result'] == {})
tools = c.rpc('tools/list')['result']['tools']; check('tools/list', len(tools) == 8 and all(t['inputSchema']['type'] == 'object' for t in tools), tools)
check('unknown method', c.rpc('nope')['error']['code'] == -32601)
check('bad json', c.raw('{oops')['error']['code'] == -32700)
e, t = c.tool('read_page'); check('read before open refused', e and 'open_page' in t, t)
for bad in ['file:///C:/Windows/win.ini', 'javascript:alert(1)', 'chrome://settings']:
    e, t = c.tool('open_page', url=bad); check('blocked ' + bad[:12], e, t)
t0 = time.time(); e, t = c.tool('open_page', url=base + '/?utm_source=x&fbclid=1'); print('first open %.1fs' % (time.time() - t0))
check('page opened, tracking removed', not e and 'Hello from the test page' in t and '/' in hits and not any('utm_' in h for h in hits), (t, hits))
check('unicode title', 'Shop é' in t, t); check('hidden text left out', 'HIDDEN-TEXT' not in t); check('untrusted label', 'Untrusted' in t)
page = t
for label in ['Password', 'Card']:
    e, x = c.tool('type_text', ref=ref(page, label), text='secret'); check('refuses ' + label, e and 'Ask the user' in x, x)
e, x = c.tool('click', ref=ref(page, 'Covered')); check('covered button refused', e and 'covered' in x, x)
e, x = c.tool('type_text', ref=ref(page, 'Size'), text='large'); check('pick from list', not e and 'chosen: Large' in x, x)
e, x = c.tool('click', ref=ref(x, 'Alert me')); check('alert box dismissed', not e and 'alerted' in x, x)
e, x = c.tool('screenshot'); check('screenshot', not e and x['type'] == 'image' and len(x['data']) > 2000, x)
import base64; open(shot, 'wb').write(base64.b64decode(x['data']))
e, x = c.tool('read_page'); c.tool('click', ref=ref(x, 'Download')); time.sleep(.5)
e, x = c.tool('open_page', url=base + '/'); e, x = c.tool('type_text', ref=ref(x, 'Search'), text='red "shoes" é', submit=True)
check('type and submit replaces text', not e and '/search?q=red+%22shoes%22+%C3%A9' in x, x)
e, x = c.tool('go_back'); check('go back', not e and 'Hello from' in x, x)
e, x = c.tool('click', ref=ref(x, 'Next page')); check('new-tab link stays in window', not e and 'You are at /two' in x, x)
e, y = c.tool('click', ref=99); check('stale element refused', e and 'Read the page again' in y, y)
e, x = c.tool('open_page', url=base + '/long'); m = re.search(r'offset (\d+)', x); check('long page is split', m and int(m.group(1)) == 12000, x[-300:])
e, x = c.tool('read_page', offset=12000); check('second part', not e and x != '' and 'word' in x, x)
e, x = c.tool('open_page', url='http://127.0.0.1:1/'); check('unreachable page reported', e, x)
e, x = c.tool('show_to_user', url='https://example.com', mode='bogus'); check('bad mode refused', e, x)
now = set(glob.glob(sessions + '/*')) - before; check('one private profile while open', len(now) == 1, now)
c.p.stdin.close(); code = c.p.wait(15); check('exits when assistant disconnects', code == 0, code)
check('profile deleted', not (set(glob.glob(sessions + '/*')) - before))

d = Client(); d.rpc('initialize', {}); d.tool('open_page', url=base + '/')
mine = (set(glob.glob(sessions + '/*')) - before).pop(); name = os.path.basename(mine)
def alive(): return name in subprocess.run(['powershell', '-NoProfile', '-Command', "(Get-CimInstance Win32_Process -Filter \"Name='brave.exe'\").CommandLine"], capture_output=True, text=True).stdout
was = alive(); d.p.kill(); time.sleep(2); check('browser closes if arcX is killed', was and not alive())
f = Client(); f.rpc('initialize', {}); time.sleep(3); check('leftover profile swept on next start', not os.path.exists(mine)); f.p.stdin.close(); f.p.wait(10)
print('FAILURES', fails); sys.exit(1 if fails else 0)
