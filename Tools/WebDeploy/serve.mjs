// 로컬 테스트 호스트. 실제 HTTPS 호스팅에 필요한 헤더 규칙을 그대로 흉내 낸다:
//  *.br/*.gz → Content-Encoding(br/gzip) + 원래 확장자의 Content-Type(.wasm = application/wasm)
//  /test/*   → Cache-Control: no-cache (새로고침마다 최신 리비전 확인)
//  /builds/* → Cache-Control: public, max-age=31536000, immutable (리비전 파일은 바뀌지 않음)
// 사용: node Tools/WebDeploy/serve.mjs [호스트 루트=Builds/WebHost] [포트=8080]
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';

const root = path.resolve(process.argv[2] ?? 'Builds/WebHost');
const port = Number(process.argv[3] ?? 8080);
const types = {
  '.html': 'text/html; charset=utf-8', '.js': 'application/javascript', '.wasm': 'application/wasm',
  '.css': 'text/css', '.png': 'image/png', '.ico': 'image/x-icon', '.json': 'application/json', '.txt': 'text/plain',
};

http.createServer((req, res) => {
  let url;
  try { url = decodeURIComponent(new URL(req.url, 'http://host').pathname); }
  catch { res.writeHead(400); return res.end(); }
  if (url.includes('\\') || url.includes('..') || url.includes('\0') || url.includes(':') ||
      !(/^\/test\/?$/.test(url) || url === '/test/index.html' || /^\/builds\/[\w.-]+\//.test(url))) {
    res.writeHead(404); return res.end();
  }
  if (url === '/test') { res.writeHead(301, { Location: '/test/' }); return res.end(); }
  if (process.argv.includes('--latest') && url.startsWith('/builds/')) {
    const rev = url.split('/')[2];
    if (!fs.readFileSync(path.join(root, 'test/index.html'), 'utf8').includes(`<base href="../builds/${rev}/">`)) {
      res.writeHead(404); return res.end();
    }
  }
  let file = path.join(root, url);
  if (file !== root && !file.startsWith(root + path.sep)) { res.writeHead(403); return res.end(); }
  if (url.endsWith('/')) file = path.join(file, 'index.html');
  fs.readFile(file, (err, buf) => {
    if (err) { res.writeHead(404); return res.end(); }
    const enc = file.endsWith('.br') ? 'br' : file.endsWith('.gz') ? 'gzip' : null;
    const headers = {
      'Content-Type': types[path.extname(enc ? file.slice(0, -3) : file)] ?? 'application/octet-stream',
      'Cache-Control': url.startsWith('/test/') ? 'no-cache' : 'public, max-age=31536000, immutable',
    };
    if (enc) headers['Content-Encoding'] = enc;
    res.writeHead(200, headers);
    res.end(buf);
  });
}).listen(port, '127.0.0.1', () => console.log(`serving ${root} at http://127.0.0.1:${port}/test/`));
