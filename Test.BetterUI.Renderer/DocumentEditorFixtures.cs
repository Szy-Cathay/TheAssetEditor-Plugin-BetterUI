using System.Collections;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using Shared.Core.Events;
using Shared.Core.PackFiles.Models;
using Shared.Core.PackFiles.Models.Containers;
using Shared.Core.ToolCreation;
using Shared.GameFormats.MusicDat;
using Microsoft.Extensions.DependencyInjection;

namespace Test.Appearance.Renderer;

internal sealed partial class EditorFixtures
{
    private const string TonePath = "audio/wavs/qa/woodland-theme.wav";
    private const string ToneAlternative = "audio/wavs/qa/woodland-variation.wav";
    internal const string ExplorerSound = "Sound (Data_BNK) - 188896113.wem";

    private void AddDocumentFixtures(IPackFileContainer pack)
    {
        Add("DocumentXml", "qa/examples/forest-watch.xml", Encoding.UTF8.GetBytes("""
            <?xml version="1.0" encoding="utf-8"?>
            <animation_set name="forest_watch" skeleton="humanoid01">
              <movement>
                <clip state="idle" path="animations/campaign/forest_watch_idle.anim" />
                <clip state="walk" path="animations/campaign/forest_watch_walk.anim" />
                <clip state="run" path="animations/campaign/forest_watch_run.anim" />
              </movement>
              <events>
                <event name="footstep_left" time="0.25" />
                <event name="footstep_right" time="0.75" />
              </events>
              <attachments>
                <attachment node="weapon_01" model="woodland_spear.variantmeshdefinition" />
              </attachments>
            </animation_set>
            """));
        Add("MusicProject_Editor", "audio/audio_projects/forest_watch.mproj", Encoding.UTF8.GetBytes("""
            {
              "Music": {
                "Cultures": [
                  { "AudioState": "wood_elves", "SubcultureKey": "wh_dlc05_sc_wef_wood_elves",
                    "Slots": [
                      { "EventPrefix": "music_b_faction_", "ReferenceMatchKey": "empire" },
                      { "EventPrefix": "music_c_faction_", "ReferenceMatchKey": "bretonnia" },
                      { "EventPrefix": "music_b_intro_", "ReferenceMatchKey": "empire" }
                    ] },
                  { "AudioState": "bretonnia", "SubcultureKey": "wh_main_sc_brt_bretonnia",
                    "Slots": [ { "EventPrefix": "music_b_faction_", "ReferenceMatchKey": "empire" } ] },
                  { "AudioState": "empire", "SubcultureKey": "wh_main_sc_emp_empire", "Slots": [] }
                ]
              }
            }
            """));

        var script = new MusicDatFile
        {
            Version = 1,
            Triggers = [new() { Name = "battle_started", InitialValue = 1 }, new() { Name = "army_retreating" },
                new() { Name = "cutscene_active" }, new() { Name = "battle_ended" }],
            Variables = [new() { Name = "intensity_target", InitialValue = 0.75f }, new() { Name = "fade_seconds", InitialValue = 2.5f }],
            StringVariables = [new() { Name = "current_theme", InitialValue = "woodland_theme" }],
            StringConstants = ["music_b_faction_wood_elves", "music_stop_battle", "forest_watch"],
            Intrinsics = [new() { Name = "Post SoundEvent", ParameterCount = 1 }],
            Functions = [new() { Name = "battle_start" }, new() { Name = "update_intensity", CodeOffset = 12 },
                new() { Name = "battle_end", CodeOffset = 18 }],
            // The native opcode format stores each instruction followed by its operands.
            Instructions = [11, 0, 4, 11, 0, 46, 0, 43, 1, 2, 0, 0, 29, 0x3f400000, 26, 0, 0, 0, 46, 1, 43, 0, 2, 0, 0],
        };
        Add("MusicDat_Editor", "audio/scripts/forest_watch.dat", MusicDatParser.Write(script));
        Add("MusicDat-Partial", "audio/scripts/partial_decode.dat", MusicDatParser.Write(new MusicDatFile
        {
            Version = 1,
            Functions = [new() { Name = "Update" }, new() { Name = "unused_very_long_function_name_for_testing_truncated_rows", CodeOffset = 1 }],
            Instructions = [0, 0, 0, uint.MaxValue],
        }));
        Add("MusicDat-Zero", "audio/scripts/zero_functions.dat", MusicDatParser.Write(new MusicDatFile { Version = 1 }));

        Add("DocumentWave", TonePath, PcmSample(16_000, 12, 164));
        Add("DocumentAlternateWave", ToneAlternative, PcmSample(16_000, 8, 196));
        foreach (var name in new[] { "forest_watch_motion.pack", "campaign_idle_reference.pack", "horse_mount_library.pack" })
            _packs.CreateNewPackFileContainer(name, PackFileCAType.MOD);

        Notes.Add("Batch 3A: META and MusicDat are serialized by AE. The Campaign BIN and TWUI XML come from host fixtures. Music Project has three cultures with borrowed events.");
        Notes.Add("Batch 3A audio: generated PCM data rendered with the native waveform renderer, and representative Wwise hierarchy nodes. Game bank loading and audio device playback are outside offscreen QA.");

        void Add(string id, string path, byte[] bytes)
        {
            var entry = Entry(path, bytes);
            _packs.AddFilesToPack(pack, [entry]);
            _files.Add(id, entry.PackFile);
        }
    }

    public void LoadDocument(EditorInfo info, IEditorInterface editor, string name)
    {
        if (name == "MusicProject-Empty")
            return;
        var id = name switch
        {
            "TextEditor" => "DocumentXml",
            "TextEditor-Twui" => "Twui_Editor",
            "MetaEditor" => "BatchEffects",
            "MusicDat-Partial" or "MusicDat-Zero" => name,
            _ => info.Id.Value,
        };
        if (editor is IFileEditor reader && _files.TryGetValue(id, out var file))
        {
            reader.LoadFile(file);
            switch (name)
            {
                case "AnimationPack":
                    var items = AnimationPackItems(editor);
                    items.SelectedItem = items.PossibleValues.First();
                    break;
                case "MetaEditor":
                    SelectFirst(editor, "Tags", "SelectedTag");
                    break;
                case "CampaignAnimSet":
                    SelectFirst(editor, "Statuses", "SelectedStatus",
                        status => Value<bool>(status, "IsGlobal"));
                    break;
            }
        }

        if (name == "AudioExplorer")
        {
            var list = Value<IList>(editor, "TreeList");
            var nodeType = list.GetType().GetGenericArguments().Single();
            var root = Node("Event · music_b_faction_wood_elves");
            var children = Value<IList>(root, "Children");
            children.Add(Node("Play action · 1463795120"));
            children.Add(Node("Music switch container · Woodland"));
            children.Add(Node("Music segment · Forest Watch"));
            children.Add(Node(ExplorerSound));
            list.Add(root);
            Assign(root, "IsExpanded", true);
            Assign(editor, "SelectedNode", children[^1]!);
            Assign(Value<object>(editor, "WaveformVisualiserViewModel"), "WaveformVisualiserLabel", ExplorerSound);
            Assign(editor, "SelectedNodeText", """
                Type          Music Segment
                Name          Forest Watch
                ID            1463795120
                SoundBank     global_music
                Source        woodland-theme.wav
                Language      SFX
                """);

            object Node(string title)
            {
                var node = Activator.CreateInstance(nodeType)!;
                Assign(node, "DisplayName", title);
                Assign(node, "IsMetaNode", true);
                return node;
            }
        }
        if (name == "AudioEditor")
        {
            // Seed the editor's scoped state just before its normal project-loaded event. The
            // host's project-open command shows blocking integrity dialogs without game banks.
            var editorAssembly = editor.GetType().Assembly;
            var audioAssembly = Value<object>(editor, "WaveformVisualiserViewModel").GetType().Assembly;
            var model = audioAssembly.GetType("Editors.Audio.Shared.AudioProject.Models.AudioProjectFile", true)!;
            var stateType = editorAssembly.GetType("Editors.Audio.AudioEditor.Core.IAudioEditorStateService", true)!;
            var state = typeof(IScopeRepository).GetMethod(nameof(IScopeRepository.GetRequiredService))!
                .MakeGenericMethod(stateType).Invoke(_scopes, [editor])!;
            var project = model.GetMethod("CreateNew")!.Invoke(null, ["english(uk)", "forest_watch"])!;
            Assign(state, "AudioProject", project);
            Assign(state, "AudioProjectFileName", "forest_watch.aproj");
            Assign(state, "AudioProjectFilePath", @"audio\audio_projects\forest_watch.aproj");
            var loaded = editorAssembly.GetType("Editors.Audio.AudioEditor.Events.AudioProjectLoadedEvent", true)!;
            var events = _scopes.GetRequiredService<IEventHub>(editor);
            typeof(IEventHub).GetMethod(nameof(IEventHub.Publish))!.MakeGenericMethod(loaded)
                .Invoke(events, [Activator.CreateInstance(loaded)]);

            var explorer = Value<object>(editor, "AudioProjectExplorerViewModel");
            var roots = Value<IEnumerable>(explorer, "AudioProjectTree");
            var music = FindMusic(roots) ?? throw new InvalidOperationException("The native audio project has no music category.");
            Assign(explorer, "SelectedNode", music);
            var files = Value<object>(editor, "AudioFilesExplorerViewModel");
            Expand(Value<IEnumerable>(files, "AudioFilesTree"));

            static object? FindMusic(IEnumerable nodes)
            {
                foreach (var node in nodes)
                {
                    if (node.GetType().GetMethod("IsMusicActionEvent")!.Invoke(node, null) is true)
                        return node;
                    if (FindMusic(Value<IEnumerable>(node, "Children")) is { } music)
                    {
                        Assign(node, "IsExpanded", true);
                        return music;
                    }
                }
                return null;
            }

            static void Expand(IEnumerable nodes)
            {
                foreach (var node in nodes)
                {
                    var children = Value<IList>(node, "Children");
                    if (children.Count == 0)
                        continue;
                    Assign(node, "IsExpanded", true);
                    Expand(children);
                }
            }
        }
        if (name == "AnimationBatchExporter")
            Assign(Value<IList>(editor, "PackfileList").Cast<object>()
                .Select(item => Value<object>(item, "Process")).First(), "Value", true);
    }

    public void SetDocumentWaveform(IServiceProvider services, IEditorInterface editor, int width)
    {
        var vm = Value<object>(editor, "WaveformVisualiserViewModel");
        var rendererType = vm.GetType().Assembly.GetType("Editors.Audio.WaveformVisualiser.Presentation.IWaveformRendererService", true)!;
        var renderer = services.GetRequiredService(rendererType);
        var task = (Task)rendererType.GetMethod("RenderAsync")!.Invoke(renderer, [TonePath, width, CancellationToken.None])!;
        task.GetAwaiter().GetResult();
        var result = Value<object>(task, "Result");
        var image = Value<object>(result, "Visualisation");
        var bitmap = Value<BitmapImage>(image, "BaseImage");
        var seconds = Value<TimeSpan>(result, "TotalTime");
        Assign(vm, "AudioWaveformBaseImageSource", bitmap);
        Assign(vm, "AudioWaveformOverlayImageSource", Value<BitmapImage>(image, "OverlayImage"));
        Assign(vm, "WaveformPixelWidth", bitmap.PixelWidth);
        Assign(vm, "WaveformPixelHeight", bitmap.PixelHeight);
        Assign(vm, "AudioWaveformOverlayClip", new Rect(0, 0, 0.38 * bitmap.PixelWidth, bitmap.PixelHeight));
        Assign(vm, "TotalPlaybackTime", seconds);
        Assign(vm, "CurrentPlaybackTime", seconds * 0.38);
    }

    private static byte[] PcmSample(int rate, int seconds, double frequency)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var size = rate * seconds * sizeof(short);
        writer.Write("RIFF"u8);
        writer.Write(size + 36);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(rate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(size);
        for (var sample = 0; sample < rate * seconds; sample++)
        {
            var time = (double)sample / rate;
            var envelope = Math.Pow(Math.Sin(Math.PI * time / seconds), 2) * (0.45 + 0.55 * Math.Pow(Math.Sin(8 * time), 2));
            writer.Write((short)(short.MaxValue * 0.8 * envelope * Math.Sin(2 * Math.PI * time * frequency)));
        }
        return stream.ToArray();
    }

    private static void SelectFirst(object owner, string items, string selected, Func<object, bool>? predicate = null)
    {
        var values = Value<IEnumerable>(owner, items).Cast<object>();
        Assign(owner, selected, predicate == null ? values.First() : values.First(predicate));
    }

    private static T Value<T>(object owner, string property) => (T)owner.GetType().GetProperty(property)!.GetValue(owner)!;
    private static void Assign(object owner, string property, object value) =>
        owner.GetType().GetProperty(property)!.SetValue(owner, value);
}
