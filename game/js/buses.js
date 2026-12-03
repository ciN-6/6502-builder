// Bus panel: live address/data/control levels and a logic-analyzer timing diagram.
'use strict';

const Buses = (function () {
  // ----------------------------------------------------------- bus panel
  let busSig = '';
  function updateBuses(info) {
    const sig = JSON.stringify(info);
    if (sig === busSig) return;
    busSig = sig;
    const bits = arr => arr.map((b, i) =>
      `${i && i % 4 === 0 ? '<i></i>' : ''}<span class="bit ${b === 1 ? 'on' : b === 0 ? '' : 'z'}"></span>`).join('');
    document.getElementById('abits').innerHTML = bits(info.a);
    document.getElementById('dbits').innerHTML = bits(info.d);
    document.getElementById('ahex').textContent = info.aHex;
    document.getElementById('dhex').textContent = info.dHex;
    const dir = document.getElementById('ddir');
    dir.textContent = info.dir === 'w' ? 'CPU → bus (write)' : info.dir === 'r' ? 'bus → CPU (read)' : '';
    dir.className = 'bus-dir ' + (info.dir || '');
    document.getElementById('ctrl').innerHTML = info.ctrl.map(([n, l]) =>
      `<span class="sig ${l === 1 ? 'hi' : l === 0 ? 'lo' : 'z'}" title="${n}: ${l === 1 ? 'high' : l === 0 ? 'low' : 'floating'}">${n}</span>`).join('');
  }

  // ------------------------------------------------------ timing diagram
  const ROWS = [['PHI2', 'clk'], ['RESB', 'res'], ['R/W', 'rw'], ['SYNC', 'sync'], ['VPB', 'vpb'], ['ADDR', 'a'], ['DATA', 'd']];
  function drawWave(cv, hist, N) {
    const dpr = window.devicePixelRatio || 1;
    const Wd = cv.clientWidth, Hd = cv.clientHeight;
    if (!Wd || !Hd) return;
    if (cv.width !== Math.round(Wd * dpr) || cv.height !== Math.round(Hd * dpr)) {
      cv.width = Math.round(Wd * dpr); cv.height = Math.round(Hd * dpr);
    }
    const g = cv.getContext('2d');
    g.setTransform(dpr, 0, 0, dpr, 0, 0);
    g.clearRect(0, 0, Wd, Hd);
    const LBL = 44, cw = (Wd - LBL - 6) / N, rh = Hd / ROWS.length;
    const off = N - hist.length;
    const xOf = i => LBL + (off + i) * cw;

    g.font = '10px ui-monospace, Consolas, monospace';
    g.textBaseline = 'middle';
    for (let k = 0; k <= N; k++) {
      g.fillStyle = k === N - 1 ? '#f0b54a14' : 'transparent';
      if (k === N - 1 && hist.length) g.fillRect(LBL + k * cw, 0, cw, Hd);
      g.strokeStyle = '#1f2a33'; g.lineWidth = 1;
      g.beginPath(); g.moveTo(LBL + k * cw + 0.5, 0); g.lineTo(LBL + k * cw + 0.5, Hd); g.stroke();
    }

    ROWS.forEach(([label, key], r) => {
      const y0 = r * rh + 4, y1 = (r + 1) * rh - 4, ym = (y0 + y1) / 2;
      g.fillStyle = '#8796a3'; g.textAlign = 'left'; g.fillText(label, 4, ym);
      if (!hist.length) return;

      if (key === 'a' || key === 'd') {
        let i = 0;
        while (i < hist.length) {
          const v = hist[i][key];
          let j = i + 1;
          while (j < hist.length && hist[j][key] === v) j++;
          const xa = xOf(i) + 1, xb = xOf(j) - 1, b = Math.min(3, (xb - xa) / 2);
          g.beginPath();
          if (v === null) {
            g.strokeStyle = '#55606a'; g.setLineDash([3, 3]);
            g.moveTo(xa, ym); g.lineTo(xb, ym); g.stroke(); g.setLineDash([]);
          } else {
            g.moveTo(xa, ym); g.lineTo(xa + b, y0); g.lineTo(xb - b, y0); g.lineTo(xb, ym); g.lineTo(xb - b, y1); g.lineTo(xa + b, y1); g.closePath();
            g.fillStyle = key === 'a' ? '#6fb3f01f' : '#9c72e024'; g.fill();
            g.strokeStyle = key === 'a' ? '#6fb3f0' : '#b394ef'; g.lineWidth = 1.2; g.stroke();
            const txt = v.toString(16).padStart(key === 'a' ? 4 : 2, '0');
            if (g.measureText(txt).width < xb - xa - 4) {
              g.fillStyle = '#dce5ec'; g.textAlign = 'center'; g.fillText(txt, (xa + xb) / 2, ym + 0.5);
            }
          }
          i = j;
        }
        return;
      }

      g.strokeStyle = key === 'clk' ? '#e6c84f' : '#5fd4a0'; g.lineWidth = 1.5;
      g.beginPath();
      let prevY = null;
      const level = h => {
        switch (key) {
          case 'res': return h.res;
          case 'rw': return h.rw === 'w' ? 0 : h.rw === 'r' ? 1 : null;
          case 'sync': return h.sync ? 1 : 0;
          case 'vpb': return h.vec ? 0 : 1;
        }
      };
      hist.forEach((h, i) => {
        const xa = xOf(i), xb = xOf(i + 1);
        const pts = key === 'clk' ? [[xa, 1], [xa + cw / 2, 0]] : [[xa, level(h)]];
        pts.forEach(([x, l], k) => {
          const y = l === 1 ? y0 : l === 0 ? y1 : ym;
          if (prevY === null) g.moveTo(x, y); else { g.lineTo(x, prevY); g.lineTo(x, y); }
          prevY = y;
        });
        if (i === hist.length - 1) g.lineTo(xb, prevY);
      });
      g.stroke();
    });
  }

  return { updateBuses, drawWave };
})();
