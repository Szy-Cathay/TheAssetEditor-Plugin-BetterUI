using System.Collections;
using System.IO;
using System.Text;
using Editors.Shared.Core.Common;
using Editors.Shared.Core.Common.BaseControl;
using GameWorld.Core.Components;
using GameWorld.Core.Components.Rendering;
using GameWorld.Core.Components.Selection;
using GameWorld.Core.SceneNodes;
using GameWorld.Core.Rendering;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shared.Core.PackFiles;
using Shared.Core.PackFiles.Models;
using Shared.Core.PackFiles.Models.Containers;
using Shared.Core.ToolCreation;
using Shared.GameFormats.AnimationMeta.Definitions;
using Shared.GameFormats.AnimationMeta.Parsing;
using Shared.GameFormats.AnimationPack;
using Shared.GameFormats.AnimationPack.AnimPackFileTypes;
using Shared.GameFormats.AnimationPack.AnimPackFileTypes.Wh3;
using Shared.Ui.Common;

namespace Test.Appearance.Renderer;

internal sealed partial class EditorFixtures
{
    private const string KarlDataset = "Karl_and_celestialgeneral_Pack";
    private const string KarlMesh = "variantmeshes/wh_variantmodels/hu1/emp/emp_karl_franz/emp_karl_franz.rigid_model_v2";
    private const string IdleAnimation = "animations/battle/humanoid01/2handed_hammer/stand/hu1_2hh_stand_idle_01.anim";
    private const string Texture = "variantmeshes/wh_variantmodels/dlc02_blood_pack/tex/dlc02_waist_stump_base_colour.dds";
    private readonly Dictionary<string, PackFile> _files = [];
    private readonly IPackFileService _packs;
    private readonly IScopeRepository _scopes;
    public List<string> Notes { get; } = [];
    public PackFile TextSample => _files["XML_Editor"];
    public PackFile TextureSample => _files["Texture_Editor"];
    public PackFile PngSample => _files["TexturePng"];
    public PackFile JpegSample => _files["TextureJpeg"];
    public PackFile SkeletonSample => _files["VisualSkeletonEditor"];
    public PackFile ModelSample => _files["Kitbash_Editor"];

    public string Coverage(string id)
    {
        if (id is "AnimationKeyFrame_Editor" or "SuperView_Editor" &&
            _files.ContainsKey("Kitbash_Editor") && _files.ContainsKey("VisualSkeletonEditor") && _files.ContainsKey("AnimationKeyFrame_Editor"))
            return "Native scene loaded with the checkout mesh, skeleton and animation.";
        if (id == "Csc_Editor")
            return "Native new scene with a point light. Game porthole textures require the game packs.";
        if (_files.TryGetValue(id, out var file))
            return $"Native document loaded in memory: {file.Name}";

        return id switch
        {
            "AudioExplorer_Editor" => "Native launch view. The sound bank catalogue requires game packs.",
            "Audio_Editor" => "Native launch view. Audio tracks require an audio project or game sound bank.",
            "BMD_Editor" => "Native new prefab with a point light. Loaded terrain requires a supported campaign BMD.",
            _ => "Native launch view; no document is needed to construct this editor.",
        };
    }

    public string TextureDetails()
    {
        using var image = ImageLoader.LoadImageFromBytes(_files["Texture_Editor"].DataSource.ReadData(), out var information);
        return information.GetAsText();
    }

    public EditorFixtures(IPackFileService service, IScopeRepository scopes, string dataRoot, MetaDataFileParser? batchMetadata,
        bool visualBatch = false, bool alternateTextures = false, bool documentBatch = false)
    {
        _packs = service;
        _scopes = scopes;
        var editPack = service.CreateNewPackFileContainer("验收项目", PackFileCAType.MOD, true);
        var references = service.CreateNewPackFileContainer("参考资料", PackFileCAType.MOD);
        var text = PackFile.CreateFromBytes("appearance-qa.xml", Encoding.UTF8.GetBytes(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<project>\n  <sample id=\"skeleton\"/>\n  <sample id=\"texture\"/>\n</project>"));
        service.AddFilesToPack(editPack, [new NewPackFileEntry("qa/examples", text)]);
        _files.Add("XML_Editor", text);
        var pack = new AnimationPackFileDatabase("appearance-qa.animpack");
        pack.AddFile(new AnimationBinWh3("animations/database/battle/bin/appearance_qa.bin")
        {
            Name = "appearance_qa",
            SkeletonName = "humanoid01",
            LocomotionGraph = "animations/locomotion_graphs/entity_locomotion_graph.xml",
        });
        pack.AddFile(new UnknownAnimFile("animations/database/battle/bin/unsupported.dat", [0, 1, 2]));
        var animationPack = Entry("animations/database/battle/bin/appearance-qa.animpack", AnimationPackSerializer.ConvertToBytes(pack));
        service.AddFilesToPack(editPack, [animationPack]);
        _files.Add("AnimationPack_Editor", animationPack.PackFile);
        Notes.Add("AnimationPack_Editor: host serializer, a supported WH3 animation table and an unknown file.");
        Add("VisualSkeletonEditor", "Karl_and_celestialgeneral_Pack", "animations/skeletons/humanoid01.anim");
        Add("KitbashAlternateSkeleton", KarlDataset, "animations/skeletons/humanoid01e.anim");
        Add("XML_VariantMesh_Editor", "Rome_Man_And_Shield_Pack", "variantmeshes/_variantmodels/man/shield/celtic_oval_blank.variantmeshdefinition");
        if (_files.TryGetValue("VisualSkeletonEditor", out var skeleton))
            _files.Add("XML_Anim_Editor", skeleton);
        Add("XML_InvBoneEditor", "Karl_and_celestialgeneral_Pack", "animations/skeletons/humanoid01.bone_inv_trans_mats");
        Add("Texture_Editor", KarlDataset, Texture);
        if (alternateTextures)
        {
            using var source = ImageLoader.LoadImageFromBytes(TextureSample.DataSource.ReadData(), out _);
            var pixels = BitmapSource.Create(source.Width, source.Height, 96, 96,
                source.Format == Pfim.ImageFormat.Rgba32 ? PixelFormats.Bgra32 : PixelFormats.Bgr24, null, source.Data, source.Stride);
            AddTexture("TexturePng", "qa/textures/reference.png", new PngBitmapEncoder());
            AddTexture("TextureJpeg", "qa/textures/reference.jpeg", new JpegBitmapEncoder { QualityLevel = 92 });

            void AddTexture(string id, string path, BitmapEncoder encoder)
            {
                using var bytes = new MemoryStream();
                encoder.Frames.Add(BitmapFrame.Create(pixels));
                encoder.Save(bytes);
                var entry = Entry(path, bytes.ToArray());
                service.AddFilesToPack(references, [entry]);
                _files.Add(id, entry.PackFile);
            }
        }
        Add("Kitbash_Editor", KarlDataset, KarlMesh);
        Add("BatchMountMesh", "Rome_Man_And_Shield_Pack", "variantmeshes/variantmeshes/_variantmodels/horse/bodyparts/default_horse_b.rigid_model_v2");
        Add("AnimationKeyFrame_Editor", KarlDataset, IdleAnimation);
        Add("Twui_Editor", "twui_pack", "ui/campaign ui/dlc25_bog_main.twui.xml");
        var campaign = Path.Combine(dataRoot, "../Editors/CampaignAnimationSetEditor/Test.CampaignAnimationSetEditor/Fixtures/cam_hu6_gor_axe.bin");
        if (File.Exists(campaign))
        {
            var entry = Entry("animations/campaign/cam_hu6_gor_axe.bin", File.ReadAllBytes(campaign));
            service.AddFilesToPack(references, [entry]);
            _files.Add("XML_CampaginBin_Edtior", entry.PackFile);
            Notes.Add("XML_CampaginBin_Edtior: in-memory copy of the host's cam_hu6_gor_axe.bin test fixture.");
        }
        else
            Notes.Add("XML_CampaginBin_Edtior: the checked-out host test fixture cam_hu6_gor_axe.bin is unavailable.");

        var populatedEmitter = visualBatch ? """
                  <curve_property name="Scale" quality="0">x_min,8405056,1;0.0,0.15,linear,linear,-0.05,0.0,0.05,0.0,0;0.45,0.92,sine,sine,-0.05,0.0,0.05,0.0,0;1.0,0.38,linear,linear,-0.05,0.0,0.05,0.0,0|x_max,16728128,1;0.0,0.4,linear,linear,-0.05,0.0,0.05,0.0,0;1.0,1.25,linear,linear,-0.05,0.0,0.05,0.0,0:x,1;0,1</curve_property>
                  <property name="WorldSpace" quality="0" value="true"/>
            """ : "";
        var effect = Entry("vfx/appearance-qa.xml", Encoding.UTF8.GetBytes($"""
            <vfx revision="2" construction_type="1" enable_in_ted="false">
              <emitters>
                <emitter type="continuous_mesh" id="preview">
                  <ranged_property name="LifeTime" quality="0" min="0.10" max="0.20"/>
            {populatedEmitter}
                </emitter>
              </emitters>
              <behaviour_chains/>
              <effect_render_stacks/>
            </vfx>
            <vfx_references/>
            <editor_data/>
            """));
        service.AddFilesToPack(editPack, [effect]);
        _files.Add("Vfx_Editor", effect.PackFile);
        Notes.Add("Vfx_Editor: in-memory XML effect with one emitter. Vanilla effect and fragment assets are unavailable.");
        if (visualBatch)
            Notes.Add("Batch 2: BMD, CSC and VFX load the checked-out Karl Franz mesh through their native commands. VFX includes two curve channels; game-only effect templates and CSC porthole art are unavailable.");
        if (batchMetadata != null)
            AddBatchMetadata(editPack, batchMetadata);
        if (documentBatch)
            AddDocumentFixtures(editPack);
        Notes.Add("Csc_Editor: created a scene and a point light through the native commands. Optional porthole textures require the game packs.");
        AddSceneTextures(Path.Combine(dataRoot, KarlDataset));
        var karlRoot = Path.Combine(dataRoot, KarlDataset);
        Add("KitbashWsModel", KarlDataset, Path.ChangeExtension(KarlMesh, ".wsmodel"));
        var materials = Path.Combine(karlRoot, Path.GetDirectoryName(KarlMesh)!, "materials");
        if (Directory.Exists(materials))
        {
            var entries = Directory.EnumerateFiles(materials, "*.xml.material")
                .Select(path => Entry(Path.GetRelativePath(karlRoot, path), File.ReadAllBytes(path))).ToList();
            service.AddFilesToPack(references, entries);
            Notes.Add($"Kitbash: Karl Franz WSModel plus {entries.Count} original material definitions.");
        }
        var twuiRoot = Path.Combine(dataRoot, "twui_pack");
        if (Directory.Exists(twuiRoot))
        {
            var extras = Directory.EnumerateFiles(twuiRoot, "*", SearchOption.AllDirectories)
                .Where(path => !path.EndsWith(".twui.xml", StringComparison.OrdinalIgnoreCase))
                .Select(path => Entry(Path.GetRelativePath(twuiRoot, path), File.ReadAllBytes(path))).ToList();
            service.AddFilesToPack(references, extras);
        }
        references.IsReadOnly = true;

        void AddSceneTextures(string dataset)
        {
            if (!Directory.Exists(dataset))
                return;
            foreach (var absolute in Directory.EnumerateFiles(dataset, "*.dds", SearchOption.AllDirectories))
            {
                var path = Path.GetRelativePath(dataset, absolute);
                if (path.Replace('\\', '/') != Texture)
                    service.AddFilesToPack(references, [Entry(path, File.ReadAllBytes(absolute))]);
            }
        }

        void Add(string id, string dataset, string relativePath)
        {
            var path = Path.Combine(dataRoot, dataset, relativePath);
            if (!File.Exists(path))
            {
                Notes.Add($"{id}: checkout fixture missing at Data/{dataset}/{relativePath}; photographed the normal empty state.");
                return;
            }
            var entry = Entry(relativePath, File.ReadAllBytes(path));
            service.AddFilesToPack(references, [entry]);
            _files.Add(id, entry.PackFile);
            Notes.Add($"{id}: in-memory file Data/{dataset}/{relativePath}");
        }
    }

    public static void RegisterDebugView(IEditorDatabase database)
    {
        if (database.GetEditorInfos().Any(info => info.Id.Value == "Twui_Editor"))
            return;
        // The host registers this exact view/model pair only when a debugger is attached.
        var twui = AppDomain.CurrentDomain.GetAssemblies().Single(assembly => assembly.GetName().Name == "Editors.Twui");
        var view = twui.GetType("Editors.Twui.Editor.Presentation.TwuiMainView", true)!;
        var model = twui.GetType("Editors.Twui.Editor.TwuiEditor", true)!;
        database.Register(new EditorInfo(new EditorId("Twui_Editor"), "Twui Editor", view, model));
    }

    public void Load(EditorInfo info, IEditorInterface editor)
    {
        if (info.Id.Value is "Csc_Editor" or "BMD_Editor")
        {
            Execute(editor, "NewCommand");
            Execute(editor, "AddPointLightCommand");
            return;
        }
        if (info.Id.Value is "AnimationKeyFrame_Editor" or "SuperView_Editor" && editor is EditorHostBase host)
        {
            LoadScene(editor, host);
            return;
        }
        if (editor is not IFileEditor fileEditor || !_files.TryGetValue(info.Id.Value, out var file))
            return;
        fileEditor.LoadFile(file);
        if (info.Id.Value == "AnimationPack_Editor")
        {
            var entries = AnimationPackItems(editor);
            entries.SelectedItem = entries.PossibleValues.First();
        }
        if (info.Id.Value == "VisualSkeletonEditor" &&
            editor.GetType().GetProperty("Bones")?.GetValue(editor) is IEnumerable bones)
            editor.GetType().GetProperty("SelectedBone")!.SetValue(editor, bones.Cast<object>().FirstOrDefault());
        if (info.Id.Value == "Vfx_Editor" && editor.GetType().GetProperty("LoadError")?.GetValue(editor) is string vfxError)
            throw new InvalidOperationException(vfxError);
    }

    public void LoadSkeletonReference(EditorHostBase editor) =>
        _scopes.GetRequiredService<SceneObjectEditor>(editor).SetMesh(editor.SceneObjects[0].Data, ModelSample, updateSkeleton: false);

    public void LoadBatch(EditorInfo info, EditorHostBase editor)
    {
        var camera = _scopes.GetRequiredService<ArcBallCamera>(editor);
        camera.LookAt = new Microsoft.Xna.Framework.Vector3(0, 1.1f, 0);
        camera.Pitch = -0.18f;
        camera.Yaw = 0.22f;
        camera.Zoom = info.Id.Value == "AnimationRetarget_Editor" ? 8.4f : 5.5f;
        if (info.Id.Value is not ("MountTool_Editor" or "AnimationRetarget_Editor"))
        {
            Load(info, editor);
            if (info.Id.Value == "SuperView_Editor")
                _scopes.GetRequiredService<SceneObjectEditor>(editor).SetMetaFile(editor.SceneObjects[0].Data, null, _files["BatchEffects"]);
            return;
        }

        if (!_files.TryGetValue("Kitbash_Editor", out var mesh) ||
            !_files.TryGetValue("VisualSkeletonEditor", out var skeleton) ||
            !_files.TryGetValue("AnimationKeyFrame_Editor", out var animation))
            throw new InvalidOperationException("The animation editor fixtures are missing.");

        var scene = _scopes.GetRequiredService<SceneObjectEditor>(editor);
        foreach (var model in editor.SceneObjects.Take(info.Id.Value == "MountTool_Editor" ? 1 : 2))
        {
            scene.SetMesh(model.Data, mesh);
            scene.SetSkeleton(model.Data, skeleton);
            scene.SetAnimation(model.Data, animation, _packs.GetFullPath(animation));
        }
        if (info.Id.Value == "MountTool_Editor" && _files.TryGetValue("BatchMountMesh", out var mount))
        {
            scene.SetMesh(editor.SceneObjects[1].Data, mount);
            // The checkout contains the mesh without its horse textures.
            editor.SceneObjects[1].Data.ShowMesh.Value = false;
        }
    }

    private void AddBatchMetadata(IPackFileContainer pack, MetaDataFileParser parser)
    {
        var effect = (Effect_v12)parser.CreateDefault("EFFECT_12");
        effect.VfxName = "appearance-qa";
        effect.StartTime = 0.25f;
        effect.EndTime = 2.5f;
        effect.NodeIndex = 7;
        effect.Tracking = true;
        effect.Position = new Microsoft.Xna.Framework.Vector3(0.1f, 0.25f, -0.15f);
        var rotation = Microsoft.Xna.Framework.Quaternion.CreateFromYawPitchRoll(0.15f, 0.25f, 0);
        effect.Orientation = new Microsoft.Xna.Framework.Vector4(rotation.X, rotation.Y, rotation.Z, rotation.W);
        var alternate = (Effect_v11)parser.CreateDefault("EFFECT_11");
        alternate.VfxName = effect.VfxName;
        alternate.StartTime = 0.5f;
        alternate.EndTime = 2.75f;
        alternate.NodeIndex = 7;
        var metadata = new ParsedMetadataFile { Version = 2, Attributes = [effect, alternate] };
        var asset = Entry("animations/appearance-qa.meta", parser.GenerateBytes(metadata.Version, metadata));
        _packs.AddFilesToPack(pack, [asset]);
        _files.Add("BatchEffects", asset.PackFile);
        Notes.Add("Super View Batch 1: the native META serializer and loader round-trip EFFECT_12 and EFFECT_11 against the in-memory VFX.");
    }

    public static void SetInvalidAnimationPackFilter(IEditorInterface editor)
    {
        var items = AnimationPackItems(editor);
        items.Filter = "[";
        if (items.FilterValid)
            throw new InvalidOperationException("The invalid filter did not reach the host validator.");
    }

    public Rmv2MeshNode KitbashMesh(IEditorInterface editor, int index = 0)
    {
        var scene = _scopes.GetRequiredService<SceneManager>(editor);
        return scene.GetEnumeratorConditional(node => node is Rmv2MeshNode).OfType<Rmv2MeshNode>().ElementAt(index);
    }

    public void ClearKitbashSelection(IEditorInterface editor) =>
        _scopes.GetRequiredService<SelectionManager>(editor).CreateSelectionSate(GeometrySelectionMode.Object, null!);

    public void SelectKitbashMesh(IEditorInterface editor, int index = 0)
    {
        var mesh = KitbashMesh(editor, index);
        var manager = _scopes.GetRequiredService<SelectionManager>(editor);
        var selection = (ObjectSelectionState)manager.CreateSelectionSate(GeometrySelectionMode.Object, mesh);
        selection.ModifySelectionSingleObject(mesh, onlyRemove: false);
    }


    internal static FilterCollection<IAnimationPackFile> AnimationPackItems(IEditorInterface editor) =>
        (FilterCollection<IAnimationPackFile>)editor.GetType().GetProperty("AnimationPackItems")!.GetValue(editor)!;

    internal static void Execute(IEditorInterface editor, string property)
    {
        if (editor.GetType().GetProperty(property)?.GetValue(editor) is not ICommand command || !command.CanExecute(null))
            throw new InvalidOperationException($"The fixture cannot run {property} for {editor.GetType().Name}.");
        command.Execute(null);
    }

    private void LoadScene(IEditorInterface editor, EditorHostBase host)
    {
        if (!_files.TryGetValue("Kitbash_Editor", out var mesh) ||
            !_files.TryGetValue("VisualSkeletonEditor", out var skeleton) ||
            !_files.TryGetValue("AnimationKeyFrame_Editor", out var animation))
            return;

        var model = host.SceneObjects.First().Data;
        var scene = _scopes.GetRequiredService<SceneObjectEditor>(editor);
        scene.SetMesh(model, mesh);
        scene.SetSkeleton(model, skeleton);
        scene.SetAnimation(model, animation, _packs.GetFullPath(animation));
        if (model.AnimationClip == null)
            throw new InvalidOperationException("The scene did not accept the fixture animation.");
        if (editor.GetType().GetProperty("HasAnimation")?.GetValue(editor) is { } flag &&
            flag.GetType().GetProperty("Value")?.GetValue(flag) is false)
            throw new InvalidOperationException("The Keyframe editor did not enable its loaded-animation controls.");
    }

    private static NewPackFileEntry Entry(string relativePath, byte[] bytes) =>
        new(Path.GetDirectoryName(relativePath) ?? "", PackFile.CreateFromBytes(Path.GetFileName(relativePath), bytes));
}
