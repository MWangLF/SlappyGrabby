"""python -I run.py — offline .NET 10 source-only exposure contract tests."""
from pathlib import Path
import os
import re
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
SENDER = HERE.parents[1] / 'source'
CORE = next((p for p in (HERE.parents[3] / 'corruption' / 'compat' / 'Corruption.Core',
                         HERE.parents[3] / 'corruption-compat' / 'Corruption.Core') if p.is_dir()),
            HERE.parents[3] / 'corruption' / 'compat' / 'Corruption.Core')


def receiver_parts():
    # Keep the actual part list and hole constants, without importing scene/game dependencies.
    def declaration(path, name):
        text = (CORE / path).read_text(encoding='utf-8-sig')
        matches = re.findall(rf'^public static class {name}\s*\{{.*?^\}}', text, re.M | re.S)
        if len(matches) != 1:
            raise ValueError(f'Expected one {name} declaration in {path}')
        return matches[0]

    parts = declaration('Acts/ActEntry.cs', 'CummyParts')
    aim = declaration('Scene/CreampieAim.cs', 'CreampieAim')
    constants = re.findall(r'^ +public const string (?:Pussy|Ass)\s*=\s*"[^"\n]+";', aim, re.M)
    if len(constants) != 2:
        raise ValueError('Unexpected CreampieAim constants')
    return '\n'.join(['namespace Corruption.Core;', parts, 'public static class CreampieAim {', *constants, '}'])


def newest(folder):
    versions = [p for p in folder.glob('10.0.*') if re.fullmatch(r'10\.0\.\d+', p.name)]
    if not versions:
        raise FileNotFoundError(f'.NET 10 required under {folder}')
    return max(versions, key=lambda p: int(p.name.split('.')[-1]))


def run(work):
    dotnet = Path(shutil.which('dotnet') or sys.exit('dotnet not found')).resolve()
    compiler = newest(dotnet.parent / 'sdk') / 'Roslyn/bincore/csc.dll'
    refs = newest(dotnet.parent / 'packs/Microsoft.NETCore.App.Ref') / 'ref/net10.0'
    env = dict(os.environ, TMP=str(work), TEMP=str(work), TMPDIR=str(work), DOTNET_CLI_HOME=str(work),
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
    (work / 'Parts.cs').write_text(receiver_parts(), encoding='utf-8')
    (work / 'refs.rsp').write_text(''.join(f'/reference:"{p}"\n' for p in sorted(refs.glob('*.dll'))), encoding='utf-8')
    subprocess.run([dotnet, compiler, '/noconfig', '/nologo', '/nostdlib+', '/nullable:enable', '/warnaserror+',
                    '/target:exe', '/out:Contract.dll', '@refs.rsp', 'Parts.cs', HERE / 'Program.cs',
                    SENDER / 'CorruptionEvents.cs', SENDER / 'Exposure.cs', CORE / 'Bridges/ExposureEvent.cs'],
                   cwd=work, env=env, check=True)
    (work / 'Contract.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}',
        encoding='utf-8')
    result = subprocess.run([dotnet, work / 'Contract.dll'], cwd=work, env=env).returncode
    if result: return result

    # Compile the receiver's pure in-memory engine here. Do not build, restore, or write in the receiver tree.
    tests = CORE.parent / 'Corruption.Tests'
    scene = (tests / 'SceneTests.cs').read_text(encoding='utf-8-sig')
    rig = scene[scene.index('public class FakeHost'):scene.index('public class SceneEngineTests')]
    (work / 'Rig.cs').write_text('global using System; global using System.Collections.Generic; global using System.Linq; '
        'global using System.IO; global using System.Threading; global using System.Threading.Tasks; '
        'using System.Numerics; using Corruption.Core; namespace Corruption.Tests;\n' + rig, encoding='utf-8')
    sources = sorted(p for p in CORE.rglob('*.cs') if not {'obj', 'bin'}.intersection(p.relative_to(CORE).parts))
    (work / 'core.rsp').write_text(''.join(f'"{p}"\n' for p in sources), encoding='utf-8')
    subprocess.run([dotnet, compiler, '/noconfig', '/nologo', '/nostdlib+', '/nullable:enable',
                    '/analyzer:' + str(refs.parents[1] / 'analyzers/dotnet/cs/System.Text.RegularExpressions.Generator.dll'),
                    '/target:exe', '/out:Engine.dll', '@refs.rsp', '@core.rsp', 'Rig.cs', tests / 'TestBalance.cs',
                    HERE / 'Engine.cs', SENDER / 'CorruptionEvents.cs', SENDER / 'Exposure.cs'], cwd=work, env=env, check=True)
    shutil.copyfile(work / 'Contract.runtimeconfig.json', work / 'Engine.runtimeconfig.json')
    return subprocess.run([dotnet, work / 'Engine.dll'], cwd=work, env=env).returncode


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as directory:
        sys.exit(run(Path(directory)))
