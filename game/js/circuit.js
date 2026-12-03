// Visible circuitry: wires, rails and components drawn around the chip,
// plus the live bus panel and a logic-analyzer style timing diagram.
'use strict';

const Circuit = (function () {
  const ROW = 22, PAD = 8, W = 120, H = PAD * 2 + ROW * 20;
  const RAIL_V = 8, RAIL_G = 20;
  const netEls = {};      // pin -> elements whose colour follows the pin level
  const lastLv = {};
  let svgs = [];

  const rowY = i => PAD + ROW * i + ROW / 2;

  function resistor(X, xa, xb, y, cls, pin) {
    const n = 6, lead = 4, dir = Math.sign(xb - xa), len = Math.abs(xb - xa) - 2 * lead, step = len / n;
    let d = `M${X(xa)},${y} L${X(xa + dir * lead)},${y}`;
    for (let k = 0; k < n; k++) d += ` L${X(xa + dir * (lead + step * (k + 0.5)))},${y + (k % 2 ? 4 : -4)}`;
    d += ` L${X(xb - dir * lead)},${y} L${X(xb)},${y}`;
    return `<path class="w ${cls}" ${pin ? `data-pin="${pin}"` : ''} d="${d}"/>`;
  }
  const seg = (X, x1, y1, x2, y2, cls, pin) =>
    `<path class="w ${cls}" ${pin ? `data-pin="${pin}"` : ''} d="M${X(x1)},${y1} L${X(x2)},${y2}"/>`;
  const dot = (X, x, y, cls) => `<circle class="j ${cls}" cx="${X(x)}" cy="${y}" r="2.2"/>`;

  function component(c, pin, y, X) {
    switch (c) {
      case 'vcc': return seg(X, W, y, RAIL_V, y, 'pn', pin) + dot(X, RAIL_V, y, 'rv');
      case 'gnd': return seg(X, W, y, RAIL_G, y, 'pn', pin) + dot(X, RAIL_G, y, 'rg');
      case 'pu': return seg(X, W, y, 86, y, 'pn', pin) + resistor(X, 86, 50, y, 'res') + seg(X, 50, y, RAIL_V, y, 'rv') + dot(X, RAIL_V, y, 'rv') +
        `<title>${pin}: 1 kΩ pull-up to +5 V</title>`;
      case 'pd': return seg(X, W, y, 86, y, 'pn', pin) + resistor(X, 86, 50, y, 'res') + seg(X, 50, y, RAIL_G, y, 'rg') + dot(X, RAIL_G, y, 'rg') +
        `<title>${pin}: 1 kΩ pull-down to ground</title>`;
      case 'led': {
        const xa = 64, xb = 52, mid = (xa + xb) / 2;
        return seg(X, W, y, 104, y, 'pn', pin) + resistor(X, 104, 74, y, 'res') + seg(X, 74, y, xa, y, 'pn', pin) +
          `<circle class="halo" data-pin="${pin}" cx="${X(mid)}" cy="${y}" r="8"/>` +
          `<path class="led-body" data-pin="${pin}" d="M${X(xa)},${y - 5} L${X(xa)},${y + 5} L${X(xb)},${y} Z"/>` +
          `<path class="w led-bar" d="M${X(xb)},${y - 5} L${X(xb)},${y + 5}"/>` +
          seg(X, xb, y, RAIL_G, y, 'rg') + dot(X, RAIL_G, y, 'rg') +
          `<title>${pin}: 220 Ω resistor and LED to ground</title>`;
      }
      case 'clock': case 'osc': {
        const x1 = 30, x2 = 64, bx = Math.min(X(x1), X(x2));
        const wave = c === 'clock'
          ? `<path class="sq" d="M${bx + 5},${y + 3} h5 v-6 h6 v6 h6 v-6 h6 v6"/>`
          : `<text class="box-t" x="${bx + 17}" y="${y + 3}">10M</text>`;
        return seg(X, W, y, x2, y, 'pn', pin) +
          `<rect class="box ${c}" x="${bx}" y="${y - 7}" width="${x2 - x1}" height="14" rx="3"/>` + wave +
          `<title>${pin}: ${c === 'clock' ? 'adjustable clock module' : '10 MHz crystal oscillator'}</title>`;
      }
      case 'reset': {
        const node = 104, up = y - 5, dn = y + 5;
        return seg(X, W, y, node, y, 'pn', pin) + dot(X, node, y, 'pnj') +
          seg(X, node, y, node, up, 'pn', pin) + seg(X, node, up, 96, up, 'pn', pin) + resistor(X, 96, 68, up, 'res') + seg(X, 68, up, RAIL_V, up, 'rv') + dot(X, RAIL_V, up, 'rv') +
          seg(X, node, y, node, dn, 'pn', pin) + seg(X, node, dn, 62, dn, 'pn', pin) +
          `<circle class="contact" cx="${X(62)}" cy="${dn}" r="1.6"/><circle class="contact" cx="${X(46)}" cy="${dn}" r="1.6"/>` +
          `<path class="lever up" d="M${X(62)},${dn - 4} L${X(46)},${dn - 4} M${X(54)},${dn - 4} L${X(54)},${dn - 8}"/>` +
          `<path class="lever down" d="M${X(62)},${dn - 1} L${X(46)},${dn - 1} M${X(54)},${dn - 1} L${X(54)},${dn - 5}"/>` +
          seg(X, 46, dn, RAIL_G, dn, 'rg') + dot(X, RAIL_G, dn, 'rg') +
          `<title>${pin}: 1 kΩ pull-up to +5 V, pushbutton to ground</title>`;
      }
    }
    return '';
  }

  function sideSvg(side, pins, wireOf) {
    const X = side === 'L' ? x => x : x => W - x;
    let h = `<svg class="circuit ${side}" width="${W}" height="${H}" viewBox="0 0 ${W} ${H}">`;
    h += `<path class="w rv rail" d="M${X(RAIL_V)},0 V${H}"/><path class="w rg rail" d="M${X(RAIL_G)},0 V${H}"/>`;
    h += `<text class="rail-t rv-t" x="${X(RAIL_V)}" y="${H - 2}">+5V</text>`;
    pins.forEach((pin, i) => { h += `<g>${component(wireOf(pin), pin, rowY(i), X)}</g>`; });
    return h + '</svg>';
  }

  // Build both sides. Returns [leftHtml, rightHtml].
  function build(wireOf) {
    const left = PIN_NAMES.slice(0, 20);
    const right = PIN_NAMES.slice(20).reverse();
    return [sideSvg('L', left, wireOf), sideSvg('R', right, wireOf)];
  }

  function bind(root) {
    svgs = [...root.querySelectorAll('svg.circuit')];
    for (const k in netEls) delete netEls[k];
    for (const k in lastLv) delete lastLv[k];
    root.querySelectorAll('svg.circuit [data-pin]').forEach(el => {
      (netEls[el.dataset.pin] = netEls[el.dataset.pin] || []).push(el);
    });
  }

  const lvKey = l => (l === 1 ? '1' : l === 0 ? '0' : l === 'osc' ? 'osc' : 'z');

  function update(levelOf, powered, resetHeld) {
    svgs.forEach(s => { s.classList.toggle('on', powered); s.classList.toggle('rst-pressed', resetHeld); });
    for (const pin in netEls) {
      const k = lvKey(levelOf(pin));
      if (lastLv[pin] === k) continue;
      lastLv[pin] = k;
      netEls[pin].forEach(el => el.setAttribute('data-lv', k));
    }
  }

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

  return { ROW, build, bind, update, updateBuses, drawWave };
})();
