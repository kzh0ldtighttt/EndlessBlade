// 배포 흐름 자체 검사(Unity 불필요, 가짜 빌드 사용): node Tools/WebDeploy/selftest.mjs
// A 배포 → B 배포 시 /test/ 가 B로 바뀜, C 업로드 중 실패 시 B 유지, 이미 배포된 리비전 재배포 거부.
import { spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import assert from 'node:assert/strict';
import zlib from 'node:zlib';

const here = path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1'));
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'eb-deploy-'));
const host = path.join(work, 'host');
const port = 18000 + Math.floor(Math.random() * 1000);
const base = `http://127.0.0.1:${port}`;

function fakeBuild(id) {
  const dir = path.join(work, id);
  fs.mkdirSync(path.join(dir, 'Build'), { recursive: true });
  fs.writeFileSync(path.join(dir, 'index.html'), `<html><head></head><body><script>var b="Build";[b+"/${id}.loader.js",b+"/${id}.wasm.br"]</script></body></html>`);
  fs.writeFileSync(path.join(dir, 'Build', `${id}.loader.js`), '// loader');
  fs.writeFileSync(path.join(dir, 'Build', `${id}.wasm.br`), zlib.brotliCompressSync(Buffer.from(id)));
  fs.writeFileSync(path.join(dir, 'build-id.txt'), id);
  return dir;
}
const deploy = (dir, ...extra) => spawnSync(process.execPath, [path.join(here, 'deploy.mjs'), dir, '--root', host, '--base-url', base, ...extra], { encoding: 'utf8' });
const testPage = async () => { const r = await fetch(base + '/test/'); return { cache: r.headers.get('cache-control'), html: await r.text() }; };

const server = spawn(process.execPath, [path.join(here, 'serve.mjs'), host, String(port)]);
await new Promise(r => server.stdout.once('data', r));
try {
  assert.equal(deploy(fakeBuild('revA')).status, 0, 'A 배포');
  assert.match((await testPage()).html, /build revA/);

  const b = fakeBuild('revB');
  assert.equal(deploy(b, '--start-server').status, 0, '실행 중인 서버에 B 자동 배포');
  const p = await testPage();
  assert.match(p.html, /build revB/);
  assert.match(p.html, /<base href="..\/builds\/revB\/">/);
  assert.equal(p.cache, 'no-cache');
  const wasm = await fetch(base + '/builds/revB/Build/revB.wasm.br'); // fetch 가 br 을 풀어 줌 = 헤더 정상
  assert.equal(wasm.headers.get('content-encoding'), 'br');
  assert.equal(await wasm.text(), 'revB');

  const c = deploy(fakeBuild('revC'), '--fail-after', '1');
  assert.notEqual(c.status, 0, 'C 는 실패해야 함');
  assert.match((await testPage()).html, /build revB/, '실패 후에도 B 유지');
  assert.ok(!fs.existsSync(path.join(host, 'builds', 'revC')), '반쪽 리비전 정리');

  const again = deploy(b);
  assert.notEqual(again.status, 0, '같은 리비전 재배포 거부');
  assert.match(again.stderr, /덮어쓰지 않음/);
  console.log('selftest OK');
} finally {
  server.kill();
  fs.rmSync(work, { recursive: true, force: true });
}
