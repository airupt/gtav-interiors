const ROW = 32;

export function createList(root, { onSelect }) {
  const spacer = document.createElement('div');
  spacer.className = 'spacer';
  const body = document.createElement('div');
  body.className = 'rows';
  spacer.append(body);
  root.append(spacer);
  let items = [];
  let selected = null;
  const pool = [];

  function draw() {
    const first = Math.max(0, Math.floor(root.scrollTop / ROW) - 5);
    const last = Math.min(items.length, first + Math.ceil(root.clientHeight / ROW) + 10);
    body.style.transform = `translateY(${first * ROW}px)`;
    while (pool.length < last - first) {
      const el = document.createElement('button');
      el.type = 'button';
      el.className = 'row';
      const name = document.createElement('span');
      name.className = 'name';
      const tris = document.createElement('span');
      tris.className = 'tris';
      el.append(name, tris);
      el.addEventListener('click', () => onSelect(el.item));
      pool.push(el);
      body.append(el);
    }
    for (let i = 0; i < pool.length; i++) {
      const el = pool[i];
      const it = items[first + i];
      el.hidden = !it;
      if (!it) continue;
      el.classList.toggle('on', it === selected);
      if (el.item === it) continue;
      el.item = it;
      el.firstChild.textContent = it.name;
      el.lastChild.textContent = it.triangles.toLocaleString('en');
    }
  }

  root.addEventListener('scroll', () => requestAnimationFrame(draw), { passive: true });
  window.addEventListener('resize', draw);

  return {
    set(next) {
      items = next;
      spacer.style.height = `${items.length * ROW}px`;
      root.scrollTop = 0;
      draw();
    },
    select(item, reveal) {
      selected = item;
      const i = items.indexOf(item);
      if (reveal && i >= 0 && (i * ROW < root.scrollTop || (i + 1) * ROW > root.scrollTop + root.clientHeight)) {
        root.scrollTop = Math.max(0, i * ROW - root.clientHeight / 2);
      }
      draw();
    },
  };
}
