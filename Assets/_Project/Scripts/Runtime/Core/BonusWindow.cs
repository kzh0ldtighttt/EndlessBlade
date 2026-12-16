/// <summary>표시가 뜬 뒤 제한 시간 안에 한 번만 받을 수 있는 보너스(순수 로직).</summary>
public struct BonusWindow
{
    float _openedAt;
    bool _open;

    public void Open(float now) { _openedAt = now; _open = true; }

    /// <summary>now(입력 순간)가 뜬 시점부터 seconds 이내면 true. 성공하든 늦든 이 표시의 보너스는 끝난다.</summary>
    public bool Claim(float now, float seconds)
    {
        bool claimed = _open && now - _openedAt <= seconds;
        _open = false;
        return claimed;
    }
}
