"""Run with python -I run.py [--simulate-normal]. Requires .NET 10. No restore or project builds.
--simulate-normal uses only local UI sources and SDK dependencies, without reading the ordinary checkout.
"""
from pathlib import Path
import os
import re
import shutil
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
UI = HERE.parents[1] / 'source'
NORMAL = next((p for p in (HERE.parents[2] / 'main' / 'source', HERE.parents[2] / 'fork' / 'source') if p.is_dir()),
              HERE.parents[2] / 'main' / 'source')


def newest(parent):
    return max((p for p in parent.glob('10.0.*') if re.fullmatch(r'10\.0\.\d+', p.name)),
               key=lambda p: int(p.name.split('.')[-1]))


def models(src, *, simulate_normal=False):
    # Extract complete declarations, including Serializable attributes. Fail closed if
    # a class boundary changes. Never include the implementation of Plugin or SyncClient.
    def read(name):
        return (src / name).read_text(encoding='utf-8-sig')

    def one(pattern, file):
        matches = list(re.finditer(pattern, read(file), re.M | re.S))
        if len(matches) != 1:
            raise ValueError(f'Unexpected declaration in {file} for {pattern}')
        return matches[0][0]

    def model(file, name):
        return one(r'^(?:\[Serializable\]\n(?:///[^\n]*\n)*)?'
                   rf'(?P<indent> *)public sealed class {name}\b[^\n]*\{{\n.*?^(?P=indent)\}}', file + '.cs')

    version = one(r'(?<=<AssemblyVersion>)[0-9.]+(?=</AssemblyVersion>)', 'GrabbySlappy.csproj')
    if src == NORMAL:
        print(f'Ordinary Settings from {NORMAL.parent.name}/source {version}', flush=True)
    declarations = [f'''using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using PresetSettings = GrabbySlappy.Settings;
[assembly: System.Reflection.AssemblyVersion("{version}")]
namespace GrabbySlappy;
// Only the SDK's configuration contract and virtual-key constants are needed.
public interface IPluginConfiguration {{ int Version {{ get; set; }} }}
internal enum VirtualKey {{ MENU=18, CONTROL=17, SHIFT=16, L=76, OEM_PERIOD=190 }}''',
                    one(r'^public enum ZoneKind \{[^\n]+\}', 'Physics.cs'),
                    one(r'^public enum MainSection \{[^\n]+\}', 'MainLayout.cs'),
                    one(r'^internal static class MainLayout \{.*?^\}', 'MainLayout.cs'),
                    one(r'^internal interface IOwnedPreset \{.*?^\}', 'PresetMemory.cs'),
                    one(r'^internal readonly record struct FloorFade\([^)]+\) \{.*?^\}', 'FloorFade.cs')]
    settings = model('Settings', 'Settings')
    if simulate_normal:
        # Compile a separate ordinary Settings type with no UI-only members.
        for field in ('    public bool PurpleTheme = true;',
                      '    public bool CorruptionClimax, CorruptionBreed, CorruptionArousal, CorruptionExposure;'):
            if settings.splitlines().count(field) != 1:
                raise ValueError('Unexpected UI-only Settings declaration')
            settings = settings.replace(field, '')
    declarations.append(settings)
    for file, names in {
        'Sync': ['SyncPair', 'CharacterSync', 'AutoPairPref', 'CodePin'],
        'OptionsWindow': ['HandStroke'], 'Undress': ['UndressPiece'], 'PhonePose': ['PhonePose'],
        'Dps': ['DpsHole'], 'DpsPresets': ['DpsPreset', 'DpsPresetPair'],
        'HolePresets': ['HolePreset'], 'HandSigns': ['SignPlace'],
        'IdleFace': ['IdleFacePreset'], 'ActorPreset': ['ActorLink', 'ActorPreset', 'ActorAssignment'],
        'Cages': ['CageSetup'], 'PairAudio': ['PairAudioSettings'],
        'ToyLink': ['ToyRoute'], 'RemoteToy': ['RemoteToyGear'],
        'QuickBarData': ['QuickBarSettings'], 'HonorificTitle': ['HonorificStat'],
    }.items():
        declarations.extend(model(file, name) for name in names)
    # This empty container preserves the nested types' CLR names. No initializer or plugin code.
    nested_src = 'SharedStartup' if (src / 'SharedStartup.cs').is_file() else 'Plugin'
    declarations.extend([
        'public static class Plugin {',
        model(nested_src, 'LeashSkinLook'),
        one(r'^ +public sealed class CardOwe\b[^\n]+', nested_src + '.cs'),
        one(r'^ +public sealed class RpKeptMix\b[^\n]+', nested_src + '.cs'),
        '}',
    ])
    # Both assemblies run their own preset and migration code. No plugin constructor,
    # services, live actors or file access. Only the UI side needs the save path.
    declarations.extend(['''public sealed class SaveFixture(Settings settings) {
    private readonly Settings mainConfig = settings;
    private Settings config => mainConfig;
    private sealed class ProfilesStub { internal void Refresh(Settings s) { } }
    private sealed class ActorsStub { internal (nint, string)[] DpsPoseActors() => [(1, "A"), (2, "B")]; }
    private sealed class PosedStub(SaveFixture owner) {
        internal void ClearWithKinds() { owner.dpsPose.Clear(); owner.dpsPoseKinds.Clear(); }
        internal void AddFromPreset(nint from, nint to, int spot, int kind) { owner.dpsPose.Add((from, to, spot)); if(kind != 0) owner.dpsPoseKinds[(from, to, spot)] = kind; }
    }
    private sealed class StoreStub { internal void Flush() { } }
    private sealed class KeysStub { internal string Of(nint actor) => ""; internal string Legacy(nint actor) => ""; }
    private readonly ProfilesStub profiles = new();
    private readonly ActorsStub dpsActors = new();
    private readonly StoreStub store = new();
    private readonly KeysStub keys = new();
    private PosedStub posedDps => new(this);
    private static class Log {
        public static void Warning(string text) => throw new InvalidOperationException();
        public static void Trace(string tag, string text) { }
        public static void Event(string tag, string text) { }
    }
    private static class Client { public static bool IsGPosing => true; }
    public readonly List<(nint, nint, int)> dpsPose = new();
    public readonly Dictionary<(nint, nint, int), int> dpsPoseKinds = new();
    private static void Say(string text) { }
    private static void Save() { }
    private static void save() { }
    private static void clearSounds() { }
    public string Preset() => DpsPresetSave(mainConfig);
    public void Apply(DpsPreset preset) { DpsPresetLoad(preset, mainConfig); LoadPairs(preset); }
    public void Migrate() {
        Settings.CodesApart = false;
        var config = mainConfig;''',
        one(r'^        if\(config\.PenisDefaults < 8\) [^\n]+\n(?: *//[^\n]*\n)*        if\(config\.PenisDefaults < 9\) [^\n]+', 'Migrations.cs'),
        '    }',
        one(r'^    internal static readonly Settings SettingsDefaults = [^\n]+;', 'DpsReset.cs'),
        one(r'^    private static readonly Dictionary<\(Type, string\), FieldInfo\?> resetFieldCache = [^\n]+;', 'DpsReset.cs'),
        one(r'^    internal static FieldInfo\? ResetField\(.*?^    \}', 'DpsReset.cs'),
        one(r'^    internal static bool ResetRead\(.*?^    \}', 'DpsReset.cs'),
        one(r'^    internal static void ResetPut\(.*?^    \}', 'DpsReset.cs'),
        one(r'^    private static string DpsPresetSave\(Settings source\) \{.*?^    \}', 'DpsPresets.cs'),
        one(r'^    private void DpsPresetLoad\(DpsPreset preset, Settings target\) \{.*?^    \}', 'DpsPresets.cs'),
        one(r'^    private void LoadPairs\(DpsPreset preset\) \{.*?^    \}', 'DpsPresets.cs')])
    if src == UI and not simulate_normal:
        declarations.extend(['''    private string? gposeMineBefore;
    internal void Enter() => gposeMineBefore = GposeMineSnapshot();
    internal Settings Saving() => ToSave();
    internal void Switch(ulong id, CharacterSync? row) {
        if(row != null) config.CharacterSyncs[id.ToString()] = row;
        SwitchSyncCharacter(id);
    }''',
            one(r'^    private static readonly string\[\] GposeOnlyFields = .*?^    internal Settings ToSave\(\) \{.*?^    \}', 'GposeProfiles.cs'),
            one(r'^    internal static Settings CopyOf\(Settings settings\) =>\n[^\n]+;', 'GposeProfiles.cs'),
            one(r'^    internal bool SwitchSyncCharacter\(ulong character\) \{.*?^    \}', 'Sync.cs')])
    declarations.append('}')
    text = '\n'.join(declarations)
    if 'partial class Plugin' in text or 'class SyncClient' in text:
        raise ValueError('Model extraction crossed a class boundary')
    return text


def run(work, simulate_normal):
    dotnet = Path(shutil.which('dotnet')).resolve()
    sdk = newest(dotnet.parent / 'sdk')
    refs = newest(dotnet.parent / 'packs/Microsoft.NETCore.App.Ref') / 'ref/net10.0'
    env = dict(os.environ, TMP=str(work), TEMP=str(work), DOTNET_CLI_HOME=str(work),
               DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1')
    json_lib = sdk / 'Newtonsoft.Json.dll'
    if simulate_normal:
        print('Simulating ordinary settings from local UI sources', flush=True)
    elif (ordinary_json := NORMAL / 'bin/Release/Newtonsoft.Json.dll').is_file():
        json_lib = ordinary_json
    shutil.copyfile(json_lib, work / json_lib.name)
    (work / 'refs.rsp').write_text(''.join(f'/reference:"{p}"\n' for p in sorted(refs.glob('*.dll'))), encoding='utf-8')
    compiler = [dotnet, sdk / 'Roslyn/bincore/csc.dll', '/noconfig', '/nologo', '/nostdlib+',
                # The bundled Newtonsoft.Json targets .NET 6. Use the .NET 10 reference set.
                '/nullable:enable', '/warnaserror+', '/nowarn:1701', '@refs.rsp']
    for src, name in [(NORMAL, 'GrabbySlappy'), (UI, 'GrabbySlappyUI')]:
        text = models(UI, simulate_normal=True) if simulate_normal and src == NORMAL else models(src)
        (work / f'{name}.cs').write_text(text, encoding='utf-8')
        args = ['/target:library', '/reference:Newtonsoft.Json.dll'] if src == NORMAL else [
            '/target:exe', '/reference:normal=GrabbySlappy.dll', '/reference:Newtonsoft.Json.dll',
            HERE / 'Program.cs', *sorted(UI.glob('SharedConfigStore*.cs'))]
        subprocess.run([*compiler, f'/out:{name}.dll', f'{name}.cs', *args], cwd=work, env=env, check=True)
    (work / 'GrabbySlappyUI.runtimeconfig.json').write_text(
        '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}',
        encoding='utf-8')
    return subprocess.run([dotnet, work / 'GrabbySlappyUI.dll'], cwd=work, env=env).returncode


if __name__ == '__main__':
    if sys.argv[1:] not in ([], ['--simulate-normal']):
        sys.exit(__doc__)
    with tempfile.TemporaryDirectory(dir=HERE, prefix='offline-') as directory:
        sys.exit(run(Path(directory), '--simulate-normal' in sys.argv))
