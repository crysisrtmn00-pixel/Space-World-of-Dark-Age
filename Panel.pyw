"""OpenOrbit local server panel: double-click to start (no console window). The game, settings and saves are managed here.

The panel opens in a local window; the first launch runs a setup wizard (language, game folder, first pilot, game settings). PLAY
starts the servers and opens the game. Linux and macOS: python3 "OpenOrbit Panel.pyw" (the game runs under Wine or Proton). Details:
README.md, server/panel/panel.py.
"""
import os
import runpy
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
PANEL = os.path.join(HERE, 'server', 'panel', 'panel.py')


def own_console():
    """Windows: the console window this process got for itself -> its handle, else 0. A .pyw opened with python.exe instead of
    pythonw.exe (an "Open with" choice) gets a console window of its own, titled "C:\\...\\python.exe", over the panel window (user
    report 2026-12-09). A console shared with anything but the py launcher is a terminal the panel was started from: it stays."""
    import ctypes
    from ctypes import wintypes
    k32 = ctypes.WinDLL('kernel32')
    k32.GetConsoleWindow.restype = wintypes.HWND
    k32.OpenProcess.restype = wintypes.HANDLE
    k32.OpenProcess.argtypes = (wintypes.DWORD, wintypes.BOOL, wintypes.DWORD)
    k32.QueryFullProcessImageNameW.argtypes = (wintypes.HANDLE, wintypes.DWORD, wintypes.LPWSTR, ctypes.POINTER(wintypes.DWORD))
    k32.CloseHandle.argtypes = (wintypes.HANDLE,)
    hwnd = k32.GetConsoleWindow()
    pids = (wintypes.DWORD * 16)()
    n = k32.GetConsoleProcessList(pids, 16) if hwnd else 0
    if not 0 < n <= 16:
        return 0
    for pid in pids[:n]:
        if pid == os.getpid():
            continue
        h = k32.OpenProcess(0x1000, False, pid)                 # PROCESS_QUERY_LIMITED_INFORMATION
        if not h:
            return 0
        try:
            buf, size = ctypes.create_unicode_buffer(1024), wintypes.DWORD(1024)
            ok = k32.QueryFullProcessImageNameW(h, 0, buf, ctypes.byref(size))
        finally:
            k32.CloseHandle(h)
        if not ok or os.path.basename(buf.value).lower() not in ('py.exe', 'pyw.exe'):
            return 0
    return hwnd


def leave_console():
    """Hide the panel's own console window at once and go on in pythonw.exe (as the desktop shortcut starts the panel); without a
    pythonw.exe the panel stays in this process with its console hidden."""
    try:
        hwnd = own_console()
    except Exception:
        return
    if not hwnd:
        return
    import ctypes
    from ctypes import wintypes
    user32 = ctypes.WinDLL('user32')
    user32.ShowWindow.argtypes = (wintypes.HWND, ctypes.c_int)
    user32.ShowWindow(hwnd, 0)                                  # SW_HIDE
    quiet = os.path.join(os.path.dirname(sys.executable), 'pythonw.exe')
    if not os.path.isfile(quiet):
        return
    import subprocess
    try:
        subprocess.Popen([quiet, os.path.abspath(__file__)] + sys.argv[1:], close_fds=True)
    except OSError:
        return
    raise SystemExit(0)

if sys.version_info < (3, 10):
    v = sys.version.split()[0]
    try:                                        # this copy's name (server/panel/build.json, 2026-12-13)
        import json
        with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'server', 'panel', 'build.json'), encoding='utf8') as fh:
            name = str(json.load(fh).get('name') or '').strip()[:60] or 'OpenOrbit'
    except Exception:
        name = 'OpenOrbit'
    msg = ('%s Panel için Python 3.10 ya da daha yenisi gerekir.\nBu Python: %s\n\n'
           '%s Panel needs Python 3.10 or newer.\nThis Python: %s' % (name, v, name, v))
    if os.name == 'nt':
        import ctypes
        ctypes.windll.user32.MessageBoxW(0, msg, name + ' Panel', 0x10)
    else:                                       # Linux / macOS: started from a terminal (python3 "OpenOrbit Panel.pyw")
        print(msg, file=sys.stderr)
    sys.exit(1)
if os.name == 'nt':
    leave_console()
sys.argv = [PANEL] + sys.argv[1:]
runpy.run_path(PANEL, run_name='__main__')
