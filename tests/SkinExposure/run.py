"""Run with python -I run.py and a local .NET 10 SDK. No project, restore or game.

Coverage: extract the simulation up to rendering, including real collision geometry,
remote aim, group selection, pool allocation, emission, landing, lifting and contact
forwarding. Compile the three observer/event files unchanged.
Fixture.cs supplies synthetic pose/skin data, time, scene and side effects.
Program.cs checks visible state, ready events AND reports.
This does not exercise the live skeleton, renderer, pairing, IPC or game lifecycle.
"""
from pathlib import Path
import os
import re
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
SOURCE = HERE.parents[1] / 'source'


def extract():
    chunks = ['using System; using System.Collections.Generic; using System.Linq; using System.Numerics;',
              'using System.Text.Json;', 'namespace GrabbySlappy;', 'public sealed partial class Plugin {']

    def take(file, start, before=None):
        # Unique line anchors, never line numbers. Fail closed on source drift.
        lines = (SOURCE / file).read_text('utf-8-sig').splitlines()

        def anchor(prefix):
            hits = [i for i, line in enumerate(lines) if line.startswith(prefix)]
            if len(hits) != 1:
                raise ValueError(f'{file}: {len(hits)} matches for {prefix!r}')
            return hits[0]

        first = anchor(start)
        last = anchor(before) if before else first + 1
        if last <= first:
            raise ValueError(f'{file}: invalid span {start!r}..{before!r}')
        chunks.append(f'#line {first + 1} "{file}"')
        chunks.extend(lines[first:last])
        chunks.append('#line default')

    def method(file, signature):
        # These members close at class indentation. EmitPulse has a nonstandard
        # closing indent, so it uses the next declaration as an explicit boundary.
        lines = (SOURCE / file).read_text('utf-8-sig').splitlines()
        first, = (i for i, line in enumerate(lines) if line.startswith('    ' + signature + '('))
        last = lines.index('    }', first + 1)
        chunks.extend([f'#line {first + 1} "{file}"', *lines[first:last + 1], '#line default'])

    c = 'Climax.cs'
    take(c, '    private const int ShotPerStandIn', '    private string CumShotLook')
    take(c, '    private double climaxAt', '    private Vector3 pulseAim')
    take(c, '    private double climaxLastAt', '    private readonly Random climaxRandom')
    take(c, '    private int cumSource;', '    private bool EmitterWorld')
    take(c, '    private sealed class ShotPiece', '    private unsafe bool PenisTipWorld')
    take(c, '    private volatile bool climaxRestart;')
    take(c, '    private sealed class OtherClimax', '    private int climaxStartCount;')
    method(c, 'internal void OtherClimaxStart')
    take(c, '    private bool climaxInside;')
    method(c, 'private void PoseClimaxShafts')
    method(c, 'private void ForgetGoneFluid')
    take(c, '    private unsafe void ApplyClimax()', '        // onto the two stand-ins\' bones')
    chunks.append('    }')  # stop before rendering
    take(c, '    private void EmitPulse(', '    private unsafe void ThrobShaft(')
    take(c, '    private int ShotPiecesUsed =>', '    private static unsafe void PutShotBone(')
    # Keep the remote data path and ballistics, excluding mouse input and skeletal writes.
    take('CumAim.cs', '    private const float CumAimSpread')
    take('CumAim.cs', '    private sealed class CumAimed', '    private int climaxAimCount')
    take('CumAim.cs', '    private static void ReceiveCumAim(', '    private readonly HashSet<int> cumAimTouched')
    take('CumGroup.cs', '    internal readonly HashSet<string> cumGroup', '    /// <summary>Your target into the group')
    method('CumGroup.cs', 'private void UpdateCumGroup')
    method('CumGroup.cs', 'private static void ReceiveCumGroup')
    method('LeadSwap.cs', 'private RemotePlayer? RemoteFor')
    take('CumStrands.cs', '    private const int StrandTubes', '    private string CumStrandLook')
    take('CumStrands.cs', '    private sealed class StrandPoint', '    private unsafe void DrawStrandTubes(')
    method('CumPullOut.cs', 'private void PullMess')
    method('CumPullOut.cs', 'private void MessPiece')
    take('CumStyle.cs', '    private sealed record CumStyle(')
    method('CumStyle.cs', 'private static void ReceiveCumStyle')
    take('CumStyle.cs', '    private const float CumPuddleMost')
    take('DripPuddle.cs', '    private sealed class DripPool', '    private readonly System.Collections.Concurrent.ConcurrentQueue<Vector3> devPuddleAsk')
    take('DripPuddle.cs', '    private const float PuddleFullAfter')
    method('DripPuddle.cs', 'private void DripIntoPool')
    take('DripPuddle.cs', '    private bool KeptStillHas(')
    take('SkinPoints.cs', '    private sealed class SkinVertex', '    private static TouchArea AreaOf(')
    take('Interaction.cs', '    private static Vector3 SafeNormal(', '    /// <summary>From world space into the character\'s model space (for a direction')
    take('Dps.cs', '    internal const int DpsLeftHand')
    take('Dps.cs', '    internal static bool DpsHand(')
    take('Tits.cs', '    internal const int DpsTits')
    take('Tits.cs', '    private const double TitsBuildFor', '    /// <summary>Whether this one\'s coming now')
    method('Tits.cs', 'private bool TitsComeLater')
    method('Tits.cs', 'private void UpdateTitsCome')
    chunks.append('    private readonly System.Collections.Concurrent.ConcurrentDictionary<(nint Actor, int Hole), (double Until, double Next)> fillDrips = new();')
    take('GposeHeart.cs', '    private const double FillDripFor')
    take('GposeHeart.cs', '    private void FillDripStart(', '    /// <summary>(The bone update) the filled holes')
    take('CumKeep.cs', '    private bool cumWasOn', '    /// <summary>(The bone update, after the climax)')
    method('CumKeep.cs', 'internal void CleanUpCum')
    method('CumKeep.cs', 'internal void CleanSelfCum')
    method('CorruptionLink.cs', 'private void ObserveExposureState')
    method('GposeHeart.cs', 'private void GposeActorClimax')
    method('GposeHeart.cs', 'private void GposeGroupClimax')
    chunks.append('    private void CloneSequence(nint me) {')
    take('TimelineSequence.cs', '                    // (your copy - it has no plugin of its own: it comes here too - in a hole, throbbing; in a hand, shooting)', '                    GposeGroupClimax(me);')
    chunks.append('    }')
    link = 'CorruptionLink.cs'
    take(link, '    private readonly CorruptionEvents linkEvents')
    take(link, '    private long LinkEpoch =>')
    take(link, '    private sealed record LinkFrame(')
    take(link, '    private volatile LinkFrame? linkFrame;')
    take(link, '    private bool LinkAllowed() =>', '    // This is the only entry that obtains subscribers')
    method(link, 'private void ObserveExposureContact')
    chunks.append('}')
    take('Physics.cs', 'public enum ZoneKind ')
    return '\n'.join(chunks) + '\n'


def newest(parent):
    versions = [p for p in parent.glob('10.0.*') if re.fullmatch(r'10\.0\.\d+', p.name)]
    if not versions:
        raise RuntimeError(f'Local .NET 10 SDK/reference pack required in {parent}')
    return max(versions, key=lambda p: int(p.name.split('.')[-1]))


def run(work):
    dotnet = Path(shutil.which('dotnet')).resolve()
    compiler = newest(dotnet.parent / 'sdk') / 'Roslyn/bincore/csc.dll'
    refs = newest(dotnet.parent / 'packs/Microsoft.NETCore.App.Ref') / 'ref/net10.0'
    env = dict(os.environ, TEMP=str(work), TMP=str(work), TMPDIR=str(work),
               DOTNET_CLI_HOME=str(work), DOTNET_CLI_TELEMETRY_OPTOUT='1',
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1', DOTNET_NOLOGO='1')
    (work / 'Extracted.cs').write_text(extract(), encoding='utf-8')
    (work / 'refs.rsp').write_text(''.join(f'/reference:"{p}"\n' for p in sorted(refs.glob('*.dll'))), encoding='utf-8')
    subprocess.run([dotnet, compiler, '/noconfig', '/nologo', '/nostdlib+', '/nullable:enable',
                    '/unsafe+', '/warnaserror+', '@refs.rsp', '/out:Skin.dll', 'Extracted.cs',
                    HERE / 'Fixture.cs', HERE / 'Program.cs', SOURCE / 'JsonNumbers.cs', SOURCE / 'ExposureSkin.cs',
                    SOURCE / 'Exposure.cs', SOURCE / 'CorruptionEvents.cs'], cwd=work, env=env, check=True)
    (work / 'Skin.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}', encoding='utf-8')
    subprocess.run([dotnet, work / 'Skin.dll'], cwd=work, env=env, check=True)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as temp:
        run(Path(temp))
