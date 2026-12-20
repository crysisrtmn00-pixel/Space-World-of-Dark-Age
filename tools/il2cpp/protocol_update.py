"""Protocol adaptation to a new client version (roadmap "Ongoing work" > preparing for a client update).

Regenerates the protocol from the new version's GameAssembly.dll (protocol.py -> protocol.json, read_spec.py -> protocol_read.json,
enums.py -> protocol_enums.json; client folder via OO_CLIENT), puts it in the version folder (server/data/protocols/<version>/), compares it
with the active protocol, reports the differences (docs/client/protocol_diff_<version>.md) and applies on request (the active files are
backed up, the new ones go to server/data/; the active version is in server/data/protocols/version.txt, which the panel compares the
client version with).

Report: added / deleted messages, ones whose id changed, ones whose fields changed (added, deleted, order or type changed), ones whose
encoding (write) and read steps (read; bit rotations) changed, enum values added / removed / renumbered (new ammunition, ores, effects ...;
the wire format stays the same, so only this shows them). Messages named in the server's source are marked "used by the server": look
at those first. A field whose nested enum type only got another outer name (AmmunitionType under another class: the tools read the
outer name of nested types loosely) is listed apart: it is the same on the wire. Fields whose name read_spec.py could not determine ('name?') are fixed automatically if the field list
has the same name and no conversion is needed (text, bool) (the same as what was done by hand in 1.1.114); the rest are in the report.
Verification: run for 1.1.114 it is identical to the active protocol.json, and in protocol_read.json only the 3 fields fixed by hand differ.

Robustness (2026-12-20, after the panel's Adapt failed for 1.1.120 and 1.1.121 with "exit 1" and no reason): the disassembler module is
checked (and with --install-deps installed into tools/il2cpp/_deps) before anything is written; the files are generated in
<version>.new and moved into place only when complete; a class or module the tools cannot read is reported and skipped; modules
whose decoding could not be made keep the active protocol's steps when their message is unchanged; a failed decoding step still
gives the report of what was generated (partial result: nothing to apply); the last line of a failed run is "ERROR: <reason>".

Usage (from the project root):
  python -I tools/il2cpp/protocol_update.py <client folder>            generate and report (does not touch the active files)
  python -I tools/il2cpp/protocol_update.py <client folder> --apply   generate, report and apply
  python -I tools/il2cpp/protocol_update.py <client folder> --install-deps   also install capstone into tools/il2cpp/_deps if missing
  python -I tools/il2cpp/protocol_update.py --activate=<version>              make the protocol in the version folder active (--rollback= also works)
"""
import glob, json, os, re, shutil, subprocess, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
SERVER = os.path.join(ROOT, 'server')
DATA = os.path.join(SERVER, 'data')
VDIR = os.path.join(DATA, 'protocols')
VERSION = os.path.join(VDIR, 'version.txt')
FILES = ('protocol.json', 'protocol_read.json')
ENUMS = 'protocol_enums.json'                    # kept in the version folder only (the server does not read it)
DEFAULT_VERSION = '1.1.117'
NO_WINDOW = 0x08000000 if os.name == 'nt' else 0   # no console window for the steps when the panel (no console) runs the tool
STEP_TIMEOUT = 1800
sys.path.insert(0, HERE)
import deps                                      # noqa: E402


class ToolError(RuntimeError):
    pass


SKIPPED = None          # run(): the steps' "not read: <class> (why)" / "not decoded: <class> (why)" lines


def active_version():
    try:
        return open(VERSION, encoding='utf8').read().strip() or DEFAULT_VERSION
    except OSError:
        return DEFAULT_VERSION


def version_of(folder):
    try:
        sys.path.insert(0, os.path.join(SERVER, 'panel'))
        import client
        return client.version_of(folder)
    except Exception:                            # the panel's module is not needed for the folder name
        m = re.search(r'(\d+\.\d+\.\d+)', os.path.basename(os.path.normpath(folder)))
        return m.group(1) if m else None


def check_client(folder):
    need = ('GameAssembly.dll', os.path.join('DarkOrbit_Data', 'il2cpp_data', 'Metadata', 'global-metadata.dat'))
    missing = [n for n in need if not os.path.isfile(os.path.join(folder, n))]
    if missing:
        raise ToolError('%s is not a complete client folder (missing %s)' % (folder, ', '.join(missing)))


def _step(script, args, folder, log):
    """One tool step in its own process -> its last output line. Subprocess: the symbol cache is per client (symbols.py)."""
    env = dict(os.environ, OO_CLIENT=os.path.abspath(folder), PYTHONIOENCODING='utf-8')
    py = [sys.executable, '-E', '-X', 'utf8']    # not -I: capstone may be a user-site package (-I drops user site-packages)
    t = time.time()
    try:
        r = subprocess.run(py + [os.path.join(HERE, script)] + args, env=env, capture_output=True, text=True, encoding='utf8',
                           errors='replace', stdin=subprocess.DEVNULL, creationflags=NO_WINDOW, timeout=STEP_TIMEOUT)
    except subprocess.TimeoutExpired:
        raise ToolError('%s did not finish in %d minutes' % (script, STEP_TIMEOUT // 60))
    out = [s for s in (r.stdout or '').splitlines() if s.strip()]
    notes = [s.strip() for s in out[:-1] if s.strip().startswith('not ')]   # classes / modules a new client's code made unreadable (skipped)
    for s in notes[:20]:
        log('   ' + s)
    if len(notes) > 20:
        log('   ... %d more' % (len(notes) - 20))
    if SKIPPED is not None:
        SKIPPED.extend(notes)
    if r.returncode:
        err = [s for s in ((r.stderr or '') + '\n' + (r.stdout or '')).splitlines() if s.strip()]
        for s in err[-12:]:
            log('   | ' + s)
        raise ToolError('%s failed: %s' % (script, (err or ['exit %d' % r.returncode])[-1].strip()))
    last = out[-1].strip() if out else ''
    log('   %s: %s (%.0f s)' % (script, last, time.time() - t))
    return last


def generate(folder, out, log=print):
    """The files from the new client -> out/. protocol.py must succeed; read_spec.py and enums.py failing gives a partial result.
    -> {'partial': reason or None, 'enums': reason or None}"""
    os.makedirs(out, exist_ok=True)
    _step('protocol.py', [os.path.join(out, 'protocol.json')], folder, log)
    res = {'partial': None, 'enums': None}
    try:
        _step('read_spec.py', [os.path.join(out, 'protocol.json'), os.path.join(out, 'protocol_read.json')], folder, log)
    except ToolError as e:
        res['partial'] = str(e)
        try:
            os.remove(os.path.join(out, 'protocol_read.json'))
        except OSError:
            pass
    try:
        _step('enums.py', [os.path.join(out, ENUMS)], folder, log)
    except ToolError as e:
        res['enums'] = str(e)
    return res


def normalize(out):
    """Fixes the safe ones among the 'name?' fields -> (fixed, remaining) lists."""
    rp = os.path.join(out, 'protocol_read.json')
    if not os.path.exists(rp):
        return [], []
    proto = json.load(open(os.path.join(out, 'protocol.json'), encoding='utf8'))
    read = json.load(open(rp, encoding='utf8'))
    fixed, left = [], []
    for v in read.values():
        names = {f[0] for f in proto.get(v['name'], {}).get('fields', [])}
        for st in v['steps']:
            f = st.get('f') or ''
            if not f.endswith('?'):
                continue
            if f[:-1] in names and st.get('t') in ('string', 'bool') and st.get('x', 'v') == 'v':
                st['f'] = f[:-1]
                fixed.append('%s.%s' % (v['name'].rsplit('.', 1)[-1], f[:-1]))
            else:
                left.append('%s.%s (%s)' % (v['name'].rsplit('.', 1)[-1], f, st.get('t')))
    with open(rp, 'w', encoding='utf8') as fh:
        json.dump(read, fh, ensure_ascii=False, indent=0)
    return fixed, left


def _load(path, default=None):
    try:
        with open(path, encoding='utf8') as fh:
            return json.load(fh)
    except (OSError, ValueError):
        return default


def _same_msg(a, b):
    """The same message on the wire: id, encoding and fields (a nested enum's outer name may differ, see _leaf)."""
    if not a or not b or a.get('id') != b.get('id') or a.get('write') != b.get('write'):
        return False
    fa, fb = a.get('fields', []), b.get('fields', [])
    return len(fa) == len(fb) and all(x[0] == y[0] and x[2:] == y[2:] and _leaf(x[1]) == _leaf(y[1]) for x, y in zip(fa, fb))


def keep_unread(old_dir, new_dir, unread=()):
    """Classes protocol.py could not read (unread: full names) keep the active protocol's entry (unchecked); modules the new decoding
    lacks while the active protocol has them keep the active steps if the message is the same (id, fields, encoding)
    -> (kept, lost, unchecked) short names."""
    pp = os.path.join(new_dir, 'protocol.json')
    rp = os.path.join(new_dir, 'protocol_read.json')
    rn = _load(rp)
    ro, po, pn = _load(os.path.join(old_dir, 'protocol_read.json'), {}), _load(os.path.join(old_dir, 'protocol.json'), {}), _load(pp, {})
    unchecked = [c for c in unread if c in po and c not in pn]
    for c in unchecked:
        pn[c] = po[c]
    if unchecked:
        with open(pp, 'w', encoding='utf8') as fh:
            json.dump(pn, fh, ensure_ascii=False, indent=0)
    unchecked = [c.rsplit('.', 1)[-1] for c in unchecked]
    if rn is None:
        return [], [], unchecked
    have = {v['name'] for v in rn.values()}
    kept, lost = [], []
    for k, v in ro.items():
        name = v['name']
        if name in have or name not in pn:
            continue
        if _same_msg(po.get(name), pn.get(name)):
            rn[str(pn[name]['id'] & 0xFFFF)] = v
            kept.append(name.rsplit('.', 1)[-1])
        else:
            lost.append(name.rsplit('.', 1)[-1])
    if kept:
        with open(rp, 'w', encoding='utf8') as fh:
            json.dump(rn, fh, ensure_ascii=False, indent=0)
    return kept, lost, unchecked


def server_names():
    src = ''
    for p in glob.glob(os.path.join(SERVER, '*.py')):
        try:
            src += open(p, encoding='utf8').read()
        except (OSError, UnicodeDecodeError):
            pass
    return set(re.findall(r"['\"]([A-Za-z0-9_]+)['\"]", src))


def _leaf(type_name):
    """'UnityEngine.ForceMode.BargainState' -> 'BargainState' (nested protocol enums move between obfuscated declaring types)."""
    return str(type_name).rsplit('.', 1)[-1]


def compare(old_dir, new_dir):
    """Two protocol folders -> difference dict."""
    po = _load(os.path.join(old_dir, 'protocol.json'), {})
    pn = _load(os.path.join(new_dir, 'protocol.json'), {})
    ro = {v['name']: v['steps'] for v in (_load(os.path.join(old_dir, 'protocol_read.json'), {}) or {}).values()}
    rn_raw = _load(os.path.join(new_dir, 'protocol_read.json'))
    rn = {v['name']: v['steps'] for v in (rn_raw or {}).values()}
    d = {'added': sorted(set(pn) - set(po)), 'deleted': sorted(set(po) - set(pn)), 'uid': [], 'fields': [], 'moved_types': [],
         'write': [], 'read': []}
    for k in sorted(set(po) & set(pn)):
        a, b = po[k], pn[k]
        if a.get('id') != b.get('id'):
            d['uid'].append((k, a.get('id'), b.get('id')))
        if a.get('fields') != b.get('fields'):
            fa, fb = [tuple(f[:2]) for f in a.get('fields', [])], [tuple(f[:2]) for f in b.get('fields', [])]
            na, nb = [f[0] for f in fa], [f[0] for f in fb]
            ta, tb = dict(fa), dict(fb)
            add = [f for f in fb if f[0] not in ta]
            rem = [f for f in fa if f[0] not in tb]
            retyped = [(n, ta[n], tb[n]) for n in nb if n in ta and _leaf(ta[n]) != _leaf(tb[n])]
            moved = [(n, ta[n], tb[n]) for n in nb if n in ta and ta[n] != tb[n] and _leaf(ta[n]) == _leaf(tb[n])]
            order = [n for n in na if n in tb] != [n for n in nb if n in ta]
            if add or rem or retyped or order:
                d['fields'].append((k, add, rem, retyped, order))
            elif moved:
                d['moved_types'].append((k, moved))
        if a.get('write') != b.get('write'):
            d['write'].append(k)
        if rn_raw is not None and ro.get(k) != rn.get(k):
            d['read'].append(k)
    if rn_raw is None:
        d['read'] = None                         # no decoding generated (partial result): not compared
    return d


def enum_diff(old, new):
    """Two protocol_enums.json tables -> [(class, field, enum, added {name: v}, removed {name: v}, renumbered {name: (a, b)})]."""
    out = []
    for cls in sorted(set(old) & set(new)):
        for f in sorted(set(old[cls]) & set(new[cls])):
            a, b = old[cls][f].get('values', {}), new[cls][f].get('values', {})
            if a == b:
                continue
            out.append((cls, f, new[cls][f].get('enum'), {k: v for k, v in b.items() if k not in a},
                        {k: v for k, v in a.items() if k not in b}, {k: (a[k], b[k]) for k in a if k in b and a[k] != b[k]}))
    return out


def old_enums(new_client, log):
    """The active version's protocol_enums.json: from its version folder, else made from its client folder if one is found next to
    the new client (the panel keeps the old client until the user deletes it) -> (table or None, why not)."""
    cur = active_version()
    p = os.path.join(VDIR, cur, ENUMS)
    t = _load(p)
    if t is not None:
        return t, None
    parent = os.path.dirname(os.path.abspath(new_client))
    cands = [d for d in glob.glob(os.path.join(glob.escape(parent), '*')) if os.path.isdir(d) and version_of(d) == cur
             and os.path.abspath(d) != os.path.abspath(new_client)]
    for d in cands:
        try:
            check_client(d)
            os.makedirs(os.path.dirname(p), exist_ok=True)
            _step('enums.py', [p], d, log)
            return _load(p), None
        except (ToolError, OSError) as e:
            return None, str(e)
    return None, 'no %s client folder next to the new one, and %s has no %s yet' % (cur, os.path.join(VDIR, cur), ENUMS)


def write_report(give, d, fixed, left, used, path, res):
    short = lambda k: k.rsplit('.', 1)[-1]
    mark = lambda k: ' **(used by the server)**' if short(k) in used else ''
    L = ['# Protocol diff: %s -> %s' % (active_version(), give), '',
         'Generated by `tools/il2cpp/protocol_update.py` (%s). New files in `server/data/protocols/%s/`. Look at the ones marked '
         '"used by the server" first.' % (time.strftime('%Y-%m-%d %H:%M'), give), '']
    if res.get('partial'):
        L += ['**Partial result:** the decoding steps (protocol_read.json) could not be generated, so this version cannot be applied. '
              'Reason: `%s`. The message list below is still compared.' % res['partial'], '']
    L += ['| | Count |', '|---|---|']
    for key, name in (('added', 'Added messages'), ('deleted', 'Deleted messages'), ('uid', 'Changed id'),
                      ('fields', 'Changed fields'), ('write', 'Changed encoding (write)'), ('read', 'Changed read steps'),
                      ('enums', 'Changed enums (new or renumbered values)'), ('moved_types', 'Enum field types named differently (same on the wire)')):
        L.append('| %s | %s |' % (name, len(d[key]) if d.get(key) is not None else 'not compared'))
    L.append('| Fixed ambiguous fields | %d |' % len(fixed))
    L.append('| Remaining ambiguous fields | %d |' % len(left))
    if res.get('kept') or res.get('lost') or res.get('skipped'):
        L.append('| Classes not read, kept from the active protocol (unchecked) | %d |' % len(res.get('unchecked') or []))
        L.append('| Modules kept from the active protocol (not decoded, message unchanged) | %d |' % len(res.get('kept') or []))
        L.append('| Modules not decoded (message changed: fix by hand) | %d |' % len(res.get('lost') or []))
    L += ['', '## Deleted messages', ''] + (['- `%s`%s' % (short(k), mark(k)) for k in d['deleted']] or ['—'])
    L += ['', '## Changed id', ''] + (['- `%s`: %s -> %s%s' % (short(k), a, b, mark(k)) for k, a, b in d['uid']] or ['—'])
    L += ['', '## Changed fields', '']
    for k, add, rem, retyped, order in d['fields']:
        L.append('- `%s`%s: added %s; deleted %s%s%s' % (
            short(k), mark(k), ', '.join('%s %s' % f for f in add) or '—', ', '.join('%s %s' % f for f in rem) or '—',
            ''.join('; %s type %s -> %s' % (n, a, b) for n, a, b in retyped), '; order changed' if order else ''))
    if not d['fields']:
        L.append('—')
    L += ['', '## Changed encoding or read steps', '']
    L += ['- `%s`%s%s%s' % (short(k), ' (write)' if k in d['write'] else '', ' (read)' if k in (d['read'] or []) else '', mark(k))
          for k in sorted(set(d['write']) | set(d['read'] or []))] or ['—']
    L += ['', '## Changed enums', '']
    if d.get('enums') is None:
        L.append('Not compared: %s' % (res.get('enums') or 'no enum table'))
    else:
        for cls, f, en, add, rem, chg in d['enums']:
            L.append('- `%s.%s` (%s)%s: %s' % (short(cls), f, en, mark(cls), '; '.join(x for x in (
                'new ' + ', '.join('%s %s' % kv for kv in sorted(add.items(), key=lambda kv: kv[1])) if add else '',
                'removed ' + ', '.join('%s %s' % kv for kv in sorted(rem.items(), key=lambda kv: kv[1])) if rem else '',
                'renumbered ' + ', '.join('%s %s -> %s' % (k, a, b) for k, (a, b) in sorted(chg.items())) if chg else '') if x)))
        if not d['enums']:
            L.append('—')
    L += ['', '## Added messages', '', ', '.join('`%s`' % short(k) for k in d['added']) or '—']
    L += ['', '## Enum field types named differently (same enum, same wire format; the tools name nested types loosely)', '',
          ', '.join('`%s`' % short(k) for k, _ in d['moved_types']) or '—']
    L += ['', '## Ambiguous fields', '', 'Fixed (text/bool, same name in the field list): ' + (', '.join(fixed) or '—'), '',
          'Remaining (by hand with server/protocol.py FIXES; the conversion from the client\'s read() disassembly): ' + (', '.join(left) or '—'), '']
    if res.get('kept') or res.get('lost') or res.get('skipped'):
        L += ['## Not read or not decoded by the tools', '',
              'Not read, the active protocol\'s entry kept (unchecked: look at these first): ' + (', '.join(res.get('unchecked') or []) or '—'), '',
              'Decoding kept from the active protocol (message unchanged): ' + (', '.join(res.get('kept') or []) or '—'), '',
              'Message changed, no decoding (fix by hand before applying): ' + (', '.join(res.get('lost') or []) or '—'), '',
              'Skipped by the tools: ' + ('; '.join(res.get('skipped') or []) or '—'), '']
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'w', encoding='utf8', newline='\n').write('\n'.join(L))


def apply(give, log=print):
    """Makes the version folder active: the active files are backed up into their own version folder."""
    src = os.path.join(VDIR, give)
    if not all(os.path.exists(os.path.join(src, f)) for f in FILES):
        raise ToolError('no complete protocol files for %s in %s (generate them first)' % (give, src))
    cur = active_version()
    back = os.path.join(VDIR, cur)
    os.makedirs(back, exist_ok=True)
    for f in FILES:
        if not os.path.exists(os.path.join(back, f)):
            shutil.copy2(os.path.join(DATA, f), os.path.join(back, f))
    for f in FILES:
        shutil.copy2(os.path.join(src, f), os.path.join(DATA, f))
    os.makedirs(VDIR, exist_ok=True)
    open(VERSION, 'w', encoding='utf8').write(give + '\n')
    log('   active protocol: %s (previous %s backed up: %s)' % (give, cur, back))


def run(folder, do_apply=False, log=print, install=False):
    folder = os.path.abspath(folder)
    check_client(folder)
    deps.capstone(install, log)                  # before anything is written: a missing module is the most common failure
    give = re.sub(r'[^0-9A-Za-z._-]', '_', version_of(folder) or os.path.basename(os.path.normpath(folder)))   # the panel's activate takes only these
    out = os.path.join(VDIR, give)
    work = out + '.new'
    log('client %s -> %s' % (give, out))
    shutil.rmtree(work, ignore_errors=True)
    global SKIPPED
    SKIPPED = []
    try:
        res = generate(folder, work, log)
        unread = [m.group(1) for m in (re.match(r'not read: (\S+) \(', s) for s in SKIPPED) if m]
        res['kept'], res['lost'], res['unchecked'] = keep_unread(DATA, work, unread)
        fixed, left = normalize(work)
        res['skipped'] = list(SKIPPED)
        os.makedirs(out, exist_ok=True)
        for f in FILES + (ENUMS,):
            if os.path.exists(os.path.join(out, f)):
                os.remove(os.path.join(out, f))    # an older run's file must not stand next to this run's partial result
            if os.path.exists(os.path.join(work, f)):
                os.replace(os.path.join(work, f), os.path.join(out, f))
    finally:
        shutil.rmtree(work, ignore_errors=True)
    d = compare(DATA, out)
    new_e = _load(os.path.join(out, ENUMS))
    d['enums'] = None
    if new_e is not None:
        old_e, why = old_enums(folder, log)
        if old_e is not None:
            d['enums'] = enum_diff(old_e, new_e)
        else:
            res['enums'] = why
    rep = os.path.join(ROOT, 'docs', 'client', 'protocol_diff_%s.md' % give)
    write_report(give, d, fixed, left, server_names(), rep, res)
    summary = {k: len(v) for k, v in d.items() if v is not None}
    summary.update(duzeltilen=len(fixed), ambiguous=len(left), version=give, report=rep)
    if res.get('kept'):
        summary['kept'] = len(res['kept'])
    if res.get('unchecked'):
        summary['unchecked'] = len(res['unchecked'])
    if res.get('lost'):
        summary['lost'] = len(res['lost'])
    if res.get('partial'):
        summary['partial'] = 1
    log('   diff: %s' % json.dumps({k: v for k, v in summary.items() if k not in ('report', 'version')}, ensure_ascii=False))
    log('   report: %s' % rep)
    if res.get('partial'):
        raise ToolError('partial result, nothing to apply: ' + res['partial'])
    if do_apply:
        apply(give, log)
    return summary


def main():
    refund = next((a.split('=', 1)[1] for a in sys.argv[1:] if a.startswith(('--rollback=', '--activate='))), None)
    try:
        if refund:
            apply(refund)
            return
        folders = [a for a in sys.argv[1:] if not a.startswith('--')]
        if not folders:
            print(__doc__)
            sys.exit(1)
        run(folders[0], '--apply' in sys.argv, install='--install-deps' in sys.argv)
    except (ToolError, deps.MissingDependency) as e:
        print('ERROR: %s' % e, flush=True)
        sys.exit(1)
    except Exception as e:                       # anything else: the trace for the report, the reason on the last line
        import traceback
        traceback.print_exc(file=sys.stdout)
        print('ERROR: %s: %s' % (type(e).__name__, e), flush=True)
        sys.exit(1)


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8', line_buffering=True)     # the panel shows each line as it comes (a pipe is block-buffered)
    main()
