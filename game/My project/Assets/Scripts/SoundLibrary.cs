using UnityEngine;

/// <summary>
/// 게임 소리 목록 (Assets/Resources/SoundLibrary.asset). 기획자가 인스펙터에서 파일·크기만 바꾸면 된다.
/// 12.28 회의: 적, 연어, 승리 효과음 + BGM. 파일 쓰임은 document/회의내용/12.28_작업정리.md C 기본안
/// </summary>
[CreateAssetMenu(menuName = "Salmon/Sound Library")]
public class SoundLibrary : ScriptableObject
{
    [Header("배경음 (타이틀부터 계속 반복)")]
    public AudioClip bgm;
    [Range(0f, 1f)] public float bgmVolume = .4f;
    [Tooltip("승리(성공) 효과음이 나는 동안 배경음을 이 비율로 줄인다")]
    [Range(0f, 1f)] public float bgmDuckOnWin = .3f;

    [Header("효과음")]
    [Range(0f, 1f)] public float sfxVolume = 1f;
    [Tooltip("연어 점프·더블점프")] public AudioClip jump;
    [Tooltip("곰이 팔을 들 때(휘두르기 시작)")] public AudioClip bearSwing;
    [Tooltip("낚시꾼이 작살 돌진할 때")] public AudioClip fishermanDive;
    [Tooltip("연어가 곰에게 맞아 날아갈 때(넉백)")] public AudioClip salmonHit;
    [Tooltip("연어 사망(낚시꾼에게 닿음 등)")] public AudioClip salmonDie;
    [Tooltip("물웅덩이 성공(실패일 때는 나지 않음)")] public AudioClip win;
}
