"""Protocol adaptation to a new client from the panel (roadmap "Ongoing work" > Preparing for the client update): the tool
tools/il2cpp/protocol_update.py runs in a separate process (python -I); the panel shows the progress lines, the diff summary and the path of the report.
"Apply" makes the protocol in the version folder active (the active files are backed up); when the game server is restarted it
runs with the new protocol. Only one job at a time.

The whole output of each run also goes to logs/protocol_tool.log (2026-12-20: Adapt failed for 1.1.120 and 1.1.121 with only "exit 1";
the lines were lost with the panel window). The tool installs its disassembler module into tools/il2cpp/_deps itself when it is missing
(--install-deps); a failed run's reason is its last line "ERROR: ...", shown in the error text."""
import json, os, re, subprocess, threading, time

from lang import t as _


class Adapter:
    def __init__(self, root, python, log=print, no_window=0, logs=None):
        self.root, self.python, self.log, self.no_window = root, python, log, no_window
        self.tool = os.path.join(root, 'tools', 'il2cpp', 'protocol_update.py')
        self.log_file = os.path.join(logs, 'protocol_tool.log') if logs else None
        self.lock = threading.Lock()
        self.d = {'running': False, 'lines': [], 'summary': None, 'error': None, 'start': None, 'end_time': None, 'is': None,
                  'log': self.log_file}

    def state(self):
        with self.lock:
            return json.loads(json.dumps(self.d))

    def _start(self, kind, args):
        with self.lock:
            if self.d['running']:
                raise RuntimeError(_('The protocol tool is already running.'))
            self.d = {'running': True, 'lines': [], 'summary': None, 'error': None, 'start': time.time(), 'end_time': None,
                      'is': kind, 'log': self.log_file}
        threading.Thread(target=self._run, args=(args,), daemon=True).start()
        return self.state()

    def generate(self, folder):
        if not folder or not os.path.isdir(folder):
            raise RuntimeError(_('No client folder.'))
        return self._start('produce', [folder, '--install-deps'])

    def activate(self, version):
        if not version or not re.match(r'^[0-9A-Za-z._-]+$', version):
            raise RuntimeError(_('Invalid version.'))
        return self._start('apply', ['--activate=' + version])

    def _write(self, fh, line):
        if fh:
            try:
                fh.write(line + '\n')
                fh.flush()
            except OSError:
                pass

    def _run(self, args):
        fh, reason = None, None
        try:
            if self.log_file:
                try:
                    os.makedirs(os.path.dirname(self.log_file), exist_ok=True)
                    fh = open(self.log_file, 'a', encoding='utf8')
                except OSError:
                    fh = None
            cmd = [self.python, '-I', '-X', 'utf8', self.tool] + args
            self._write(fh, '\n==== %s %s' % (time.strftime('%Y-%m-%d %H:%M:%S'), ' '.join(cmd)))
            p = subprocess.Popen(cmd, cwd=self.root, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL,
                                 text=True, encoding='utf8', errors='replace', creationflags=self.no_window)
            for line in p.stdout:
                line = line.rstrip()
                self._write(fh, line)
                with self.lock:
                    self.d['lines'] = (self.d['lines'] + [line])[-80:]
                if line.startswith('ERROR: '):
                    reason = line[7:].strip()
                m = re.search(r'diff: (\{.*\})', line)
                if m:
                    try:
                        got = json.loads(m.group(1))
                    except ValueError:
                        got = {}
                    with self.lock:
                        self.d['summary'] = dict(self.d['summary'] or {}, **got)
                m = re.search(r'report: (.+)$', line)
                if m:
                    with self.lock:
                        self.d['summary'] = dict(self.d['summary'] or {}, report=m.group(1).strip())
                m = re.search(r'^client (\S+) ->', line)
                if m:
                    with self.lock:
                        self.d['summary'] = dict(self.d['summary'] or {}, version=m.group(1))
            code = p.wait()
            self._write(fh, '==== exit %d' % code)
            if code:
                with self.lock:
                    self.d['error'] = _('The protocol tool failed: %s', reason) if reason else \
                        _('The tool failed (exit %d); see the last lines.', code)
        except Exception as e:
            self._write(fh, '==== %r' % e)
            with self.lock:
                self.d['error'] = repr(e)
        finally:
            if fh:
                fh.close()
            with self.lock:
                self.d['running'], self.d['end_time'] = False, time.time()
            self.log('protocol tool finished: %s' % (self.d['error'] or 'done'))
