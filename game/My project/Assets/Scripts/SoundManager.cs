using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 소리 재생 (12.28 회의). 게임이 켜질 때 스스로 생기고(씬에 둘 필요 없음) 씬이 바뀌어도 남는다.
///   · 배경음 : 타이틀부터 반복 재생. 다시 시작·타이틀로 가도 끊기지 않는다
///   · 효과음 : 2D(거리와 상관없이 같은 크기). SoundManager.Play(Sfx.Jump) 처럼 부른다
/// 소리 파일·크기는 Resources/SoundLibrary.asset
/// </summary>
public class SoundManager : MonoBehaviour
{
    public enum Sfx { Jump, BearSwing, FishermanDive, SalmonHit, SalmonDie, Win }

    /// 재생할 때마다 알림 (테스트용)
    public static event Action<Sfx> Played;

    private static SoundManager instance;
    private SoundLibrary library;
    private AudioSource bgmSource, sfxSource;
    private Coroutine duck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (instance) return;
        var library = Resources.Load<SoundLibrary>("SoundLibrary");
        if (!library) { Debug.LogWarning("[Sound] Resources/SoundLibrary.asset이 없어 소리가 나지 않습니다 (Salmon > Setup Sound)"); return; }
        var go = new GameObject("SoundManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SoundManager>();
        instance.library = library;
        instance.bgmSource = instance.NewSource(true);
        instance.sfxSource = instance.NewSource(false);
        instance.PlayBgm();
    }

    private AudioSource NewSource(bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
        return s;
    }

    private void PlayBgm()
    {
        if (!library.bgm) return;
        bgmSource.clip = library.bgm; bgmSource.volume = library.bgmVolume; bgmSource.Play();
    }

    public static void Play(Sfx sfx)
    {
        if (!instance) return;
        AudioClip clip = instance.Clip(sfx);
        if (clip) instance.sfxSource.PlayOneShot(clip, instance.library.sfxVolume);
        if (sfx == Sfx.Win && clip) instance.Duck(clip.length);
        Played?.Invoke(sfx);
    }

    private AudioClip Clip(Sfx sfx) => sfx switch
    {
        Sfx.Jump => library.jump,
        Sfx.BearSwing => library.bearSwing,
        Sfx.FishermanDive => library.fishermanDive,
        Sfx.SalmonHit => library.salmonHit,
        Sfx.SalmonDie => library.salmonDie,
        Sfx.Win => library.win,
        _ => null,
    };

    /// 승리음이 나는 동안 배경음을 줄였다가 되돌린다
    private void Duck(float seconds)
    {
        if (duck != null) StopCoroutine(duck);
        duck = StartCoroutine(DuckRoutine(seconds));
    }

    private IEnumerator DuckRoutine(float seconds)
    {
        bgmSource.volume = library.bgmVolume * library.bgmDuckOnWin;
        yield return new WaitForSecondsRealtime(seconds);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
        {
            bgmSource.volume = Mathf.Lerp(library.bgmVolume * library.bgmDuckOnWin, library.bgmVolume, t);
            yield return null;
        }
        bgmSource.volume = library.bgmVolume; duck = null;
    }
}
