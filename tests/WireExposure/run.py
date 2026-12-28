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
    ('UI1275', 'd86812d'), ('UI1288', '71d8995'),
    ('Upstream1297', '867536e'), ('Main1297', '39d02ab'), ('UI1298', 'a60dae3'),
    ('Main1356', '103b0ac'), ('NewUI', None),
]
WIRE1356 = {'Main1356', 'NewUI'}
WIRE1297 = {'Upstream1297', 'Main1297', 'UI1298'} | WIRE1356
EXPOSURE = {'UI1275', 'UI1288', 'UI1298', 'NewUI'}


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
def network_surface(rev, hands, modern):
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
    state = one(hands, r'^    private (?:string|StringBuilder) HandsState\(\) \{.*?^    \}')[0]
    one(state, r'\.Append\(ClimaxSyncState\(\)\)')
    receive = one(hands, r'^    private void ReceiveState\(.*?^    \}')[0]
    one(receive, r'ReceiveClimaxSync\(remote, d\);')
    fields = re.findall(r'\\"(\w+)\\"\s*:', state)
    builders = re.findall(r'\b(\w+State)\(', state)
    # Keep the 1273 comparison exact except for the single native insertion.
    if modern:
        one(state, r'\.Append\(PenisSoftState\(\)\)\.Append\(LipsState\(\)\)\.Append\(CleanSyncState\(\)\)')
        builders.remove('LipsState')
    for method in ('Carry', 'HoldNudge', 'HandConsent', 'PenisSoft'):
        one(state, rf'\.Append\({method}State\(\)\)')
    for method in ('Dps', 'Jiggle', 'DpsSpeed', 'CumStyle'):
        one(state, rf'\.Append\({method}State\(\)\)')
    expected = (['Jiggle', 'DpsSpeed', 'ClimaxSync', 'CumStyle', 'PenisSoft'] +
                (['Lips'] if modern else []) + ['Dps', 'Carry', 'HoldNudge', 'HandConsent'])
    actual = re.findall(r'\bReceive(Jiggle|DpsSpeed|ClimaxSync|CumStyle|PenisSoft|Lips|Dps|Carry|HoldNudge|HandConsent)\(remote, d\);', receive)
    if actual != expected:
        raise ValueError(f'{rev or "worktree"}: unexpected ReceiveState dispatch {actual}')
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
    receive_climax = one(climax, r'^    private void ReceiveClimaxSync\(.*?^    \}')[0]
    members.append(receive_climax)
    if name == 'NewUI':
        fluid = source(rev, 'FluidSync')
        members.append(one(fluid, r'^    private string FluidSyncState\(\) \{.*?^    \}')[0])
        members.append(one(fluid, r'^    private void ReceiveFluidSync\(.*?^    \}')[0])
    modern = name in WIRE1297
    current = name in WIRE1356
    if current:
        one(receive_climax, r'ReceiveCumAim\(remote, d\);\s+ReceiveCumGroup\(remote, d\);')
        one(climax, r'\(SelfLalafell \? string.Empty : CumAimState\(\)\) \+ CumGroupState\(\)(?: \+ SoloSeqState\(\) \+ ReceiverState\(\))?;')
        aim = source(rev, 'CumAim')
        members.append(one(aim, r'^    private string CumAimState\(\) => [^;]+;')[0])
        members.append(one(aim, r'^    private static void ReceiveCumAim\(.*?^    \}')[0])
    dps = source(rev, 'Dps')
    style = source(rev, 'CumStyle')
    for text, pattern in [
        (dps, r'^public sealed class DpsHole \{.*?^\}'),
        (dps, r'^    private sealed class DpsSide \{.*?^    \}'),
        (hands, r'^    private static string F\(float v\) => [^;]+;'),
        (hands, r'^    private static float\? Finite\(JsonElement v\) =>[^;]+;'),
        (hands, r'^    private static Vector3\? Vec\(.*?^    \}'),
        (style, r'^    private sealed record CumStyle\([^;]+;'),
        (style, r'^    private CumStyle MyCumStyle\(\) => [^;]+;'),
        (style, r'^    private const float CumGlow = [^;]+;'),
    ]:
        members.append(one(text, pattern)[0])
    carry = source(rev, 'Carry')
    members.append(one(carry, r'^    private const int CarryMost = \d+;')[0])
    members.append(one(carry, r'^    private sealed class CarrySide \{.*?^    \}')[0])
    if 'ClampCarryAdjustment(' in carry:
        members.append(one(carry, r'^    private static Vector3 ClampCarryAdjustment\([^;]+;')[0])
    codecs = [(carry, 'Carry'), (source(rev, 'HoldHandsWindow'), 'HoldNudge'),
              (source(rev, 'HandConsent'), 'HandConsent'), (source(rev, 'PenisSoft'), 'PenisSoft')]
    if modern:
        codecs.append((source(rev, 'Kiss'), 'Lips'))
    codecs.extend([(dps, 'Dps'), (source(rev, 'Jiggle'), 'Jiggle'), (style, 'CumStyle'),
                   (source(rev, 'DpsSpeed'), 'DpsSpeed')])
    if current:
        codecs.append((source(rev, 'CumGroup'), 'CumGroup'))
    for text, method in codecs:
        body = r'=> [^;]+;' if method in ('PenisSoft', 'Lips', 'DpsSpeed') else r'\{.*?^    \}'
        members.append(one(text, rf'^    private string {method}State\(\) {body}')[0])
        members.append(one(text, rf'^    private (?:static )?void Receive{method}\(.*?^    \}}')[0])
    remote = one(hands, r'^    private sealed class RemotePlayer \{.*?^    \}')[0]
    fields = ['ClimaxCount', 'ClimaxStarts', 'Carry', 'HoldNudges', 'HoldNudgeAt', 'AcceptsMe',
              'AlwaysMe', 'AsksHands', 'PenisSwing', 'Balls', 'PenisPhysicsOn', 'PenisSoftNow',
              'PenisHeldSoft', 'PenisHardCount', 'PenisSoft', 'CumStyle', 'Dps', 'DpsSpeed',
              'DpsSpeedSeq', 'DpsSpeedSeqSeen', 'Jiggle', 'JiggleStyle', 'MouthOpens', 'MouthJaw',
              'Throat', 'ThroatDepth', 'Bj', 'Oral', 'Holes', 'Gapes', 'BellyFill', 'BellyDepth']
    if current:
        fields.extend(['ClimaxAim', 'CumGroup', 'Tits'])
    if name == 'NewUI':
        fields.append('LickGap')
        fields.append('DpsSpeedChangedAt')
        fields.append('PickTimes')
    if modern:
        fields.append('LipsOffset')
    declarations = [one(remote, rf'^        public [^;\n]+ {field}\b[^;\n]*;')[0] for field in fields]
    if name == 'NewUI':
        declarations.append(one(remote, r'^        public double PickedAt\(.*?^        \}')[0])
    send = one(hands, r'^    private void SendHands\(\) \{.*?^    \}')[0]
    envelope = one(send, r'sync\.Send\(([^;\n]+)\);')[1]
    template = (HERE / 'Fixture.cs').read_text('utf-8-sig')
    defines = ('#define WIRE1297\n' if modern else '') + ('#define EXPOSURE\n' if name in EXPOSURE else '')
    if current:
        defines += '#define WIRE1356\n'
    if name == 'NewUI':
        defines += '#define WIRE1464\n'
    generated = (defines + template.replace('class Fixture', 'class ' + name)
                 .replace('// FIELDS', '\n'.join(declarations))
                 .replace('// MEMBERS', '\n'.join(members))
                 .replace('/* ENVELOPE */', envelope))
    (work / (name + '.cs')).write_text(generated, encoding='utf-8')
    print(f'{name}: {rev or "worktree"}  {members[0].strip()}', flush=True)
    return (*network_surface(rev, hands, modern), fragment_fields)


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
            if name == 'NewUI':
                # Upstream 0.1.1385 adds fa/RateState; 0.1.1606 adds td+g/pk/pt and RemoteToyState/CageState;
                # 0.1.1610 renames GrabTwist field gt -> gtw to avoid colliding with GrabTits' gt;
                # 0.1.1660 adds IdleFaceState/KeptSyncSaysState and appends kept-cum page inside SendHands();
                # 0.1.1716 also appends duoSent stamp inside SendHands().
                if label == 'sync sends':
                    paged = 'sync.Send("{\\"t\\":\\"state\\",\\"d\\":" + (page.Length + stamp.Length > 0 ? state[..^1] + stamp + page + "}" : state) + "}");'
                    plain = 'sync.Send("{\\"t\\":\\"state\\",\\"d\\":" + state + "}");'
                    if paged not in after:
                        raise ValueError('NewUI missing 0.1.1716 paged/stamped SendHands call')
                    after = sorted(plain if c == paged else c for c in after)
                elif label == 'HandsState fields':
                    # Remove exact upstream insertions: (g, td) after chain g, fa after fg, (pk, pt) after gh.
                    trimmed = list(after)
                    for seq in (['g', 'td'], ['fa'], ['pk', 'pt']):
                        pos = next((i for i in range(len(trimmed) - len(seq) + 1) if trimmed[i:i + len(seq)] == seq), -1)
                        if pos < 0:
                            raise ValueError(f'NewUI missing {seq} hand field(s)')
                        del trimmed[pos:pos + len(seq)]
                    if 'gtw' not in trimmed or 'gt' in trimmed:
                        raise ValueError('NewUI expected GrabTwist key gtw (not gt)')
                    trimmed[trimmed.index('gtw')] = 'gt'
                    after = trimmed
                elif label == 'state builders':
                    expected_builders = (
                        'LooseSpotState', 'StatusState', 'AnimState', 'TipsyState', 'PassOutState', 'LeanState', 'StanceState', 'LegsState',
                        'RateState', 'RemoteToyState', 'CageState', 'IdleFaceState', 'KeptSyncSaysState', 'ToyboxState', 'RpState',
                    )
                    for builder in expected_builders:
                        if builder not in after:
                            raise ValueError(f'NewUI missing {builder} builder')
                    after = [b for b in after if b not in expected_builders]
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
                    ROOT / 'source/JsonNumbers.cs',
                    *(name + '.cs' for name, _ in VERSIONS)], cwd=work, check=True)
    (work / 'Wire.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}',
        encoding='utf-8')
    subprocess.run([dotnet, work / 'Wire.dll'], cwd=work, check=True)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as directory:
        run(Path(directory))
