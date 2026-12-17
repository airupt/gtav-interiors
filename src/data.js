import { joaat, signed, hex } from './joaat.js';

export const DATA_URL = import.meta.env.VITE_DATA_URL ?? 'https://cdn.airupt.dev/gtav/interiors/v1/';

async function fetchJson(url) {
  const res = await fetch(url);
  if (!res.ok) throw new Error(`${res.status} ${url}`);
  return res.json();
}

export async function loadInteriors() {
  const index = await fetchJson(`${DATA_URL}index.json?t=${Date.now()}`);
  const data = await fetchJson(DATA_URL + index.interiors);
  return data.interiors
    .filter((it) => index[`models/${it.name}`])
    .map((it) => {
      const h = joaat(it.name);
      return {
        ...it,
        hash: h,
        hex: hex(h),
        signed: signed(h),
        url: DATA_URL + index[`models/${it.name}`],
        sets: it.sets.map(([name, count, key]) => ({ name, count, url: key && index[`sets/${key}`] ? DATA_URL + index[`sets/${key}`] : null })),
        rooms: it.rooms.map(([name, count]) => ({ name, count })),
        hay: `${it.name} ${it.ytyp} ${it.sets.map((s) => s[0]).join(' ')}`.toLowerCase(),
      };
    });
}
