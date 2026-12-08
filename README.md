# AssetEditor plugin template

A working sample plugin for [AssetEditor](https://github.com/donkeyProgramming/TheAssetEditor), to copy when starting
your own. It adds a text editor for `.hello` files, a 3D editor, a menu, a setting and a startup task.

## Set up

Click **Use this template** at the top of this page to make your own repo. Make it public if you want to share the
plugin.

You need Windows, [Git](https://git-scm.com) and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

AssetEditor's source comes along as a submodule, because plugins are built against it. Some of its files have long
names, so let Git use long paths first:

```
git config --global core.longpaths true
git clone --recurse-submodules --shallow-submodules <your repo's address>
```

If you already cloned without the submodule, run `git submodule update --init --depth 1`.

## Try it

Run `run.cmd`. It builds AssetEditor and the plugin, then starts AssetEditor with the plugin loaded. The first build
takes a few minutes. The two editors are under **Tools**, and **Settings > Plugins** lists the plugin.

Close AssetEditor before you build again, because it keeps the plugin's DLL open.

To run the tests: `dotnet test HelloEditor.sln`

## Make it yours

1. Rename the `HelloEditor` and `Test.HelloEditor` folders and projects, the solution, and the namespaces. The DLL is
   named after the project, and two plugins with the same DLL name can't load together, so pick a distinctive name.
2. Set the id, name, description, author and version in the `.csproj`. The id must match the one in `HelloPlugin.cs`,
   and no other plugin may use it. Don't change it once people have your plugin.
3. Change the editor ids in `HelloPlugin.cs`, and the matching keys in the `Language_*.json` files.
4. Remove the parts you don't need.
5. Put your name in `LICENSE`.

What each part does, and what else a plugin can add, is in AssetEditor's
[plugin developer guide](https://github.com/donkeyProgramming/TheAssetEditor/blob/master/AiDocumentation/plugin-developer-guide.md).

## Publish a release

GitHub builds and tests the plugin each time you push to `main`. To publish a version:

1. Set `Version` in the `.csproj`, commit it and push it.
2. Push a tag for that version, with a `v` in front:

```
git tag v1.2.0
git push origin v1.2.0
```

A few minutes later, your repo has a release with the plugin as a zip. If the build or a test fails, or the tag doesn't
match `Version`, nothing is published, and the **Actions** tab says why.

To install it, people unzip it into `%USERPROFILE%\AssetEditor\Plugins\<plugin id>\`, so that `plugin.json` is directly
in that folder, and restart AssetEditor.

Once a version is out, don't replace its files. Publish a new version instead.

## Get it listed

To add your plugin to the [plugin list](https://theasseteditorgroup.github.io/TheAssetEditor-Plugins/), open one pull
request on [TheAssetEditor-Plugins](https://github.com/TheAssetEditorGroup/TheAssetEditor-Plugins#add-your-plugin). The
list finds your later releases by itself.

## When a new AssetEditor comes out

AssetEditor's code changes between releases, so plugins usually need a rebuild for each one. In your repo, go to
**Actions > Update AssetEditor > Run workflow**. It moves the submodule to the newest AssetEditor release on a new
branch, builds and tests the plugin, and opens a pull request with the result.

GitHub doesn't let workflows open pull requests by default. Either turn on **Settings > Actions > General > Allow GitHub
Actions to create and approve pull requests**, or use the link that the finished run shows.

Passing the tests doesn't prove that the plugin works, so try it before you merge and publish a new version:

```
git fetch
git switch asseteditor-<release tag>
git submodule update --init --depth 1
run.cmd
```
