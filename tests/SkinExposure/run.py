"""Run with python -I run.py and a local .NET 10 SDK. No project, restore or game.

Coverage: extract the simulation up to rendering, including real collision geometry,
remote aim, group selection, pool allocation, emission, landing, lifting and contact
forwarding. Compile the three observer/event files unchanged.
Fixture.cs supplies synthetic pose/skin data, time, scene and side effects.
Program.cs checks visible state, ready events AND reports (kept unmodified).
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
    chunks = [
        'using System;',
        'using System.Collections.Concurrent;',
        'using System.Collections.Generic;',
        'using System.Linq;',
        'using System.Numerics;',
        'using System.Text.Json;',
        'using static GrabbySlappy.ClimaxTimes;',
        'namespace GrabbySlappy;',
    ]

    def read_lines(file):
        return (SOURCE / file).read_text('utf-8-sig').splitlines()

    def take(file, start, before=None, into=chunks):
        lines = read_lines(file)

        def anchor(prefix):
            hits = [i for i, line in enumerate(lines) if line.startswith(prefix)]
            if len(hits) != 1:
                raise ValueError(f'{file}: {len(hits)} matches for {prefix!r}')
            return hits[0]

        first = anchor(start)
        last = anchor(before) if before else first + 1
        if last <= first:
            raise ValueError(f'{file}: invalid span {start!r}..{before!r}')
        into.append(f'#line {first + 1} "{file}"')
        into.extend(lines[first:last])
        into.append('#line default')

    def method(file, signature, into=chunks, rename=None):
        lines = read_lines(file)
        hits = [i for i, line in enumerate(lines) if line.startswith('    ' + signature + '(')]
        if len(hits) != 1:
            raise ValueError(f'{file}: {len(hits)} matches for method {signature!r}')
        first = hits[0]
        last = lines.index('    }', first + 1)
        body = list(lines[first:last + 1])
        if rename:
            body[0] = body[0].replace(signature + '(', rename + '(', 1)
        into.extend([f'#line {first + 1} "{file}"', *body, '#line default'])

    def block(file, start, into=chunks):
        lines = read_lines(file)
        hits = [i for i, line in enumerate(lines) if line.startswith(start)]
        if len(hits) != 1:
            raise ValueError(f'{file}: {len(hits)} matches for block {start!r}')
        first = hits[0]
        last = lines.index('}', first + 1)
        into.extend([f'#line {first + 1} "{file}"', *lines[first:last + 1], '#line default'])

    # Top-level data types
    take('Physics.cs', 'public enum ZoneKind ')
    block('SkinCloud.cs', 'internal sealed partial class SkinVertex {')
    take('SkinCloud.cs', 'internal enum TouchArea :')
    block('Shots.cs', 'internal sealed class ShotPiece {')
    block('CumStrands.cs', 'internal sealed class StrandPoint {')
    block('CumStrands.cs', 'internal sealed class CumStrand {')
    block('DripPuddle.cs', 'internal sealed class DripPool {')
    take('CumStyle.cs', 'internal sealed record CumStyle(')

    chunks.append('public sealed partial class Plugin {')
    # Constants from StandInBones / CumStyle / Shots / CumGroup / Tits / DripPuddle / DripTest / CumKeep
    take('StandInBones.cs', '    internal const int ShotPerStandIn')
    take('StandInBones.cs', '    internal const int StrandTubes')
    take('StandInBones.cs', '    internal const int StrandPoints')
    take('StandInBones.cs', '    internal const float StrandModelSpacing')
    take('CumStyle.cs', '    internal const float CumPuddleMost')
    take('PlainMath.cs', '    internal static Vector3 SafeNormal(', '    internal static Vector3 Horizontal(')
    take('KeptAnchors.cs', '    internal static bool CumSticksTo(', '    /// <summary>The skin points')

    # Shots.cs
    take('Shots.cs', '    private const int CumShotPieces', '    private readonly Random climaxRandom')
    take('Shots.cs', '    internal double Until', '    /// <summary>How thick')
    take('Shots.cs', '    private float RopeThickness(', '    /// <summary>Whose skin')
    method('Shots.cs', 'internal nint[] ShotTargets')
    take('Shots.cs', '    private const float CumPairsWithin', '    private readonly Dictionary<nint, (bool Known')
    method('Shots.cs', 'internal void ForgetGoneFluid')
    take('Shots.cs', '    internal (double Now, float Dt) BeginFrame()', '    internal void Restart()')
    method('Shots.cs', 'internal void Restart')
    method('Shots.cs', 'internal void ReleaseDrops')
    method('Shots.cs', 'internal void Step')
    method('Shots.cs', 'internal void Emit')
    take('Shots.cs', '    private int ShotPiecesUsed =>')
    method('Shots.cs', 'internal void Throw')
    method('Shots.cs', 'private ShotPiece FreeShotPiece')

    # CumStrands.cs
    take('CumStrands.cs', '    private readonly CumStrand[] cumStrands', '    /// <summary>A strand out of')
    method('CumStrands.cs', 'private void StartStrand')
    take('CumStrands.cs', '    private Vector3 RandomUnit() =>')
    method('CumStrands.cs', 'private void StepStrands')

    # ShotHits.cs (real collision geometry & skin spot queries)
    method('ShotHits.cs', 'private unsafe bool ShotHitSkin')
    take('ShotHits.cs', '    internal bool ShotOnSkin(', '    /// <summary>Where a point')
    method('ShotHits.cs', 'internal unsafe bool SkinSpotNow')

    # Climax.cs
    take('Climax.cs', '    private double climaxAt', '    internal bool ClimaxOn')
    take('Climax.cs', '    private volatile bool climaxRestart;')
    take('Climax.cs', '    private sealed class OtherClimax', '    private int climaxStartCount;')
    method('Climax.cs', 'internal void StartOther')
    take('Climax.cs', '    private bool climaxInside;')
    method('Climax.cs', 'internal void PoseClimaxShafts')
    method('Climax.cs', 'internal void GposeActorClimax')
    method('Climax.cs', 'internal void GposeGroupClimax')
    method('Climax.cs', 'private void ForgetGoneFluid')
    take('Climax.cs', '    internal void ApplyClimax()', '        shots.Draw(')
    chunks.append('    }')  # stop before rendering

    # CumAim.cs
    take('CumAim.cs', '    internal const float CumAimSpread')
    take('CumAim.cs', '    private sealed class CumAimed', '    private int climaxAimCount')
    method('CumAim.cs', 'internal static void ReceiveCumAim')
    method('CumAim.cs', 'internal void CumAimFor')
    take('CumAim.cs', '    internal void Forget(nint actor) =>')
    take('CumAim.cs', '    internal bool AimedAt(nint shooter, nint actor) =>')
    method('CumAim.cs', 'internal void AddTargets')
    method('CumAim.cs', 'private bool CumAimTarget')
    method('CumAim.cs', 'internal bool CumAimWay')

    # CumGroup.cs
    take('CumGroup.cs', '    private const float Within =', '    /// <summary>How many')
    take('CumGroup.cs', '    internal int Added =>', '    /// <summary>Your target')
    method('CumGroup.cs', 'internal void Update')
    method('CumGroup.cs', 'internal static void Receive', rename='internal static void ReceiveCumGroup')

    # CumStyle.cs
    method('CumStyle.cs', 'internal static void Receive', rename='internal static void ReceiveCumStyle')

    # CumPullOut.cs
    method('CumPullOut.cs', 'private void PullMess')

    # DripPuddle.cs
    take('DripPuddle.cs', '    private readonly Dictionary<int, DripPool> dripPools')
    take('DripPuddle.cs', '    private const float PuddleFullAfter')
    take('DripPuddle.cs', '    private static bool SameSpot(', '    /// <summary>A drop landed here')
    method('DripPuddle.cs', 'internal void DripIntoPool')
    take('DripPuddle.cs', '    private bool KeptStillHas(')

    # DripTest.cs
    take('DripTest.cs', '    private const double FillDripFor', '    /// <summary>A hole just filled')
    method('DripTest.cs', 'internal void FillDripStart')
    method('DripTest.cs', 'internal void FillDripStop')
    method('DripTest.cs', 'internal void ObserveDynamicFill')
    method('DripTest.cs', 'internal void EndDynamicFill')
    method('DripTest.cs', 'internal void ForgetObservedFills')

    # CumKeep.cs
    take('CumKeep.cs', '    internal const float ForeignSeen')
    take('CumKeep.cs', '    private readonly HashSet<nint> foreignShooters')
    take('CumKeep.cs', '    private volatile bool keptClearAsked;')
    take('CumKeep.cs', '    private volatile bool keptCleanSelfAsked;')
    take('CumKeep.cs', '    internal event Action? CleanInside;')
    method('CumKeep.cs', 'internal void AskCleanAll')
    take('CumKeep.cs', '    internal void ClearScene() =>')
    method('CumKeep.cs', 'internal void AskCleanSelf')
    take('CumKeep.cs', '    private bool cumWasOn', '    private void Keep(')
    take('CumKeep.cs', '    internal void ComesWithYou(')
    method('CumKeep.cs', 'internal void ComesApart')

    # Tits.cs
    take('Tits.cs', '    internal const double TitsBuildFor', '    /// <summary>(The Cum button')
    method('Tits.cs', 'internal bool TitsComeLater')
    method('Tits.cs', 'internal void UpdateTitsCome')

    # TimelineSequence.cs clone climax block
    chunks.append('    private void CloneSequence(nint me) {')
    take('TimelineSequence.cs', '        // (an actor of yours the same - each once)', '        climaxes.GposeGroupClimax(me);')
    chunks.append('    }')

    chunks.append('}')

    # CorruptionLink partial (compiled alongside unchanged ExposureSkin.cs, Exposure.cs, CorruptionEvents.cs)
    chunks.append('internal sealed partial class CorruptionLink {')
    link = 'CorruptionLink.cs'
    take(link, '    private readonly CorruptionEvents linkEvents')
    take(link, '    internal long Epoch =>')
    take(link, '    private sealed record LinkFrame(')
    take(link, '    private volatile LinkFrame? linkFrame;')
    take(link, '    internal bool LinkAllowed() =>', '    private bool LiveInteractionPartner(', into=chunks)
    method(link, 'internal void ObserveExposureState')
    method(link, 'private void ObserveExposureContact')
    chunks.append('}')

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
                    '/unsafe+', '/warnaserror+', '/nowarn:0169,0414,0649', '@refs.rsp', '/out:Skin.dll', 'Extracted.cs',
                    HERE / 'Fixture.cs', HERE / 'Program.cs', SOURCE / 'BlobSlot.cs', SOURCE / 'FloorFade.cs', SOURCE / 'ClimaxTimes.cs', SOURCE / 'JsonNumbers.cs',
                    SOURCE / 'ExposureSkin.cs', SOURCE / 'Exposure.cs', SOURCE / 'CorruptionEvents.cs'],
                   cwd=work, env=env, check=True)
    (work / 'Skin.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}', encoding='utf-8')
    subprocess.run([dotnet, work / 'Skin.dll'], cwd=work, env=env, check=True)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as temp:
        run(Path(temp))
