using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// 메뉴 Astera > 실행 파일 만들기. 그림은 크기를 바꾸지 않고 불러온다.
public class Setup : AssetPostprocessor
{
    const string Scene = "Assets/Scenes/Battle.unity";

    void OnPreprocessTexture()
    {
        var t = (TextureImporter)assetImporter;
        if (assetPath.Contains("/cursor/")) { t.textureType = TextureImporterType.Cursor; t.textureCompression = TextureImporterCompression.Uncompressed; return; }
        if (!assetPath.Contains("/art/")) return;
        t.npotScale = TextureImporterNPOTScale.None; t.alphaIsTransparency = true; t.wrapMode = TextureWrapMode.Clamp;
        t.textureCompression = TextureImporterCompression.CompressedHQ;
    }

    void OnPreprocessAudio()
    {   // 배경음은 압축한 채로 읽고, 효과음은 누르자마자 나도록 풀어 둔다
        var a = (AudioImporter)assetImporter; var s = a.defaultSampleSettings; bool song = assetPath.EndsWith("home.ogg") || assetPath.EndsWith("battle.ogg") || assetPath.EndsWith("boss.ogg");
        s.loadType = song ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .7f; a.defaultSampleSettings = s;
    }

    static void MakeScene()
    {
        System.IO.Directory.CreateDirectory("Assets/Scenes");
        var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var c = new GameObject("카메라").AddComponent<Camera>();
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; c.gameObject.AddComponent<AudioListener>();
        new GameObject("게임").AddComponent<Astera.UI.GameUI>();
        EditorSceneManager.SaveScene(s, Scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        PlayerSettings.productName = "Astera"; PlayerSettings.companyName = "Astera";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;   // 창 모드로 모니터 크기만큼 열면 아래쪽이 작업 표시줄에 가려진다
        PlayerSettings.resizableWindow = true;
        PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Astera/실행 파일 만들기")]
    public static void Build()
    {
        if (!System.IO.File.Exists(Scene)) MakeScene();
        PlayerSettings.runInBackground = true;
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, target = BuildTarget.StandaloneWindows64, locationPathName = System.Environment.GetEnvironmentVariable("ASTERA_OUT") ?? "Build/Astera/Astera.exe" });
        Debug.Log("[점검] 빌드 " + r.summary.result + ", 오류 " + r.summary.totalErrors + "개");
        if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
