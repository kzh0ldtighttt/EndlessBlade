using UnityEngine;

/// <summary>마지막 타격 뒤 원석 → 칼날 메시 교차(0 = 원석만, 1 = 칼날만). 원석을 투명 재질로 바꿔 HeatGlow가 불투명도를 낮추고,
/// 칼날은 처음부터 최종 모양 그대로 켜져 있다(실루엣이 같아 모양 변화 없음). 끝나면 원석을 끈다.</summary>
public sealed class OreFade
{
    readonly Renderer _rock;
    bool _done;

    public OreFade(Renderer rock, Material fadeMaterial)
    {
        _rock = rock;
        var mats = rock.sharedMaterials;
        for (int i = 0; i < mats.Length; i++) mats[i] = fadeMaterial;
        rock.sharedMaterials = mats;   // PropertyBlock(표면 텍스처·열색)은 그대로 남는다
    }

    public void Apply(float progress)
    {
        if (progress >= 1f) Dispose();
    }

    public void Dispose()
    {
        if (_done) return;
        _done = true;
        if (_rock) _rock.enabled = false;
    }
}
