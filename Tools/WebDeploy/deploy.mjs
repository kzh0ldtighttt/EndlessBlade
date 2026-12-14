// Web 테스트 배포: builds/<rev>/ 에 빌드 전체 업로드 → HTTP로 파일·압축 헤더 검증 → 통과해야만 test/index.html 을 새 리비전으로 교체.
// 실패하면 test/ 는 그대로(이전 정상 빌드). 이미 있는 리비전 경로는 덮어쓰지 않는다.
// 사용: node Tools/WebDeploy/deploy.mjs [빌드 폴더=Builds/WebTest 의 최신] [--root Builds/WebHost] [--base-url http://localhost:8080]
// shortcut: 업로드 = 파일 시스템 복사(로컬·마운트된 서버 문서 루트). S3/R2 같은 오브젝트 저장소를 쓰게 되면 put() 만 그 SDK로 바꾼다.
import fs from 'node:fs';
import path from 'node:path';
import http from 'node:http';
import https from 'node:https';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const args = process.argv.slice(2);
const startServer = args.includes('--start-server');
if (startServer) args.splice(args.indexOf('--start-server'), 1);
const opt = (name, def) => { const i = args.indexOf('--' + name); return i >= 0 ? args.splice(i, 2)[1] : def; };
const root = path.resolve(opt('root', 'Builds/WebHost'));
const baseUrl = opt('base-url', 'http://localhost:8080').replace(/\/$/, '');
const failAfter = Number(opt('fail-after', 'Infinity')); // 검증용: N개 올린 뒤 업로드 중단을 재현
const buildDir = path.resolve(args[0] ?? newestBuild('Builds/WebTest'));

const rev = fs.readFileSync(path.join(buildDir, 'build-id.txt'), 'utf8').trim();
if (!/^[\w.-]+$/.test(rev)) fail(`잘못된 빌드 ID: ${rev}`);
const revDir = path.join(root, 'builds', rev);
if (fs.existsSync(revDir)) fail(`이미 배포된 리비전이라 덮어쓰지 않음: builds/${rev}/`);

// 1) 올릴 내용 준비(index.html 에만 빌드 ID 표시를 넣음)
const staged = new Map(listFiles(buildDir).filter(f => f !== 'build-id.txt').map(f => [f, fs.readFileSync(path.join(buildDir, f))]));
if (!staged.has('index.html')) fail('index.html 없음');
const index = withBuildId(staged.get('index.html').toString('utf8'), rev);
staged.set('index.html', Buffer.from(index));
for (const ref of buildRefs(index)) if (!staged.has('Build/' + ref)) fail(`index.html 이 참조하는 Build/${ref} 가 빌드에 없음`);

if (startServer) {
  const { hostname, port } = new URL(baseUrl);
  if (hostname !== '127.0.0.1' || !port) fail('로컬 서버 주소를 확인하세요.');
  try { await get(baseUrl + '/test/'); }
  catch (e) {
    if (e.code !== 'ECONNREFUSED') throw e;
    const server = spawn(process.execPath, [fileURLToPath(new URL('./serve.mjs', import.meta.url)), root, port],
      { detached: true, windowsHide: true, stdio: 'ignore' });
    server.unref();
    for (let i = 0; i < 30; i++) {
      await new Promise(resolve => setTimeout(resolve, 100));
      try { await get(baseUrl + '/test/'); break; }
      catch { if (i === 29) fail('테스트 서버 시작 실패'); }
    }
  }
}

try {
  // 2) 업로드
  let n = 0;
  for (const [rel, buf] of staged) {
    if (n++ >= failAfter) throw new Error(`업로드 중단(--fail-after ${failAfter})`);
    put(path.join(revDir, rel), buf);
  }
  // 3) 실제 응답으로 검증
  for (const [rel, buf] of staged) {
    const r = await get(`${baseUrl}/builds/${rev}/${rel}`);
    const errs = [];
    if (r.status !== 200) errs.push(`HTTP ${r.status}`);
    else if (!r.body.equals(buf)) errs.push(`내용 불일치(${r.body.length}/${buf.length} bytes)`);
    const enc = rel.endsWith('.br') ? 'br' : rel.endsWith('.gz') ? 'gzip' : undefined;
    if (r.headers['content-encoding'] !== enc) errs.push(`Content-Encoding=${r.headers['content-encoding']} (기대 ${enc})`);
    if (/\.wasm(\.br|\.gz)?$/.test(rel) && !String(r.headers['content-type']).startsWith('application/wasm'))
      errs.push(`Content-Type=${r.headers['content-type']} (기대 application/wasm)`);
    if (errs.length) throw new Error(`검증 실패 builds/${rev}/${rel}: ${errs.join(', ')}`);
  }
} catch (e) {
  fs.rmSync(revDir, { recursive: true, force: true }); // 공개된 적 없는 반쪽 리비전만 지움(같은 빌드 재시도 가능)
  fail(`${e.message}\n→ test/ 는 바꾸지 않음(이전 빌드 유지)`);
}

// 4) 전환: 임시 파일에 쓰고 이름 바꾸기(원자적). <base> 로 리비전 파일을 가리켜 주소는 /test/ 그대로
const testHtml = index.replace(/<head[^>]*>/i, m => `${m}\n<base href="../builds/${rev}/">`);
const testDir = path.join(root, 'test');
fs.mkdirSync(testDir, { recursive: true });
const tmp = path.join(testDir, `.index.${rev}.tmp`);
fs.writeFileSync(tmp, testHtml);
fs.renameSync(tmp, path.join(testDir, 'index.html'));

const t = await get(`${baseUrl}/test/`);
if (t.status !== 200 || !t.body.toString().includes(rev)) fail(`전환 후 /test/ 확인 실패(HTTP ${t.status})`);
if (!/no-cache|max-age=0/.test(t.headers['cache-control'] ?? '')) console.warn(`경고: /test/ Cache-Control=${t.headers['cache-control']} — 새로고침 시 옛 빌드가 열릴 수 있음`);
console.log(`배포 완료: ${rev} (${staged.size}개 파일) → ${baseUrl}/test/`);

function withBuildId(html, id) {
  const tag = `<meta name="eb-build-id" content="${id}">`;
  const label = `<div id="eb-build-id" style="position:fixed;right:4px;bottom:2px;z-index:9;font:10px monospace;color:#fff;background:rgba(0,0,0,.5);padding:1px 4px;pointer-events:none">build ${id}</div>`;
  return html.replace(/<\/head>/i, `${tag}\n</head>`).replace(/<\/body>/i, `${label}\n</body>`);
}
function buildRefs(html) { // Unity 기본 템플릿: buildUrl + "/xxx.loader.js" 등
  return [...html.matchAll(/["']\/([\w.-]+\.(?:loader\.js|framework\.js|wasm|data)(?:\.br|\.gz)?)["']/g)].map(m => m[1]);
}
function put(dst, buf) {
  fs.mkdirSync(path.dirname(dst), { recursive: true });
  fs.writeFileSync(dst, buf, { flag: 'wx' }); // 이미 있으면 실패 = 덮어쓰기 금지
}
function get(url) { // 압축을 풀지 않은 원본 응답(헤더·바이트 그대로 비교)
  return new Promise((resolve, reject) => (url.startsWith('https') ? https : http)
    .get(url, { headers: { 'Accept-Encoding': 'br, gzip' } }, res => {
      const chunks = [];
      res.on('data', c => chunks.push(c)).on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
    }).on('error', reject));
}
function listFiles(dir, base = dir) {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap(d => d.isDirectory()
    ? listFiles(path.join(dir, d.name), base)
    : [path.relative(base, path.join(dir, d.name)).split(path.sep).join('/')]);
}
function newestBuild(dir) {
  const done = fs.readdirSync(dir).filter(d => fs.existsSync(path.join(dir, d, 'build-id.txt'))).sort();
  if (!done.length) fail(`${dir} 에 완료된 빌드 없음`);
  return path.join(dir, done.at(-1));
}
function fail(msg) { console.error('배포 실패: ' + msg); process.exit(1); }
