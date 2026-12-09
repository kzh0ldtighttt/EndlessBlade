using System;
using System.Collections.Generic;

/// <summary>저장되는 검 한 자루 (명세 04). 정체성은 bladeInstanceId에 연결된다.</summary>
[Serializable]
public class SwordRecord
{
    public string swordId;
    public string bladeInstanceId;
    public string bladePartId;
    public string guardPartId, handlePartId, ornamentPartId;
    public float ornamentPosX, ornamentPosY, ornamentPosZ, ornamentRotY;
    public string swordName;
    public float mastery;
    public int reforgeLevel;       // 재단조 상태
    public float sharpness;        // 연마로 회복되는 현재 예리도
    public List<string> history = new List<string>();
}

[Serializable]
public class SaveData
{
    public List<SwordRecord> swords = new List<SwordRecord>();
    public string activeSwordId;
    // 훈련 상태 (명세 06)
    public string trainingSwordId;
    public float trainingPower;
    public long trainingStartUnix;
    public long lastSettledUnix;
}
