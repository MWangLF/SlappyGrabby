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
    def one(file, pattern):
        matches = list(re.finditer(pattern, (SOURCE / file).read_text('utf-8-sig'), re.M | re.S))
        if len(matches) != 1:
            raise ValueError(f'{file}: expected 1 match for {pattern}, found {len(matches)}')
        return matches[0][0]

    parts = [
        'global using static GrabbySlappy.TestGlobals;',
        'global using static GrabbySlappy.PlainMath;',
        'global using static GrabbySlappy.LineUpBones;',
        'global using static GrabbySlappy.DpsSpots;',
        'using System;',
        'using System.Numerics;',
        'namespace GrabbySlappy;',
        'internal static class DpsSpots {',
        one('Dps.cs', r'^    internal static readonly string\[\] DpsNames = [^\n]+;'),
        one('Dps.cs', r'^    internal const int DpsLeftHand = [^\n]+;'),
        '}',
        one('DpsWindows.cs', r'^internal sealed class HoleSeeThrough\(.*?^\}'),
        'internal static class PlainMath {',
        one('PlainMath.cs', r'^    internal static float AngleDelta\(.*?^    \}'),
        one('PlainMath.cs', r'^    internal static float WrapDegrees\(.*?^    \}'),
        '}',
    ]
    return '\n'.join(parts) + '\n'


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
    sources = [
        'Extracted.cs',
        HERE / 'Fixture.cs',
        SOURCE / 'LineUp.cs',
        SOURCE / 'LineUpBones.cs',
        SOURCE / 'DpsSpeed.cs',
        SOURCE / 'AnimPace.cs',
        SOURCE / 'AnimBy.cs',
        SOURCE / 'DpsLinks.cs',
        SOURCE / 'TitsData.cs',
        SOURCE / 'JsonNumbers.cs',
    ]
    subprocess.run([dotnet, compiler, '/noconfig', '/nologo', '/nostdlib+', '/nullable:enable',
                    '/unsafe+', '/warnaserror+', '@refs.rsp', '/out:Alignment.dll', *sources],
                   cwd=work, env=env, check=True)
    (work / 'Alignment.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}', encoding='utf-8')
    subprocess.run([dotnet, work / 'Alignment.dll'], cwd=work, env=env, check=True)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as temp:
        run(Path(temp))
