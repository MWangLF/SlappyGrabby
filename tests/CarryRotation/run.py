"""python -I run.py  (offline, .NET 10 SDK, no project build or restore)."""
from pathlib import Path
import os
import re
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
SOURCE = HERE.parents[1] / 'source'


def extract():
    carry = (SOURCE / 'Carry.cs').read_text('utf-8-sig')
    poser = (SOURCE / 'CarryPoser.cs').read_text('utf-8-sig')
    hands = (SOURCE / 'RemoteHands.cs').read_text('utf-8-sig')

    def between(text, start, end):
        if text.count(start) != 1:
            raise ValueError('Expected one occurrence of ' + start)
        at = text.index(start)
        return text[at:text.index(end, at)]

    # Use real UI, persistence, sync, per-frame assignment and render math. Only the
    # host, ImGui and the game-provided inputs to the two frame blocks are stand-ins.
    return '\n'.join([
        between(carry, 'using System;', 'using Dalamud.'),
        'namespace GrabbySlappy;',
        between(carry, 'internal sealed class CarryFit {', '/// <summary>Published frame snapshot'),
        between(hands, 'internal sealed class CarrySide {', '/// <summary>Synced state container'),
        'public sealed partial class Plugin {',
        between(carry, '    internal sealed class CarryOne {', '    private nint carriedByOwner'),
        between(carry, '    private Vector3[]? carryNudges', '    // ---------------------------------------------------------------- GPose'),
        between(carry, '    internal string CarryState()', '\n}\n'),
        'void UpdateFit(CarryOne one) {',
        '    if(one.Fit is { } mine) {',
        between(carry, '                if(CarryNudgeAt(one.Slot, one.Kind)', '\n            }'),
        '    }',
        '}',
        '''static (Vector3 Hips, Vector3 Neck, Quaternion World, Quaternion Model) Apply(
            (int Kind, bool Drag, CarryFit? Fit) c, Quaternion kTurn, Quaternion toModel,
            Vector3 hipsWorld, Vector3 neckWorld, Quaternion turnWorld) {
            var k = (Turn: kTurn, _unused: 0);
            var p = (HipsWorld: hipsWorld, NeckWorld: neckWorld, TurnWorld: turnWorld, ToModel: toModel,
                     HipsTurn: Quaternion.Normalize(toModel * turnWorld));''',
        between(poser, '        if(!c.Drag && c.Fit != null && c.Fit.Kind == c.Kind && c.Fit.Nudge',
                '    }\n\n    private DangleRun?'),
        'return (p.HipsWorld, p.NeckWorld, p.TurnWorld, p.HipsTurn); } }',
    ])


def newest(parent):
    return max((p for p in parent.glob('10.0.*') if re.fullmatch(r'10\.0\.\d+', p.name)),
               key=lambda p: int(p.name.split('.')[-1]))


def run(work):
    os.environ.update(TEMP=str(work), TMP=str(work), DOTNET_CLI_HOME=str(work),
                      DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1')
    dotnet = Path(shutil.which('dotnet')).resolve()
    compiler = newest(dotnet.parent / 'sdk') / 'Roslyn/bincore/csc.dll'
    refs = newest(dotnet.parent / 'packs/Microsoft.NETCore.App.Ref') / 'ref/net10.0'
    (work / 'Extracted.cs').write_text(extract(), encoding='utf-8')
    (work / 'refs.rsp').write_text(''.join(f'/reference:"{p}"\n' for p in sorted(refs.glob('*.dll'))),
                                   encoding='utf-8')
    subprocess.run([dotnet, compiler, '/noconfig', '/nologo', '/nostdlib+', '/nullable:enable',
                    '/warnaserror+', '/nowarn:0649', '@refs.rsp', '/out:CarryRotation.dll',
                    HERE / 'Program.cs', SOURCE / 'CarryData.cs', SOURCE / 'JsonNumbers.cs', 'Extracted.cs'], cwd=work, check=True)
    (work / 'CarryRotation.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}',
        encoding='utf-8')
    subprocess.run([dotnet, work / 'CarryRotation.dll'], cwd=work, check=True)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as directory:
        run(Path(directory))
