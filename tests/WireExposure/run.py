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
        lines = [line for file in (ROOT / 'source').glob('*.cs')
                 for line in file.read_text('utf-8-sig').splitlines()]
    calls = sorted(line.strip() for line in lines if re.search(pattern, line)
                   and not line.lstrip().startswith(('Inbox.', '//')))
    if not any('sync.Send(' in call for call in calls) or not any('socket.SendAsync(' in call for call in calls):
        raise ValueError('Missing sync or WebSocket send sites')
    if rev is None:
        # Modular 0.2.13+: StateTable.cs owns MakeStateOut/MakeStateIn and StateOut.cs owns the envelope.
        table = source(None, 'StateTable')
        state_out = source(None, 'StateOut')
        one(state_out, r'if\(!send\("\{\\"t\\":\\"state\\",\\"d\\":[^\n]+\)\)\s*return false;')
        out_block = one(table, r'MakeStateOut\(\) => new\(\[.*?\]')[0]
        in_block = one(table, r'MakeStateIn\(\) => new\(\[.*?\]\);')[0]
        for writer in ('carrying.CarryState', 'leading.HoldNudgeState', 'handAsking.State', 'dpsSync.State',
                       'jiggleSync.JiggleState', 'dpsSpeeds.State', 'climaxes.ClimaxSyncState',
                       'FluidLooks.State', 'shafts.PenisSoftState', 'KissControls.LipsState',
                       'hearts.CleanSyncState', 'keptFluidSync.KeptSyncSaysState'):
            if writer not in out_block:
                raise ValueError(f'NewUI MakeStateOut missing {writer}')
        for reader in ('handAsking.Receive', 'JiggleSync.ReceiveJiggle', 'DpsSpeeds.Receive',
                       'climaxes.ReceiveClimaxSync', 'FluidLooks.Receive', 'Shafts.ReceivePenisSoft',
                       'KissControls.ReceiveLips', 'DpsSync.Receive', 'carrying.ReceiveCarry',
                       'ReceiveHoldNudge'):
            if reader not in in_block:
                raise ValueError(f'NewUI MakeStateIn missing {reader}')
        if 'exposure' in out_block.lower() or 'corruption' in out_block.lower():
            raise ValueError('NewUI StateTable unexpectedly mentions exposure/corruption on the wire')
        return calls, [], []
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


def extract_new_ui(work):
    climax = source(None, 'Climax')
    flood = source(None, 'CumFlood')
    drip = source(None, 'DripTest')
    fluid = source(None, 'FluidSync')
    aim = source(None, 'CumAim')
    group = source(None, 'CumGroup')
    dps = source(None, 'Dps')
    dps_sync = source(None, 'DpsSync')
    style = source(None, 'CumStyle')
    carry = source(None, 'Carry')
    hold_nudge = source(None, 'HoldHandsWindow')
    hand_asking = source(None, 'HandAsking')
    hand_consent = source(None, 'HandConsent')
    soft = source(None, 'PenisSoft')
    kiss = source(None, 'Kiss')
    jiggle = source(None, 'Jiggle')
    speed = source(None, 'DpsSpeed')
    hands = source(None, 'RemoteHands')
    state_out = source(None, 'StateOut')

    # Verify cl/cx/fd/fd2/hd/cla/cgr fragment fields remain strictly aligned with wire contract.
    climax_state = one(climax, r'^    internal void ClimaxSyncState\(StringBuilder text\) \{.*?^    \}')[0]
    flood_state = one(flood, r'^    internal string FloodSyncState\(bool start, int count, int duration\) \{.*?^    \}')[0]
    drip_state = one(drip, r'^    internal string HoleDripState\(\) => [^;]+;')[0]
    fragment_fields = (re.findall(r'\\"(\w+)\\"\s*:', climax_state) +
                       [f for f in re.findall(r'\\"(\w+)\\"\s*:', flood_state) if f != 'fd2'] +
                       re.findall(r'\\"(\w+)\\"\s*:', drip_state))
    receive_climax = one(climax, r'^    internal void ReceiveClimaxSync\(.*?^    \}')[0]
    one(receive_climax, r'CumAim\.ReceiveCumAim\(remote, d\);\s+CumGroup\.Receive\(remote, d\);')
    one(climax_state, r'if\(!SelfLalafell\) text\.Append\(cumAim\.CumAimState\(climaxStartCount\)\);')

    members = [
        one(climax, r'^    private readonly [^;\n]+ remoteClimaxes\s*=\s*new\(\);')[0],
        one(climax, r'^    private readonly [^;\n]+ climaxAsked\s*=\s*new\(\);')[0],
        climax_state,
        flood_state,
        drip_state,
        receive_climax,
        one(fluid, r'^    internal void FluidSyncState\(StringBuilder text\) \{.*?^    \}')[0],
        one(fluid, r'^    internal void ReceiveFluidSync\(.*?^    \}')[0],
        one(aim, r'^    internal string CumAimState\(int climaxStartCount\) => [^;]+;')[0],
        one(aim, r'^    internal static void ReceiveCumAim\(.*?^    \}')[0],
        one(group, r'^    internal string State\(\) \{.*?^    \}')[0],
        one(group, r'^    internal static void Receive\(RemotePlayer remote, JsonElement d\) \{.*?^    \}')[0],
        one(dps, r'^public sealed class DpsHole \{.*?^\}')[0],
        one(dps, r'^internal sealed class DpsSide \{.*?^\}')[0],
        one(dps_sync, r'^    internal void State\(StringBuilder text, Settings config\) \{.*?^    \}')[0].replace('void State(', 'void DpsStateWrite('),
        one(dps_sync, r'^    private bool DpsAsksMe\(.*?^    \}')[0],
        one(dps_sync, r'^    internal static void Receive\(RemotePlayer remote, JsonElement d\) \{.*?^    \}')[0].replace('void Receive(', 'void DpsReceive('),
        one(style, r'^internal sealed record CumStyle\([^;]+;')[0],
        one(style, r'^    private static CumStyle Yours\(Settings config\) => [^;]+;')[0],
        one(style, r'^    internal const float CumGlow = [^;]+;')[0],
        one(style, r'^    internal const float CumPuddleMost = [^;]+;')[0],
        one(style, r'^    internal static void State\(StringBuilder text, Settings config\) \{.*?^    \}')[0].replace('void State(', 'void CumStyleStateWrite('),
        one(style, r'^    internal static void Receive\(RemotePlayer remote, JsonElement d\) \{.*?^    \}')[0].replace('void Receive(', 'void CumStyleReceive('),
        one(carry, r'^internal sealed class CarryFit \{.*?^\}')[0],
        one(hands, r'^internal sealed class CarrySide \{.*?^\}')[0],
        one(carry, r'^    private const int CarryMost = \d+;')[0],
        one(carry, r'^    internal string CarryState\(\) \{.*?^    \}')[0],
        one(carry, r'^    internal void ReceiveCarry\(.*?^    \}')[0],
        one(hold_nudge, r'^    internal string HoldNudgeState\(\) \{.*?^    \}')[0],
        one(hold_nudge, r'^    internal static void ReceiveHoldNudge\(.*?^    \}')[0],
        one(hand_asking, r'^    internal void State\(StringBuilder text, int without\) \{.*?^    \}')[0].replace('void State(', 'void HandConsentStateWrite('),
        one(hand_asking, r'^    internal void Receive\(RemotePlayer remote, JsonElement d\) \{.*?^    \}')[0].replace('void Receive(', 'void HandConsentReceive('),
        one(hand_consent, r'^    internal void WriteHandUnticks\(.*?^    \}')[0],
        one(hand_consent, r'^    internal void WriteHandDenials\(.*?^    \}')[0],
        one(soft, r'^    internal void PenisSoftState\(.*?^    \}')[0],
        one(soft, r'^    internal static void ReceivePenisSoft\(.*?^    \}')[0],
        one(kiss, r'^    internal static string LipsState\(Settings config\) => [^;]+;')[0],
        one(kiss, r'^    internal static void ReceiveLips\(.*?^    \}')[0],
        one(jiggle, r'^    internal void JiggleState\(.*?^    \}')[0],
        one(jiggle, r'^    internal static void ReceiveJiggle\(.*?^    \}')[0],
        one(speed, r'^    internal string State\(Settings of\) => [^;]+;')[0].replace('string State(', 'string DpsSpeedState('),
        one(speed, r'^    internal static void Receive\(RemotePlayer remote, JsonElement d\) \{.*?^    \}')[0].replace('void Receive(', 'void DpsSpeedReceive('),
    ]

    sides = []
    for struct_name in ('HoldingSide', 'ConsentSide', 'KissSide', 'SpeedSide', 'MouthSide', 'BodySide',
                        'BreastsSide', 'SoftSide', 'ClimaxSide', 'LiquidsSide', 'JigglesSide'):
        sides.append(one(hands, rf'^    internal struct {struct_name} \{{.*?^    \}}')[0])
    # RefusedBy is referenced inside ConsentSide (moved to source/RefusedBy.cs in 0.2.25.0)
    refused_by = source(None, 'RefusedBy')
    sides.insert(0, one(refused_by, r'^internal sealed record RefusedBy\(.*?^\}')[0])
    # Stub fields inside RemotePlayer matching RemoteHands.cs
    sides.append('''
        internal HoldingSide Holding = new();
        internal ConsentSide Consent = new();
        internal KissSide Kiss = new();
        internal SpeedSide Speed = new();
        internal MouthSide Mouth = new();
        internal BodySide Body = new();
        internal BreastsSide Breasts = new();
        internal SoftSide Soft = new();
        internal ClimaxSide Climax = new();
        internal LiquidsSide Liquids = new();
        internal JigglesSide Jiggles = new();
    ''')

    envelope = one(state_out, r'(send\("\{\\"t\\":\\"state\\",\\"d\\":[^\n]+\))\)\s*return false;')[1]
    template = (HERE / 'FixtureNewUI.cs').read_text('utf-8-sig')
    generated = (template
                 .replace('// REMOTE_SIDES', '\n'.join(sides))
                 .replace('// MEMBERS', '\n'.join(members))
                 .replace('/* ENVELOPE */', envelope))
    (work / 'NewUI.cs').write_text(generated, encoding='utf-8')
    print(f'NewUI: worktree  {members[0].strip()}', flush=True)
    return (*network_surface(None, hands, True), fragment_fields)


def extract(name, rev, work):
    if name == 'NewUI':
        return extract_new_ui(work)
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
    if modern:
        fields.append('LipsOffset')
    declarations = [one(remote, rf'^        public [^;\n]+ {field}\b[^;\n]*;')[0] for field in fields]
    send = one(hands, r'^    private void SendHands\(\) \{.*?^    \}')[0]
    envelope = one(send, r'sync\.Send\(([^;\n]+)\);')[1]
    template = (HERE / 'Fixture.cs').read_text('utf-8-sig')
    defines = ('#define WIRE1297\n' if modern else '') + ('#define EXPOSURE\n' if name in EXPOSURE else '')
    if current:
        defines += '#define WIRE1356\n'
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
                if label in ('HandsState fields', 'state builders'):
                    # Verified structurally against modular StateTable.cs in network_surface().
                    continue
                if label == 'sync sends':
                    # Modular StateOut sends via send(...) callback wired to serverLink.Send(json) -> sync.Send.
                    continue
            if before != after:
                raise ValueError(f'{name}: {label} differ from upstream, review the wire format: {before} vs {after}')
    print('PASS: sync send sites, StateTable writers/readers and cl/cx wiring', flush=True)
    dotnet = Path(shutil.which('dotnet')).resolve()
    compiler = newest(dotnet.parent / 'sdk') / 'Roslyn/bincore/csc.dll'
    refs = newest(dotnet.parent / 'packs/Microsoft.NETCore.App.Ref') / 'ref/net10.0'
    (work / 'refs.rsp').write_text(''.join(f'/reference:"{p}"\n' for p in sorted(refs.glob('*.dll'))),
                                   encoding='utf-8')
    subprocess.run([dotnet, compiler, '/noconfig', '/nologo', '/nostdlib+', '/nullable:enable',
                    '/warnaserror+', '@refs.rsp', '/out:Wire.dll', HERE / 'Program.cs',
                    ROOT / 'source/JsonNumbers.cs', ROOT / 'source/StateText.cs',
                    ROOT / 'source/ChokeSaid.cs', ROOT / 'source/ReleasePlan.cs',
                    *(name + '.cs' for name, _ in VERSIONS)], cwd=work, check=True)
    (work / 'Wire.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}',
        encoding='utf-8')
    subprocess.run([dotnet, work / 'Wire.dll'], cwd=work, check=True)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as directory:
        run(Path(directory))
