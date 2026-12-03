# Workflow

How work arrives in the project and how to land it cleanly. The folder layout itself — and where a
new file goes — is in [CLAUDE.md](../CLAUDE.md#how-the-project-is-laid-out).

## Merging Carstenz's pushes

Carstenz also pushes to `redesign` (stage-select map art, level layouts), often from a tree older
than the current layout. After merging their work:

1. **Check new files against the layout.** Anything at the `Assets/` root or in a type folder that
   no longer exists goes where the layout says, moved inside Unity (or with
   `AssetDatabase.MoveAsset`) so references survive. The 8 Oct 2026 terrain landed as
   `Assets/New Terrain.asset`; it now lives at `Assets/Terrain/ChooseStage TerrainData.asset`.
2. **Check every GUID they reference exists.** An asset-pack prefab can arrive without its
   material — `Prefab/StageSelect/vfx_Tornado_01` still renders magenta because its particle
   material was never pushed.
3. **Untick *Import Cameras* and *Import Lights* on any new FBX.** Blender exports carry the Blender
   scene's camera and lights, and an imported camera renders over the game — `plane1.fbx`'s hid the
   whole stage-select map until 1 Oct 2026.
4. **Check shared assets they touched.** A commit about one scene can change something every scene
   uses: the 8 Oct terrain commit also turned the shared post-processing filter pink
   ([look](look.md#post-processing-and-palette)).
5. **Check empty folders.** Git can carry a folder's `.meta` without the folder's files — the 8 Oct
   commit added an empty `Model/Environment/Select Stage/`.
6. **Check an FBX's texture names match real files.** Embedded materials find their texture *by
   file name*: next to the model first, then by a project-wide search. A copy saved as
   `carry on color palate2 1.png` matches nothing, so 11 of the 17 FBX in
   `Model/Environment/Individual Assets/` imported plain white. Only `DepartureBoard` was remapped
   by hand. Worse, once a same-named file appears anywhere (level1.fbx brought
   `Model/Level/carry on color palate2.png`, a *different* palette), any reimport silently grabs it.
   A machine with an older Library keeps the white import, so two machines show different results.
   Name the texture exactly as the FBX asks, or remap it explicitly in the Materials tab. Fixed 17 Oct
   2026: the file is renamed to `carry on color palate2.png` (it is the 64×64 palette these models
   were painted against; `Model/Level/`'s file of the same name gives 5 of them different colours),
   and `ScanningTable` remaps `Texture_airport256b` to `Model/Environment/StageSelect/texture/`.

## Unity MCP (connecting Claude Code)

Since 3 Dec 2026 Claude Code talks to the Editor through **Unity's own MCP server**, shipped in the
`com.unity.ai.assistant` package (2.23.0-pre.1). It replaces the Coplay `com.coplaydev.unity-mcp`
GitHub package and its HTTP server on `127.0.0.1:8080`, which had to be started by hand each session.

- **Nothing to start.** The bridge starts with the Editor. Its status (Running/Stopped) and a
  **Start** button are in **Edit ▸ Project Settings ▸ AI ▸ Unity MCP Server**.
- **Claude Code launches a relay, not a URL.** When Unity opens a project it installs the relay to
  `~/.unity/relay/`, and Claude Code runs it over stdio. The entry is local scope (private to each
  machine, kept in `~/.claude.json`), added from the project root with:

  ```bash
  claude mcp add unity-mcp -s local -- \
    "$HOME/.unity/relay/relay_mac_arm64.app/Contents/MacOS/relay_mac_arm64" \
    --mcp --project-path "$PWD"
  ```

  On an Intel Mac use `relay_mac_x64`, on Windows `%USERPROFILE%\.unity\relay\relay_win.exe`. The
  **Integrations** section of the same settings page can write this config for you.
  `--project-path` makes the relay attach to *this* project when several Editors are open.
- **Approve the first connection.** A new client shows under **Pending Connections** on the
  settings page; select **Allow**. Approved clients reconnect on their own afterwards.
- **Tools are named `Unity.*`** (`Unity.ManageScene`, `Unity.ManageGameObject`, `Unity.ManageAsset`,
  `Unity.ReadConsole`…) and appear in Claude Code as `mcp__unity-mcp__…`. The Coplay tool names
  (`execute_code`, `manage_asset`…) and the `unity-mcp-skill` skill belong to the old server.
- **Don't call `get_components` on Canvas or UI objects.** Unity documents that it can freeze or
  crash the Editor (unbounded serialization on `Canvas`, `CanvasScaler`, `GraphicRaycaster`,
  `RectTransform`).
- **If it won't connect:** check the bridge says Running, that the relay binary exists in
  `~/.unity/relay/`, and that the config has `--mcp`; then restart Unity and Claude Code.
- Unity marks this MCP server *deprecated* in favour of the Unity CLI, but it is the supported path
  in the package version we use.

## Layout history

- **There is no `New…` prefab folder anymore.** The old `Environment` / `Decoration` sets were
  retired in July 2026 and the `NewEnvironment` / `NewDecoration` folders took their names.
- **30 Sep 2026** moved `Shader/Water.mat` → `Material/World/` and `Prefab/Vfx/vfx_Tornado_01` →
  `Prefab/StageSelect/`; VFX prefabs go by area since then, never into a type folder.
- **22 Sep 2026** (`0f39a36`) moved `Level2` into `Scenes/Archive/` while it stayed live, and deleted
  the `Test` decoration-staging scene ([levels](scenes/levels.md#archived-scenes)).

## Git hygiene

- Never commit secrets or build artifacts. `.gitignore` covers `Library/`, `Temp/`, `*.csproj`,
  `*.sln`, `*.slnx`, builds and logs. `*.slnx` (the IDE package's newer solution format) was only
  added on 30 Sep 2026, after `Carry-On.slnx` had been committed in `9f2313a` — so the file is still
  tracked and shows as modified whenever Unity regenerates it. `git rm --cached Carry-On.slnx`
  stops that.
- `Assets/Screenshots/` is git-ignored: MCP and debug captures. Comparison images for a consult go
  in `Assets/Screenshots/Consult/`.
