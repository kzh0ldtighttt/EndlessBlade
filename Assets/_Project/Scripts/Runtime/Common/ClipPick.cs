using UnityEngine;

/// <summary>같은 상황의 효과음 변주 고르기.</summary>
public static class ClipPick
{
    /// <summary>무작위로 고르되 바로 앞에 쓴 것(last, 처음은 -1)은 피한다. 비어 있으면 null.</summary>
    public static AudioClip Next(AudioClip[] clips, ref int last)
    {
        if (clips.Length == 0) return null;
        int i = Random.Range(0, last < 0 || clips.Length < 2 ? clips.Length : clips.Length - 1);
        if (last >= 0 && clips.Length > 1 && i >= last) i++;
        return clips[last = i];
    }
}
