# GTA V Interiors

Every GTA V interior in 3D, with its rooms, entity sets and location.

Site: https://gtav-interiors.airupt.dev

![Interiors](docs/screenshot.png)

## Features

- 383 interiors (MLOs), each as one 3D model of all its base entities.
- Walls are drawn from the inside only, so you can look into an interior from any side.
- Turn entity sets on and off to see what each one adds. 2,204 of them, most with their script name.
- Rooms with their entity counts, portal count, size, joaat hash and source ytyp.
- World coordinates of every placement. Click to copy them as `x, y, z`.
- Search by interior name, ytyp, entity set name or hash. The search and the open interior are kept in the URL.

## Data

Everything is exported from a local GTA V install with [CodeWalker.Core](https://github.com/dexyfex/CodeWalker). The exporter reads every MLO archetype from the ytyp files and builds its base entities into a GLB with the high LOD and diffuse textures, at most 256 px. Shadow-only and reflection-only entities, proxies, mirrors and placeholder textures are left out. Models above 16 MB after packing are simplified. Each entity set gets its own GLB. World locations come from the MLO instances in the ymap files. Entity sets are stored as hashes; their names are recovered from the strings in the game scripts, and the rest show as a hash. `pack.mjs` turns the textures into WebP and compresses the geometry with [gltfpack](https://github.com/zeux/meshoptimizer) (meshopt).

## Run

```sh
npm install
cp .env.example .env.local
npm run dev
```

`VITE_DATA_URL` points at the published data folder.

## Export and publish the data

Requires Windows, the .NET 11 SDK, [CodeWalker](https://github.com/dexyfex/CodeWalker) cloned next to this repo (`../CodeWalker`) and GTA V installed. Set `GTAV_DIR` if the game is not in the default Rockstar Launcher folder.

```sh
npm run export
npm run pack
node publish.mjs data stage gtav/interiors/v1/
node publish.mjs data stage gtav/interiors/v1/ go
```

`publish.mjs` writes every data file under a content-hashed name, plus an `index.json` that maps each name to its file. Without `go` it only reports what is new. With `go` it uploads the new files with a one-year immutable cache, then `index.json` last with a five-minute cache. R2 credentials come from `R2_ENDPOINT`, `R2_ACCESS_KEY_ID`, `R2_SECRET_ACCESS_KEY` and `R2_BUCKET`.

## Deploy

```sh
npm run deploy
```

Builds the site and deploys it as a Cloudflare Worker with static assets.

## License

MIT
