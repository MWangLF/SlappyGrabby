"""python -I run.py   (local Git + .NET 10 SDK, no restore or project build)."""
from pathlib import Path
import os
import re
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
GIT = shutil.which('git')
if not GIT:
    raise SystemExit('Git is required on PATH for the cross-version wire tests.')
VERSIONS = [
    ('Upstream1273', 'b6009f6'), ('OldUI1274', 'd8f7082'),
    ('Upstream1287', '447d81e'), ('Main1287', '8265d3a'),
    ('UI1275', 'd86812d'), ('NewUI', None),
]


def git(*args):
    return subprocess.check_output([GIT, '--no-lazy-fetch', '--no-optional-locks', '-C', ROOT, *args],
                                   encoding='utf-8-sig')


def source(rev, name):
    path = 'source/' + name + '.cs'
    return git('show', f'{rev}:{path}') if rev else (ROOT / path).read_text('utf-8-sig')


def one(text, pattern):
    matches = list(re.finditer(pattern, text, re.M | re.S))
    if len(matches) != 1:
        raise ValueError(f'Expected one match, found {len(matches)} for {pattern}')
    return matches[0]


# Supplemental source checks only. Compare sync message constructors and dispatch
# sites, not translated status text, local IPC JSON, or the contents of observers.
def network_surface(rev, hands):
    # Only string message types, not unrelated numeric timestamps named t.
    pattern = (r'(\bsync\??\.Send\s*\(|\bSendText\s*\(|\bsocket\.SendAsync\s*\('
               r'|\boutbox\.Enqueue\s*\(|\\"t\\"\s*:\s*\\")')
    if rev:
        lines = git('grep', '-h', '-E', pattern, rev, '--', 'source/*.cs').splitlines()
    else:
        lines = (line for file in (ROOT / 'source').glob('*.cs')
                 for line in file.read_text('utf-8-sig').splitlines())
    calls = sorted(line.strip() for line in lines if re.search(pattern, line)
                   and not line.lstrip().startswith(('Inbox.', '//')))
    if not any('sync.Send(' in call for call in calls) or not any('socket.SendAsync(' in call for call in calls):
        raise ValueError('Missing sync or WebSocket send sites')
    state = one(hands, r'^    private string HandsState\(\) \{.*?^    \}')[0]
    one(state, r'\.Append\(ClimaxSyncState\(\)\)')
    receive = one(hands, r'^    private void ReceiveState\(.*?^    \}')[0]
    one(receive, r'ReceiveClimaxSync\(remote, d\);')
    fields = re.findall(r'\\"(\w+)\\"\s*:', state)
    builders = re.findall(r'\b(\w+State)\(', state)
    return calls, fields, builders


def extract(name, rev, work):
    climax = source(rev, 'Climax')
    hands = source(rev, 'RemoteHands')
    # Copy whole members, including control flow, queue element types and the
    # receiver's actual initial values. Never splice out observer branches.
    members = [one(climax, rf'^    private readonly [^;\n]+ {q}\s*=\s*new\(\);')[0]
               for q in ('remoteClimaxes', 'climaxAsked')]
    fragment_fields = []
    for text, method in [(climax, 'ClimaxSyncState'), (source(rev, 'CumFlood'), 'FloodSyncState'),
                         (source(rev, 'CumPullOut'), 'HoleDripState')]:
        sender = one(text, rf'^    private string {method}\(\) => [^;]+;')[0]
        fragment_fields.extend(re.findall(r'\\"(\w+)\\"\s*:', sender))
        members.append(sender)
    members.append(one(climax, r'^    private void ReceiveClimaxSync\(.*?^    \}')[0])
    remote = one(hands, r'^    private sealed class RemotePlayer \{.*?^    \}')[0]
    counters = [one(remote, rf'^        public int {field}\b[^;\n]*;')[0]
                for field in ('ClimaxCount', 'ClimaxStarts')]
    send = one(hands, r'^    private void SendHands\(\) \{.*?^    \}')[0]
    envelope = one(send, r'sync\.Send\(([^;\n]+)\);')[1]
    template = (HERE / 'Fixture.cs').read_text('utf-8-sig')
    generated = (template.replace('class Fixture', 'class ' + name)
                 .replace('// COUNTERS', '\n'.join(counters))
                 .replace('// MEMBERS', '\n'.join(members))
                 .replace('/* ENVELOPE */', envelope))
    (work / (name + '.cs')).write_text(generated, encoding='utf-8')
    print(f'{name}: {rev or "worktree"}  {members[0].strip()}', flush=True)
    return (*network_surface(rev, hands), fragment_fields)


def newest(parent):
    return max((p for p in parent.glob('10.0.*') if re.fullmatch(r'10\.0\.\d+', p.name)),
               key=lambda p: int(p.name.split('.')[-1]))


def run(work):
    os.environ.update(TEMP=str(work), TMP=str(work), DOTNET_CLI_HOME=str(work),
                      DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1',
                      DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', GIT_TERMINAL_PROMPT='0',
                      GIT_ALLOW_PROTOCOL='')
    baseline = None
    for name, rev in VERSIONS:
        surface = extract(name, rev, work)
        if baseline is None:
            baseline = surface
        labels = ('sync sends', 'HandsState fields', 'state builders', 'ClimaxSyncState fragment fields')
        for label, before, after in zip(labels, baseline, surface, strict=True):
            if before != after:
                raise ValueError(f'{name}: {label} differ from upstream, review the wire format')
    print('PASS: sync send sites, HandsState keys/builders and cl/cx wiring', flush=True)
    dotnet = Path(shutil.which('dotnet')).resolve()
    compiler = newest(dotnet.parent / 'sdk') / 'Roslyn/bincore/csc.dll'
    refs = newest(dotnet.parent / 'packs/Microsoft.NETCore.App.Ref') / 'ref/net10.0'
    (work / 'refs.rsp').write_text(''.join(f'/reference:"{p}"\n' for p in sorted(refs.glob('*.dll'))),
                                   encoding='utf-8')
    subprocess.run([dotnet, compiler, '/noconfig', '/nologo', '/nostdlib+', '/nullable:enable',
                    '/warnaserror+', '@refs.rsp', '/out:Wire.dll', HERE / 'Program.cs',
                    *(name + '.cs' for name, _ in VERSIONS)], cwd=work, check=True)
    (work / 'Wire.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}',
        encoding='utf-8')
    subprocess.run([dotnet, work / 'Wire.dll'], cwd=work, check=True)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as directory:
        run(Path(directory))
