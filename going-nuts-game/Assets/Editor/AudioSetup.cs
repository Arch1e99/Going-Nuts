using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Going Nuts: puts a GN_Audio object with GameAudio into the open scene and fills in the clips from Assets/Audio.
public static class AudioSetup
{
    const string RootName = "GN_Audio";
    const string MusicDir = "Assets/Audio/Music";
    const string SfxDir = "Assets/Audio/SFX";

    [MenuItem("Going Nuts/Подключить звуки", false, 4)]
    public static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (go == null)
        {
            go = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(go, "Add game audio");
        }
        GameAudio audio = go.GetComponent<GameAudio>();
        if (audio == null) audio = Undo.AddComponent<GameAudio>(go);
        Undo.RecordObject(audio, "Setup game audio");

        string[] musicPaths = AssetDatabase.FindAssets("t:AudioClip", new[] { MusicDir })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
        foreach (string p in musicPaths) ConfigureImport(p, true);
        audio.musicTracks = musicPaths.Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).Where(c => c != null).ToArray();

        audio.jump = Sfx("jump");
        audio.coin = Sfx("coin-pick-up");
        audio.item = Sfx("item-pick-up");
        audio.achievement = Sfx("achievement");
        audio.death = Sfx("death");
        audio.defeat = Sfx("defeat");
        audio.windLoop = Sfx("wind_loop") ?? Sfx("wind");
        audio.windVolume = 0.25f;

        PlayerController player = Object.FindFirstObjectByType<PlayerController>();
        audio.player = player;
        audio.playerHealth = player != null ? player.GetComponent<PlayerHealth>() : null;

        EditorUtility.SetDirty(audio);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;

        string missing = string.Join(", ", new[] {
            audio.jump == null ? "jump" : null, audio.coin == null ? "coin-pick-up" : null,
            audio.item == null ? "item-pick-up" : null, audio.achievement == null ? "achievement" : null,
            audio.death == null ? "death" : null, audio.defeat == null ? "defeat" : null
        }.Where(s => s != null));
        Debug.Log("Going Nuts: звук подключен. Музыка: " + audio.musicTracks.Length + " трек(а)." +
                  (missing.Length > 0 ? " Не найдены: " + missing : "") + " Не забудь Ctrl+S.");
    }

    static AudioClip Sfx(string name)
    {
        string path = SfxDir + "/" + name + ".mp3";
        if (AssetImporter.GetAtPath(path) == null)
        {
            string guid = AssetDatabase.FindAssets(name + " t:AudioClip", new[] { SfxDir }).FirstOrDefault();
            if (guid == null) return null;
            path = AssetDatabase.GUIDToAssetPath(guid);
        }
        ConfigureImport(path, false);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    // music streams from disk, short effects are decompressed in memory so they play instantly
    static void ConfigureImport(string path, bool music)
    {
        AudioImporter imp = AssetImporter.GetAtPath(path) as AudioImporter;
        if (imp == null) return;
        AudioImporterSampleSettings s = imp.defaultSampleSettings;
        AudioClipLoadType wanted = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        bool changed = s.loadType != wanted || imp.forceToMono != !music;
        if (!changed) return;
        s.loadType = wanted;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        imp.defaultSampleSettings = s;
        imp.forceToMono = !music;
        imp.SaveAndReimport();
    }
}
