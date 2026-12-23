// itch.io 내장 플레이어처럼 다른 출처의 iframe 안에서 WebGL 빌드를 띄워 입력·커서 잠금·화면·프레임을 확인한다(게시하지 않음).
// 사용: node Tools/WebDeploy/embed_check.mjs <index.html이 있는 폴더> <단계.json> [--out 캡처 폴더] [--profile 브라우저 프로필 폴더] [--size 960x540]
//   같은 --profile 폴더로 다시 실행하면 저장된 설정이 복원되는지 볼 수 있다. 평소 쓰는 브라우저 프로필은 넣지 말 것.
// 단계 = 배열: {"load":120000} 로딩이 끝날 때까지 | {"wait":ms} | {"click":[x,y]} | {"key":"KeyE"} | {"hold":["KeyW",ms]} | {"drag":[x1,y1,x2,y2]}
//   | {"look":[dx,dy]} 커서 잠금 중 시점 | {"shot":"이름.png"} | {"fps":초} | {"state":"메모"} 커서 잠금·포커스 | {"reload":true}
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { spawn } from 'node:child_process';

const args = process.argv.slice(2);
const opt = (name, def) => { const i = args.indexOf('--' + name); return i >= 0 ? args.splice(i, 2)[1] : def; };
const out = path.resolve(opt('out', '.'));
const [W, H] = opt('size', '960x540').split('x').map(Number);
const profile = path.resolve(opt('profile', fs.mkdtempSync(path.join(os.tmpdir(), 'embed-'))));
const chrome = opt('chrome', 'C:/Program Files/Google/Chrome/Application/chrome.exe');
const root = path.resolve(args[0]);
const steps = JSON.parse(fs.readFileSync(args[1], 'utf8'));
if (!fs.existsSync(path.join(root, 'index.html'))) throw new Error('index.html 없음: ' + root);

const types = { '.html': 'text/html; charset=utf-8', '.js': 'application/javascript', '.wasm': 'application/wasm', '.css': 'text/css', '.png': 'image/png', '.ico': 'image/x-icon' };
let sent = 0;
const game = http.createServer((q, r) => {
  const f = path.join(root, decodeURIComponent(q.url.split('?')[0]).replace(/\/$/, '/index.html'));
  if (!f.startsWith(root) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); }
  const enc = f.endsWith('.br') ? 'br' : f.endsWith('.gz') ? 'gzip' : null;
  const head = { 'Content-Type': types[path.extname(enc ? f.slice(0, -3) : f)] ?? 'application/octet-stream' };
  if (enc) head['Content-Encoding'] = enc;
  const body = fs.readFileSync(f); sent += body.length;
  r.writeHead(200, head); r.end(body);
});
await new Promise(r => game.listen(0, '127.0.0.1', r));
const src = `http://127.0.0.1:${game.address().port}/index.html`;
const page = http.createServer((q, r) => { r.writeHead(200, { 'Content-Type': 'text/html' }); r.end(`<body style="margin:0;background:#222"><iframe src="${src}" width="${W}" height="${H}" style="border:0" allowfullscreen allow="autoplay; fullscreen *; gamepad; cross-origin-isolated"></iframe>`); });
await new Promise(r => page.listen(0, 'localhost', r));

fs.rmSync(path.join(profile, 'DevToolsActivePort'), { force: true });
const proc = spawn(chrome, ['--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + profile, '--no-first-run', '--use-angle=d3d11', '--mute-audio', `--window-size=${W + 40},${H + 140}`, 'about:blank'], { stdio: 'ignore' });
try {
  let port;
  for (let i = 0; i < 100 && !port; i++) { await wait(100); try { port = fs.readFileSync(path.join(profile, 'DevToolsActivePort'), 'utf8').split('\n')[0]; } catch { } }
  if (!port) throw new Error('브라우저 시작 실패');
  const tab = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(t => t.type === 'page');
  const ws = new WebSocket(tab.webSocketDebuggerUrl);
  await new Promise(r => ws.addEventListener('open', r));
  let id = 0, frame = null; const pending = new Map(), errors = [];
  ws.addEventListener('message', e => {
    const m = JSON.parse(e.data);
    if (m.id) { const p = pending.get(m.id); pending.delete(m.id); m.error ? p.no(new Error(m.error.message)) : p.ok(m.result); }
    else if (m.method === 'Target.attachedToTarget' && m.params.targetInfo.type === 'iframe') { frame = m.params.sessionId; send('Runtime.enable', {}, frame); }
    else if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.exception?.description ?? m.params.exceptionDetails.text);
    else if (m.method === 'Runtime.consoleAPICalled' && m.params.type === 'error') errors.push(m.params.args.map(a => a.value ?? a.description).join(' '));
  });
  const send = (method, params = {}, sessionId) => new Promise((ok, no) => { pending.set(++id, { ok, no }); ws.send(JSON.stringify({ id, method, params, sessionId })); });
  const js = async code => (await send('Runtime.evaluate', { expression: code, awaitPromise: true, returnByValue: true }, frame)).result.value;
  const mouse = (type, x, y, extra = {}) => send('Input.dispatchMouseEvent', { type, x, y, button: 'none', ...extra });
  const codes = { Escape: 27, Space: 32, Enter: 13 };
  const key = (type, code) => { const k = code.startsWith('Key') ? code.slice(3) : code; return send('Input.dispatchKeyEvent', { type, code, key: k.length === 1 ? k.toLowerCase() : k, windowsVirtualKeyCode: codes[code] ?? k.charCodeAt(0) }); };
  let mx = W / 2, my = H / 2;
  await send('Target.setAutoAttach', { autoAttach: true, waitForDebuggerOnStart: false, flatten: true });
  await send('Page.enable');
  let t0 = Date.now();
  await send('Page.navigate', { url: `http://localhost:${page.address().port}/` });
  for (const s of steps) {
    if (s.load) {
      for (; ;) {
        const done = frame && await js("!!document.querySelector('#unity-canvas') && getComputedStyle(document.querySelector('#unity-loading-bar')).display==='none' && document.querySelector('#unity-canvas').width>300").catch(() => false);
        if (done && Date.now() - t0 > 1500) break;
        if (Date.now() - t0 > s.load) throw new Error('로딩 시간 초과 ' + errors.slice(0, 5).join(' | '));
        await wait(50);
      }
      console.log(`로딩 ${((Date.now() - t0) / 1000).toFixed(1)}초, 받은 양 ${(sent / 1048576).toFixed(1)} MB, ${await js("(()=>{const c=document.querySelector('#unity-canvas');const g=c.getContext('webgl2');const d=g&&g.getExtension('WEBGL_debug_renderer_info');return c.width+'x'+c.height+' '+(d?g.getParameter(d.UNMASKED_RENDERER_WEBGL):'')})()")}`);
    }
    else if (s.wait) await wait(s.wait);
    else if (s.click) { [mx, my] = s.click; await mouse('mouseMoved', mx, my); await mouse('mousePressed', mx, my, { button: 'left', clickCount: 1 }); await wait(60); await mouse('mouseReleased', mx, my, { button: 'left', clickCount: 1 }); }
    else if (s.drag) { const [a, b, c, d] = s.drag; await mouse('mouseMoved', a, b); await mouse('mousePressed', a, b, { button: 'left', clickCount: 1 }); for (let i = 1; i <= 10; i++) { await mouse('mouseMoved', a + (c - a) * i / 10, b + (d - b) * i / 10, { button: 'left', buttons: 1 }); await wait(20); } await mouse('mouseReleased', c, d, { button: 'left', clickCount: 1 }); }
    else if (s.look) { const n = 20; for (let i = 0; i < n; i++) { mx += s.look[0] / n; my += s.look[1] / n; await mouse('mouseMoved', mx, my); await wait(16); } }
    else if (s.key) { await key('keyDown', s.key); await wait(80); await key('keyUp', s.key); }
    else if (s.hold) { await key('keyDown', s.hold[0]); await wait(s.hold[1]); await key('keyUp', s.hold[0]); }
    else if (s.shot) fs.writeFileSync(path.join(out, s.shot), Buffer.from((await send('Page.captureScreenshot', { format: 'png', clip: { x: 0, y: 0, width: W, height: H, scale: 1 } })).data, 'base64'));
    else if (s.fps) console.log('프레임 ' + await js(`new Promise(r=>{const t=[];const f=n=>{t.push(n);if(n-t[0]<${s.fps * 1000})requestAnimationFrame(f);else{const d=t.slice(1).map((v,i)=>v-t[i]).sort((a,b)=>a-b);r((1000*d.length/(n-t[0])).toFixed(1)+' fps, 95% '+d[Math.floor(d.length*.95)].toFixed(1)+'ms, 최대 '+d.at(-1).toFixed(1)+'ms')}};requestAnimationFrame(f)})`));
    else if (s.state) console.log(s.state + ': ' + await js("'커서 잠금 '+!!document.pointerLockElement+', 포커스 '+document.hasFocus()+', 활성 '+(document.activeElement&&document.activeElement.id)"));
    else if (s.reload) { t0 = Date.now(); sent = 0; frame = null; await send('Page.reload'); }
  }
  console.log(errors.length ? '브라우저 오류:\n' + errors.slice(0, 10).join('\n') : '브라우저 오류 없음');
  await send('Browser.close').catch(() => { });
} finally { proc.kill(); game.close(); page.close(); }
function wait(ms) { return new Promise(r => setTimeout(r, ms)); }
process.exit(0);
