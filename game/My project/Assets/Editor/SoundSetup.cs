using UnityEditor;
using UnityEngine;

/// <summary>
/// [Salmon > Setup Sound] : Assets/Audio의 소리 파일 가져오기 설정 + Resources/SoundLibrary.asset 생성 (12.28 회의 C).
///   효과음: Decompress On Load / 배경음: Streaming. 둘 다 2D로 재생(SoundManager)
/// 다시 실행하면 가져오기 설정과 기본 연결을 다시 맞춘다(크기 값은 유지).
/// batchmode: ... -executeMethod SoundSetup.Setup
/// </summary>
public static class SoundSetup
{
    private const string LibraryPath = "Assets/Resources/SoundLibrary.asset";
    private const string Dir = "Assets/Audio/";
    // 기획팀 파일 (document/회의내용/effect_bgm). 쓰임은 12.28_작업정리.md C 기본안
    private const string Bgm = Dir + "eco-art-crimson-skies-vlog-rock-bgm-295529.mp3";
    private const string Jump = Dir + "jump-square-wave-bloop.mp3";
    private const string Bear = Dir + "universfield-bear-growl-191995.mp3";
    private const string Fisherman = Dir + "chieuk-minecraft-villager-289282.mp3";
    private const string Hit = Dir + "bithuh-vine-boom-392646.mp3";
    private const string Win = Dir + "freesound_community-level-win-6416.mp3";

    [MenuItem("Salmon/Setup Sound")]
    public static void Setup()
    {
        foreach (var p in new[] { Jump, Bear, Fisherman, Hit, Win }) Import(p, AudioClipLoadType.DecompressOnLoad);
        Import(Bgm, AudioClipLoadType.Streaming);

        var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
        if (!lib) { lib = ScriptableObject.CreateInstance<SoundLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
        lib.bgm = Load(Bgm); lib.jump = Load(Jump); lib.bearSwing = Load(Bear); lib.fishermanDive = Load(Fisherman);
        lib.salmonHit = Load(Hit); lib.salmonDie = Load(Hit); lib.win = Load(Win);
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Sound] {LibraryPath} 생성/갱신");
    }

    private static void Import(string path, AudioClipLoadType loadType)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (!importer) { Debug.LogError($"[Sound] 소리 파일이 없습니다: {path}"); return; }
        var s = importer.defaultSampleSettings;
        s.loadType = loadType;
        s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = loadType == AudioClipLoadType.Streaming ? .7f : 1f;
        importer.defaultSampleSettings = s;
        importer.forceToMono = false; importer.loadInBackground = loadType == AudioClipLoadType.Streaming;
        importer.SaveAndReimport();
    }

    private static AudioClip Load(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);
}
