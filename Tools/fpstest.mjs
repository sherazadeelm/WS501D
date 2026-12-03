// Test de fluidité du build WebGL en rendu logiciel (sans carte graphique).
//
//   node Tools/fpstest.mjs [dossier du build] [cas,...] [secondes]
//   ex. : node Tools/fpstest.mjs Builds/WebGL_Release normal,calques,halo,vhs,vignette,tout 20
//
// Chaque cas relance Chrome en WebGL logiciel (SwiftShader), ouvre index.html?coupe=<cas>
// (voir PerfDebug.cs ; « normal » ne coupe rien) avec dieu=1 pour que la partie ne s'arrête pas, démarre la partie avec Entrée,
// mesure les images/s au repos puis en jouant (flèche droite tenue + Espace sur le temps),
// et enregistre une capture d'écran par cas dans Builds/fpstest/.
// Chrome est lancé en fenêtre visible : en mode sans fenêtre, SwiftShader n'affiche plus d'images.
// Ce n'est qu'une approximation de la borne (Firefox ESR, autre processeur) : comparer les cas entre eux.
import { spawn } from 'node:child_process';
import { createServer } from 'node:http';
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { extname, join, normalize, resolve } from 'node:path';
import { tmpdir } from 'node:os';

const buildDir = resolve(process.argv[2] || 'Builds/WebGL_Release');
const cases = (process.argv[3] || 'normal').split(',');
const seconds = Number(process.argv[4] || 20);
const outDir = resolve(buildDir, '..', 'fpstest');
mkdirSync(outDir, { recursive: true });
const CHROME = process.env.CHROME || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';
const sleep = ms => new Promise(r => setTimeout(r, ms));

// petit serveur statique (les .unityweb sont décompressés par le loader de Unity)
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.wasm': 'application/wasm' };
const server = createServer((req, res) => {
  const path = normalize(decodeURIComponent(req.url.split('?')[0])).replace(/^(\.\.[/\\])+/, '');
  try {
    const body = readFileSync(join(buildDir, path === '/' ? 'index.html' : path));
    res.writeHead(200, { 'Content-Type': types[extname(path)] || 'application/octet-stream' }); res.end(body);
  } catch { res.writeHead(404); res.end(); }
}).listen(8765, '127.0.0.1');

async function run(cut) {
  const prof = mkdtempSync(join(tmpdir(), 'fpstest-'));
  const chrome = spawn(CHROME, ['--window-position=0,0', '--window-size=1920,1080', '--remote-debugging-port=9333', '--user-data-dir=' + prof,
    '--disable-gpu', '--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader',
    '--autoplay-policy=no-user-gesture-required', '--disable-background-timer-throttling', '--disable-renderer-backgrounding',
    '--disable-backgrounding-occluded-windows', '--no-first-run', '--no-default-browser-check', 'about:blank'], { stdio: 'ignore' });
  let ws;
  for (let i = 0; i < 50 && !ws; i++) {
    await sleep(300);
    try { const p = (await (await fetch('http://127.0.0.1:9333/json')).json()).find(t => t.type === 'page'); if (p) ws = new WebSocket(p.webSocketDebuggerUrl); } catch {}
  }
  await new Promise(r => ws.onopen = r);
  let id = 0; const pend = new Map(); const errors = [];
  ws.onmessage = e => {
    const m = JSON.parse(e.data);
    if (m.id && pend.has(m.id)) { pend.get(m.id)(m); pend.delete(m.id); }
    if (m.method === 'Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.text);
  };
  const cmd = (method, params = {}) => new Promise(r => { const i = ++id; pend.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
  const ev = async x => (await cmd('Runtime.evaluate', { expression: x, returnByValue: true, awaitPromise: true })).result?.result?.value;
  const key = (type, k, code, vk) => cmd('Input.dispatchKeyEvent', { type, key: k, code, windowsVirtualKeyCode: vk, nativeVirtualKeyCode: vk });

  await cmd('Runtime.enable'); await cmd('Page.enable');
  await cmd('Emulation.setDeviceMetricsOverride', { width: 1920, height: 1080, deviceScaleFactor: 1, mobile: false });
  // une image affichée = un appel de requestAnimationFrame (Unity WebGL dessine une image par appel)
  await cmd('Page.addScriptToEvaluateOnNewDocument', { source: 'window.__f=[];(function l(t){window.__f.push(t);requestAnimationFrame(l)})(performance.now());' });
  const t0 = Date.now();
  await cmd('Page.navigate', { url: `http://127.0.0.1:8765/index.html?dieu=1&coupe=${cut === 'normal' ? '' : cut}` });
  while (Date.now() - t0 < 120000) { await sleep(500); if (await ev(`getComputedStyle(document.querySelector('#chargement')).display==='none'`)) break; }
  const loadS = +((Date.now() - t0) / 1000).toFixed(1);

  async function measure(sec) {
    const a = await ev('window.__f.length'); await sleep(sec * 1000);
    return ev(`(()=>{const f=window.__f.slice(${a});if(f.length<2)return null;const d=[];for(let i=1;i<f.length;i++)d.push(f[i]-f[i-1]);d.sort((x,y)=>x-y);
      return{fps:+((f.length-1)/(f[f.length-1]-f[0])*1000).toFixed(1),median_ms:+d[d.length>>1].toFixed(0),p95_ms:+d[Math.floor(d.length*.95)].toFixed(0),max_ms:+d[d.length-1].toFixed(0)}})()`);
  }
  await sleep(2000);
  await key('keyDown', 'Enter', 'Enter', 13); await key('keyUp', 'Enter', 'Enter', 13);
  await sleep(3000);
  const repos = await measure(seconds / 2);
  let playing = true;
  const player = (async () => {
    await key('keyDown', 'ArrowRight', 'ArrowRight', 39);
    while (playing) { await key('keyDown', ' ', 'Space', 32); await sleep(60); await key('keyUp', ' ', 'Space', 32); await sleep(480); }
    await key('keyUp', 'ArrowRight', 'ArrowRight', 39);
  })();
  const jeu = await measure(seconds);
  playing = false; await player;
  const shot = await cmd('Page.captureScreenshot', { format: 'png' });
  writeFileSync(join(outDir, `capture-${cut}.png`), Buffer.from(shot.result.data, 'base64'));
  ws.close(); chrome.kill(); await sleep(1500);
  rmSync(prof, { recursive: true, force: true });
  return { cas: cut, chargement_s: loadS, repos, jeu, erreurs: errors.length };
}

const results = [];
for (const c of cases) { const r = await run(c); results.push(r); console.log(JSON.stringify(r)); }
writeFileSync(join(outDir, 'resultats.json'), JSON.stringify(results, null, 1));
server.close();
