"""Third-party module of the protocol tool: capstone (the x86 disassembler that protocol.py and read_spec.py read the client's code with).

Where it is looked for, in order: the Python's own site-packages, the project's tools/il2cpp/_deps folder (pip --target; git-ignored),
the user's site-packages (pip --user; python -I leaves it out of sys.path). With install=True (the panel's "Adapt the new client"
passes --install-deps) a missing capstone is installed into _deps with pip, once.

Why (2026-12-20): the panel's Adapt failed with exit 1 for 1.1.120 and 1.1.121 while every console run worked. capstone had been
installed with pip --user from inside a sandboxed app whose AppData writes Windows redirects into the app's own folder (MSIX
file-system virtualization), so only that app's processes saw it; the panel, started from the desktop, got "No module named
'capstone'". A project-local install is seen by every process.
"""
import os, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
DEPS = os.path.join(HERE, '_deps')
SPEC = 'capstone>=5.0.1,<6'          # the op_str text the tools parse is capstone 5's
NO_WINDOW = 0x08000000 if os.name == 'nt' else 0


class MissingDependency(RuntimeError):
    pass


def _try():
    try:
        import capstone
        return capstone
    except ImportError:
        return None
    except OSError:                  # the module is there but its native library does not load
        return None


def _add(path):
    if path and os.path.isdir(path) and path not in sys.path:
        sys.path.append(path)
        return True
    return False


def _user_site():
    try:
        import site
        return site.getusersitepackages()
    except Exception:
        return None


def hint():
    return ('install it once with: "%s" -m pip install --target "%s" "%s"' % (sys.executable, DEPS, SPEC))


def capstone(install=False, log=print):
    """The capstone module (raises MissingDependency with a readable message if it cannot be found or installed)."""
    cs = _try()
    if cs:
        return cs
    for p in (DEPS, _user_site()):
        if _add(p):
            cs = _try()
            if cs:
                return cs
    if not install:
        raise MissingDependency("The Python module 'capstone' (x86 disassembler) is missing; " + hint())
    log('   installing the Python module capstone into %s (once) ...' % DEPS)
    os.makedirs(DEPS, exist_ok=True)
    cmd = [sys.executable, '-m', 'pip', 'install', '--disable-pip-version-check', '--no-input', '--no-warn-script-location',
           '--upgrade', '--target', DEPS, SPEC]
    try:
        r = subprocess.run(cmd, capture_output=True, text=True, encoding='utf8', errors='replace', timeout=600,
                           stdin=subprocess.DEVNULL, creationflags=NO_WINDOW)
    except (OSError, subprocess.SubprocessError) as e:
        raise MissingDependency("Could not run pip to install 'capstone' (%s); %s" % (e, hint()))
    out = (r.stdout or '') + (r.stderr or '')
    if r.returncode:
        last = [s for s in out.strip().splitlines() if s.strip()][-3:]
        why = 'pip is not available in this Python' if 'No module named pip' in out else ' / '.join(last) or 'exit %d' % r.returncode
        raise MissingDependency("Installing 'capstone' failed (%s); check the internet connection or %s" % (why, hint()))
    _add(DEPS)
    import importlib
    importlib.invalidate_caches()
    cs = _try()
    if not cs:
        raise MissingDependency("'capstone' was installed into %s but does not load; %s" % (DEPS, hint()))
    log('   capstone %s ready' % getattr(cs, '__version__', '?'))
    return cs


if __name__ == '__main__':          # python -I tools/il2cpp/deps.py [--install]: check (and install)
    sys.stdout.reconfigure(encoding='utf-8')
    try:
        m = capstone('--install' in sys.argv)
        print('capstone', getattr(m, '__version__', '?'), os.path.dirname(m.__file__))
    except MissingDependency as e:
        print('ERROR:', e)
        sys.exit(1)
