using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 트랙 적 배치 목록 (Assets/Map/TrackEnemyLayout.asset). 기획자가 인스펙터에서 숫자만 고치고
/// [Salmon > Place Track Enemies]를 다시 실행하면 Main.unity에 그대로 놓인다.
/// 위치는 강 중심선(RiverPath) 기준이라 강이 굽어도 맞는다. 방향은 빌더가 정한다(곰: 강 상류, 낚시꾼: 길과 직각으로 강 안쪽).
/// 기준 문서: document/기획서/Salmon2_곰_낚시꾼_배치_가이드라인.md
/// </summary>
public class TrackEnemyLayout : ScriptableObject
{
    public enum Kind { Bear, Fisherman }

    /// 적 크기 기본값 (12.28 회의: TrackEnemies 적 scale xyz 전부 2)
    public const float DefaultScale = 2f;

    [Serializable]
    public class Entry
    {
        [Tooltip("씬에 놓일 오브젝트 이름")]
        public string name;
        public Kind kind;
        [Tooltip("트랙 위치 z (m). 시작 평지 끝 25, 물웅덩이 앞 가장자리 약 162")]
        public float z;
        [Tooltip("강 중심선에서 좌우 거리 (m). 연어가 가는 방향 기준 + 오른쪽 / − 왼쪽. 강바닥 가장자리 ±7")]
        public float side;
        [Tooltip("크기 배율 (x·y·z 같게). 12.28 회의: 2. 발밑(피벗) 기준으로 커져서 지면에 붙은 채 커진다")]
        public float scale = DefaultScale;

        public Entry(string name, Kind kind, float z, float side, float scale = DefaultScale) { this.name = name; this.kind = kind; this.z = z; this.side = side; this.scale = scale; }
    }

    public List<Entry> entries = new List<Entry>();

    /// 가이드라인 5장 추천 초안 (곰 6, 낚시꾼 3)
    public static List<Entry> Draft() => new List<Entry>
    {
        new Entry("Bear_A",      Kind.Bear,      38f,  3.5f),  // 소개 · 곰: 왼쪽에 넓은 길
        new Entry("Fisherman_A", Kind.Fisherman, 62f, -7f),    // 소개 · 낚시꾼: 혼자
        new Entry("Bear_B",      Kind.Bear,      82f,  0f),    // 전개: 가운데
        new Entry("Bear_C",      Kind.Bear,     100f, -3.5f),  // 전개: 나란히 두 마리(강폭 막기)
        new Entry("Bear_D",      Kind.Bear,     100f,  3.5f),
        new Entry("Bear_E",      Kind.Bear,     122f, -3f),    // 비틀기: 곰 + 낚시꾼
        new Entry("Fisherman_B", Kind.Fisherman, 128f,  7f),
        new Entry("Fisherman_C", Kind.Fisherman, 147f, -7f),   // 마무리
        new Entry("Bear_F",      Kind.Bear,     152f,  3.5f),
    };
}
