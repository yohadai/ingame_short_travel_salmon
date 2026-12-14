using UnityEngine;

/// <summary>
/// 강바닥 트랙의 중심선 (실행 중에도 쓰는 공용 식). 맵 생성(SalmonMapBuilder)과 연어 끼임 복구(SalmonStatus)가 같이 쓴다.
/// 시작 구간(z &lt; SafeEnd)은 x = 0 직선, 이후 완만하게 구불구불(최대 약 ±7 m).
/// 식을 바꾸면 맵을 다시 만들어야(Salmon > Build Map) 지형과 맞는다.
/// </summary>
public static class RiverPath
{
    /// 평평한 시작 구간(태초마을)이 끝나는 z
    public const float SafeEnd = 25f;

    public static float CenterX(float z)
    {
        float t = Mathf.Clamp01((z - SafeEnd) / 25f);
        return t * (Mathf.Sin(z * 0.022f) * 5f + Mathf.Sin(z * 0.057f + 1.3f) * 2f);
    }
}
