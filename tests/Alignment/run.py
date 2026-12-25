"""python -I run.py with the local .NET 10 SDK. No project, restore or game."""
from pathlib import Path
import os
import re
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
SOURCE = HERE.parents[1] / 'source'


def extract():
    parts = ['using System; using System.Collections.Generic; using System.Linq; using System.Numerics;',
             'partial class Fixture {']

    def take(file, start, end):
        lines = (SOURCE / file).read_text('utf-8-sig').splitlines()

        def anchor(prefix):
            hits = [i for i, line in enumerate(lines) if line.startswith('    ' + prefix)]
            if len(hits) != 1:
                raise ValueError(f'{file}: {len(hits)} matches for {prefix!r}')
            return hits[0]

        first = anchor(start)
        last = anchor(end) if end else lines.index('}', first)
        parts.extend([f'#line {first + 1} "{file}"', *lines[first:last], '#line default'])

    def member(file, pattern):
        matches = re.findall(pattern, (SOURCE / file).read_text('utf-8-sig'), re.M)
        if len(matches) != 1:
            raise ValueError(f'{file}: expected one {pattern}')
        return matches[0]

    parts.append(member('Tits.cs', r'^    internal const int DpsTits = \d+;'))
    parts.extend(['static class TitsData {', member('TitsData.cs', r'^    internal static readonly Vector3 LineUpOffset = .*;'), '}'])
    parts.append(member('Dps.cs', r'^    internal static readonly string\[\] DpsNames = .*;'))
    parts.append(member('Dps.cs', r'^    internal const int DpsLeftHand = .*;'))
    parts.append(member('Dps.cs', r'^    internal static bool DpsHand\(int which\) => .*;'))
    parts.append(member('Plugin.cs', r'^    internal float DpsSpeedSet \{.*\}'))
    line = 'LineUp.cs'
    take(line, 'private sealed class LineUpJob', 'private readonly object lineUpGate')
    take(line, 'private readonly object lineUpGate', 'private readonly Dictionary<nint, float> lineUpFrozen')
    take(line, 'private const int LineUpSettleFrames', 'internal bool LineUpBusy')
    take(line, 'private static string HeelsSet(', 'private static bool Heels(')
    take(line, 'private void LineUpThenDps(', 'private unsafe void LineUpRender(')
    take(line, 'private void UpdateLineUp(', '/// <summary>How far (world) the bend\'s way')
    take(line, 'private static float AngleDelta(', None)
    take('DpsSpeed.cs', 'private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, float> dpsSpeedOwn', 'private float DpsOwnSpeed(')
    take('DpsWindows.cs', 'private float holeSeeThrough =', '/// <summary>Every frame (after the DPS list')
    return '\n'.join(parts + ['}'])


def newest(parent):
    return max((p for p in parent.glob('10.0.*') if re.fullmatch(r'10\.0\.\d+', p.name)),
               key=lambda p: int(p.name.split('.')[-1]))


def run(work):
    print(f'Testing {SOURCE}', flush=True)
    dotnet = Path(shutil.which('dotnet')).resolve()
    compiler = newest(dotnet.parent / 'sdk') / 'Roslyn/bincore/csc.dll'
    refs = newest(dotnet.parent / 'packs/Microsoft.NETCore.App.Ref') / 'ref/net10.0'
    env = dict(os.environ, TEMP=str(work), TMP=str(work), TMPDIR=str(work),
               DOTNET_CLI_HOME=str(work), DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1')
    (work / 'Extracted.cs').write_text(extract(), encoding='utf-8')
    (work / 'refs.rsp').write_text(''.join(f'/reference:"{p}"\n' for p in sorted(refs.glob('*.dll'))), encoding='utf-8')
    subprocess.run([dotnet, compiler, '/noconfig', '/nologo', '/nostdlib+', '/nullable:enable',
                    '/unsafe+', '/warnaserror+', '@refs.rsp', '/out:Alignment.dll', 'Extracted.cs',
                    HERE / 'Fixture.cs'], cwd=work, env=env, check=True)
    (work / 'Alignment.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}', encoding='utf-8')
    subprocess.run([dotnet, work / 'Alignment.dll'], cwd=work, env=env, check=True)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as temp:
        run(Path(temp))
