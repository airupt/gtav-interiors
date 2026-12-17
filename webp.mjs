import sharp from 'sharp';

export async function toWebp(input) {
  const jsonLen = input.readUInt32LE(12);
  const json = JSON.parse(input.subarray(20, 20 + jsonLen).toString());
  const binStart = 20 + jsonLen + 8;
  const bin = input.subarray(binStart);
  const views = json.bufferViews.map((v) => bin.subarray(v.byteOffset ?? 0, (v.byteOffset ?? 0) + v.byteLength));
  for (const image of json.images ?? []) {
    if (image.mimeType !== 'image/png') continue;
    const material = (json.materials ?? []).find((m) => m.pbrMetallicRoughness?.baseColorTexture && json.textures[m.pbrMetallicRoughness.baseColorTexture.index].source === json.images.indexOf(image));
    const alpha = material?.alphaMode === 'MASK';
    views[image.bufferView] = await sharp(views[image.bufferView]).webp(alpha ? { quality: 80, alphaQuality: 60 } : { quality: 80 }).toBuffer();
    image.mimeType = 'image/webp';
  }
  for (const texture of json.textures ?? []) {
    texture.extensions = { EXT_texture_webp: { source: texture.source } };
    delete texture.source;
  }
  if (json.textures?.length) {
    json.extensionsUsed = [...new Set([...(json.extensionsUsed ?? []), 'EXT_texture_webp'])];
    json.extensionsRequired = [...new Set([...(json.extensionsRequired ?? []), 'EXT_texture_webp'])];
  }
  const parts = [];
  let offset = 0;
  views.forEach((data, i) => {
    const pad = (4 - (offset % 4)) % 4;
    if (pad) { parts.push(Buffer.alloc(pad)); offset += pad; }
    json.bufferViews[i].byteOffset = offset;
    json.bufferViews[i].byteLength = data.length;
    parts.push(data);
    offset += data.length;
  });
  const pad = (4 - (offset % 4)) % 4;
  if (pad) parts.push(Buffer.alloc(pad));
  const newBin = Buffer.concat(parts);
  json.buffers[0].byteLength = newBin.length;
  let jsonBuf = Buffer.from(JSON.stringify(json));
  jsonBuf = Buffer.concat([jsonBuf, Buffer.alloc((4 - (jsonBuf.length % 4)) % 4, 0x20)]);
  const header = Buffer.alloc(20);
  header.writeUInt32LE(0x46546c67, 0);
  header.writeUInt32LE(2, 4);
  header.writeUInt32LE(12 + 8 + jsonBuf.length + 8 + newBin.length, 8);
  header.writeUInt32LE(jsonBuf.length, 12);
  header.writeUInt32LE(0x4e4f534a, 16);
  const binHeader = Buffer.alloc(8);
  binHeader.writeUInt32LE(newBin.length, 0);
  binHeader.writeUInt32LE(0x004e4942, 4);
  return Buffer.concat([header, jsonBuf, binHeader, newBin]);
}
