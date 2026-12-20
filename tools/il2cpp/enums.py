"""Enum values of the protocol's message fields -> protocol_enums.json (protocol_update.py compares them between client versions).

A new client often appends enum values that the server has to know about (1.1.120: CannonType AURUM 3, OreType NEON_PRISM 72,
VisualModifier CANNON_SKILL_AURUM 163). The wire format does not change, so protocol.json / protocol_read.json do not show them.
The enums' own declaring types are obfuscated and move between releases, so they are keyed by the message and field that use them:
  {"net.bigpoint.darkorbit.com.module.AmmunitionTypeModule": {"typeValue": {"enum": "AmmunitionType", "values": {"LASER": 0, ...}}}, ...}

Usage: OO_CLIENT=<client folder> python -I tools/il2cpp/enums.py <output.json>
"""
import json, os, struct, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))     # also with python -I: the modules next to it
import il2types as T
from meta import read_compressed_int, read_compressed_uint

m, S = T.m, T.S


def _value(ut, o):
    b = m.b
    if ut == 'int':                       # metadata v29+: 32-bit constants are stored compressed
        return read_compressed_int(b, o)[0]
    if ut == 'uint':
        return read_compressed_uint(b, o)[0]
    fmt = {'byte': '<B', 'sbyte': '<b', 'short': '<h', 'ushort': '<H', 'long': '<q', 'ulong': '<Q'}.get(ut)
    return struct.unpack_from(fmt, b, o)[0] if fmt else None


def enum_values(ti):
    """Enum type definition -> (underlying type, {name: value}) or None if it is not an enum."""
    t = m.types[ti]
    if t['parent'] < 0 or T.type_name(t['parent']) != 'System.Enum':
        return None
    ut, vals = None, {}
    for fi in m.type_fields(ti):
        f = m.fields[fi]
        if f['name'] == 'value__':
            ut = T.type_name(f['typeIndex'])
            continue
        if fi in m.field_defaults:
            v = _value(ut, m.h['fieldAndParameterDefaultValueData'][0] + m.field_defaults[fi][1])
            if v is not None:
                vals[f['name']] = v
    return ut, vals


def build():
    img = next(i for i in m.images if i['name'] == 'darkorbit-protocol.dll')
    out = {}
    for ti in range(img['typeStart'], img['typeStart'] + img['typeCount']):
        if m.types[ti]['parent'] >= 0 and T.type_name(m.types[ti]['parent']) == 'System.Enum':
            continue                                                # an enum's own constants
        cls = S.type_name(ti)                                       # the same keys as protocol.json
        for fi in m.type_fields(ti):
            f = m.fields[fi]
            try:
                data, kind, attrs = T.il2cpp_type(f['typeIndex'])
                if kind != 0x11 or attrs & 0x10 or not 0 <= data < T.NT:     # VALUETYPE -> type definition; not static
                    continue
                ev = enum_values(data)
            except Exception:
                continue
            if ev and ev[1]:
                out.setdefault(cls, {})[f['name']] = {'enum': m.types[data]['name'], 'values': ev[1]}
    return out


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    table = build()
    with open(sys.argv[1], 'w', encoding='utf8') as fh:
        json.dump(table, fh, ensure_ascii=False, indent=0, sort_keys=True)
    print('enum fields', sum(len(v) for v in table.values()))
