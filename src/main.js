import './style.css';
import { loadInteriors } from './data.js';
import { createList } from './list.js';
import { createViewer } from './viewer.js';

const input = document.querySelector('#q');
const count = document.querySelector('#count');
const info = document.querySelector('#info');
const status = document.querySelector('#status');
const toast = document.querySelector('#toast');
const params = new URLSearchParams(location.search);
input.value = params.get('q') ?? '';

let toastTimer;
function copy(text) {
  navigator.clipboard?.writeText(text);
  toast.textContent = `Copied ${text}`;
  toast.classList.add('on');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => toast.classList.remove('on'), 1200);
}

function el(tag, cls, text) {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text !== undefined) e.textContent = text;
  return e;
}

function copyButton(text, cls = 'value') {
  const b = el('button', cls, text);
  b.type = 'button';
  b.title = 'Copy';
  b.onclick = () => copy(text);
  return b;
}

function field(label, value, copyable) {
  const row = el('div', 'field');
  row.append(el('span', 'label', label), copyable ? copyButton(value) : el('span', 'value', value));
  return row;
}

function section(title, n, children) {
  const s = el('details', 'group');
  s.open = true;
  const sum = el('summary', null, `${title} `);
  sum.append(el('span', 'n', String(n)));
  s.append(sum, ...children);
  return s;
}

const coord = (p) => p.slice(0, 3).map((v) => v.toFixed(2)).join(', ');

function parseHash(q) {
  if (/^0x[0-9a-f]{1,8}$/.test(q)) return parseInt(q, 16) >>> 0;
  if (/^-?\d{4,10}$/.test(q)) return Number(q) >>> 0;
  return null;
}

function main(interiors) {
  const byName = new Map(interiors.map((p) => [p.name, p]));
  const viewer = createViewer(document.querySelector('#view'));
  let selected = null;
  const list = createList(document.querySelector('#list'), { onSelect: (p) => select(p) });

  function sync() {
    const p = new URLSearchParams();
    if (input.value) p.set('q', input.value);
    if (selected) p.set('interior', selected.name);
    history.replaceState(null, '', p.size ? `?${p}` : location.pathname);
  }

  function render(it) {
    const size = it.max.map((v, i) => v - it.min[i]);
    const parts = [
      el('h1', null, it.name),
      field('Hash', it.hex, true),
      field('Signed', String(it.signed), true),
      field('ytyp', it.ytyp || '–', !!it.ytyp),
      field('Size', `${size[0].toFixed(1)} × ${size[2].toFixed(1)} × ${size[1].toFixed(1)} m`),
      field('Entities', it.entities.toLocaleString('en')),
      field('Triangles', it.triangles.toLocaleString('en')),
      field('Portals', String(it.portals)),
    ];
    const at = it.at.map((p) => {
      const row = el('div', 'item');
      row.append(copyButton(coord(p), 'mono'));
      return row;
    });
    parts.push(section('Location', it.at.length, at.length ? at : [el('p', 'empty', 'Not placed in the world')]));
    if (it.sets.length) {
      const sets = it.sets.map((s) => {
        const row = el('label', 'item set');
        const box = el('input');
        box.type = 'checkbox';
        box.disabled = !s.url;
        box.onchange = async () => {
          row.classList.add('busy');
          try { await viewer.toggle(s.name, s.url, box.checked); } finally { row.classList.remove('busy'); }
        };
        const name = copyButton(s.name, 'mono');
        name.onclick = (e) => { e.preventDefault(); copy(s.name); };
        row.append(box, name, el('span', 'n', String(s.count)));
        return row;
      });
      parts.push(section('Entity sets', it.sets.length, sets));
    }
    const rooms = it.rooms.map((r) => {
      const row = el('div', 'item');
      row.append(copyButton(r.name, 'mono'), el('span', 'n', String(r.count)));
      return row;
    });
    parts.push(section('Rooms', it.rooms.length, rooms));
    info.replaceChildren(...parts);
    info.scrollTop = 0;
  }

  async function select(it, reveal = false) {
    selected = it;
    list.select(it, reveal);
    document.body.classList.add('viewing');
    render(it);
    sync();
    status.textContent = 'Loading model';
    status.hidden = false;
    try {
      if (await viewer.show(it.url)) status.hidden = true;
    } catch (err) {
      status.textContent = `Failed to load model: ${err.message}`;
    }
  }

  function filter() {
    const q = input.value.trim().toLowerCase();
    const h = parseHash(q);
    const rows = !q ? interiors : interiors.filter((p) => p.hay.includes(q) || (h !== null && p.hash === h));
    if (h !== null) rows.sort((a, b) => (b.hash === h) - (a.hash === h));
    list.set(rows);
    if (selected) list.select(selected);
    count.textContent = `${rows.length} of ${interiors.length} interiors`;
    sync();
  }

  let timer;
  input.addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(filter, 80); });
  document.querySelector('#back').addEventListener('click', () => document.body.classList.remove('viewing'));
  filter();
  const start = byName.get(params.get('interior')) ?? byName.get('apa_v_mp_h_01') ?? interiors[0];
  select(start, true);
  if (!params.get('interior')) document.body.classList.remove('viewing');
}

loadInteriors().then(main).catch((err) => {
  count.textContent = `Failed to load data: ${err.message}`;
});
