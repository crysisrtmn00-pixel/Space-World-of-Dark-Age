"""The client's own texts (2026-12-19): localizations_assets_all.bundle -> <out>/<lang>.json {asset: {key: text}} for its 23 languages.

    1. dotnet run --project tools/uabundle -- rename <client>/DarkOrbit_Data/StreamingAssets/aa/BuildTarget/localizations_assets_all.bundle
       <tmp>/loc.bundle 0            (writes the bundle uncompressed; the renamed CAB does not matter here)
    2. python tools/client_loc/locdump.py <tmp>/loc.bundle <out dir>

Reads the one SerializedFile (v22) of the bundle: the AssetBundle's container (Assets/Res/Localization/Data/<lang>/data/<name>.asset ->
path id), the object table (path id -> offset, size), and each MonoBehaviour: m_GameObject, m_Enabled, m_Script, m_Name, then a count
and that many key / text string pairs (int32 length, UTF-8, aligned to 4)."""
import json, os, re, struct, sys


def dump(path, out):
    b = open(path, 'rb').read()
    S = None
    # the serialized file (the bundle's last and only node) starts with its v22 header: 8 zero bytes, version 22, 4 zero bytes, endianness
    # + 3 reserved, metadata size, file size (it ends the uncompressed bundle), data offset
    for m in re.finditer(rb'\x00{8}\x00\x00\x00\x16\x00{4}', b[:1 << 20]):
        ms, fs, do = struct.unpack_from('>IQQ', b, m.start() + 20)
        if m.start() + fs == len(b):
            S = m.start()
            break
    if S is None:
        raise SystemExit('no serialized file header (run uabundle rename first: the bundle must be uncompressed)')
    ms, fs, do = struct.unpack_from('>IQQ', b, S + 20)
    base = S + do
    cont = {}
    for m in re.finditer(rb'Assets/Res/Localization/Data/([a-zA-Z_-]+)/data/(\w+)\.asset', b):
        if struct.unpack_from('<i', b, m.start() - 4)[0] != m.end() - m.start():
            continue
        q = (m.end() + 3) & ~3
        _pi, _ps, _fid, pid = struct.unpack_from('<iiiq', b, q)
        cont[pid] = (m.group(1).decode(), m.group(2).decode())
    meta = b[S:S + 48 + ms + 64]
    objs = {}
    for pid in cont:
        for mm in re.finditer(re.escape(struct.pack('<q', pid)), meta):
            bs, bz, _tid = struct.unpack_from('<qIi', meta, mm.end())
            if 0 <= bs < fs and 0 < bz < fs:
                objs[pid] = (bs, bz)
                break

    def rs(o):
        n = struct.unpack_from('<i', b, o)[0]
        return b[o + 4:o + 4 + n].decode('utf8', 'replace'), (o + 4 + n + 3) & ~3

    res = {}
    for pid, (bs, bz) in objs.items():
        lang, asset = cont[pid]
        o = base + bs + 12 + 4 + 12
        _name, o = rs(o)
        cnt = struct.unpack_from('<i', b, o)[0]
        o += 4
        d = {}
        for _ in range(cnt):
            k, o = rs(o)
            v, o = rs(o)
            d[k] = v
        res.setdefault(lang, {})[asset] = d
    os.makedirs(out, exist_ok=True)
    for lang, d in res.items():
        with open(os.path.join(out, lang + '.json'), 'w', encoding='utf8') as f:
            json.dump(d, f, ensure_ascii=False, indent=0)
    return {lang: sum(len(x) for x in d.values()) for lang, d in res.items()}


if __name__ == '__main__':
    print(dump(sys.argv[1], sys.argv[2]))
