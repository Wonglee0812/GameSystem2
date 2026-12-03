using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// One place to build the three course games (Wong, 2026-12-02). Each game gets its own scene list, product name
/// and version, and is built for PC (Windows 64-bit) and the web (WebGL), then zipped for itch.io.
/// Output: Desktop/GameSystem/Builds/&lt;Game&gt;_&lt;PC|Web&gt;_v&lt;version&gt;/ plus a .zip next to it.
/// Progress is written to Desktop/GameSystem/progress/last_build.txt (a long web build outlives the editor call).
/// Menu: "Game Systems/Build All (PC + Web)". The scene list and product name are put back afterwards.
/// </summary>
public static class GameBuilds
{
    struct Game
    {
        public string name, file, version;
        public string[] scenes;
    }

    static readonly Game[] Games =
    {
        new Game { name = "Poker Burst", file = "PokerBurst", version = "0.1.2",
            scenes = new[] { "Assets/Progression/Scenes/PokerTD_Menu.unity", "Assets/Progression/Scenes/PokerTD.unity" } },
        new Game { name = "Wind Pet", file = "WindPet", version = "1.0.0",
            scenes = new[] { "Assets/VirtualPet/Scenes/VirtualPet_Menu.unity", "Assets/VirtualPet/Scenes/VirtualPet.unity" } },
        new Game { name = "Brick Panic", file = "BrickPanic", version = "0.1.0",
            scenes = new[] { "Assets/BrickPanic/Scenes/BrickPanic_Menu.unity", "Assets/BrickPanic/Scenes/BrickPanic_Main.unity" } },
    };

    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../GameSystem/Builds"));
    static string Log => Path.GetFullPath(Path.Combine(Application.dataPath, "../../GameSystem/progress/last_build.txt"));

    [MenuItem("Game Systems/Build All (PC + Web)")]
    public static void BuildAll() => Run(true, true, null);

    [MenuItem("Game Systems/Build All PC")]
    public static void BuildAllPC() => Run(true, false, null);

    [MenuItem("Game Systems/Build All Web")]
    public static void BuildAllWeb() => Run(false, true, null);

    /// <summary>only = a game's file name to build just that one (null = all three).</summary>
    public static void Run(bool pc, bool web, string only)
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        Directory.CreateDirectory(Root);
        var oldScenes = EditorBuildSettings.scenes;
        string oldProduct = PlayerSettings.productName, oldVersion = PlayerSettings.bundleVersion;
        File.WriteAllText(Log, $"{DateTime.Now:HH:mm:ss} start (pc={pc}, web={web}, only={only ?? "all"})\n");
        try
        {
            if (pc) foreach (var g in Games) if (only == null || only == g.file) Build(g, BuildTarget.StandaloneWindows64);
            if (web) foreach (var g in Games) if (only == null || only == g.file) Build(g, BuildTarget.WebGL);
        }
        finally
        {
            EditorBuildSettings.scenes = oldScenes;
            PlayerSettings.productName = oldProduct;
            PlayerSettings.bundleVersion = oldVersion;
            File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} ALL DONE\n");
        }
    }

    static void Build(Game g, BuildTarget target)
    {
        bool isWeb = target == BuildTarget.WebGL;
        string folder = Path.Combine(Root, $"{g.file}_{(isWeb ? "Web" : "PC")}_v{g.version}");
        PlayerSettings.productName = g.name;
        PlayerSettings.bundleVersion = g.version;
        var list = new EditorBuildSettingsScene[g.scenes.Length];
        for (int i = 0; i < list.Length; i++) list[i] = new EditorBuildSettingsScene(g.scenes[i], true);
        EditorBuildSettings.scenes = list;

        // switch the editor to the target first and wait for it (building a different target than the active one
        // gave result "Unknown" while the switch was still running, 2026-12-02)
        if (EditorUserBuildSettings.activeBuildTarget != target)
        {
            File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} switching platform to {target} ...\n");
            bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(isWeb ? BuildTargetGroup.WebGL : BuildTargetGroup.Standalone, target);
            File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} switch {(ok ? "done" : "FAILED")}\n");
        }
        File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} building {g.name} {(isWeb ? "Web" : "PC")} -> {folder}\n");
        var options = new BuildPlayerOptions
        {
            scenes = g.scenes,
            target = target,
            targetGroup = isWeb ? BuildTargetGroup.WebGL : BuildTargetGroup.Standalone,
            locationPathName = isWeb ? folder : Path.Combine(folder, g.file + ".exe"),
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;
        File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss}   result {s.result}, errors {s.totalErrors}, {s.totalSize / 1048576f:0.0} MB, {s.totalTime.TotalMinutes:0.0} min\n");
        if (s.result != BuildResult.Succeeded) return;

        // zip for itch.io (index.html / the exe at the root of the zip; Burst debug info left out)
        string zip = folder + ".zip";
        if (File.Exists(zip)) File.Delete(zip);
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(folder.Length + 1).Replace('\\', '/');
                if (rel.Contains("_BurstDebugInformation_DoNotShip") || rel.Contains("_BackUpThisFolder_ButDontShipItWithYourGame")) continue;
                z.CreateEntryFromFile(f, rel, System.IO.Compression.CompressionLevel.Optimal);
            }
        }
        File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss}   zip {new FileInfo(zip).Length / 1048576f:0.0} MB\n");
    }
}
