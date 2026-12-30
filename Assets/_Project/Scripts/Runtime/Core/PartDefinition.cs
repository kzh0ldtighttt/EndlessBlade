using System;
using UnityEngine;

public enum PartSlot { Blade, Guard, Handle, Ornament }

/// <summary>결합 시 어떤 재질의 소리를 낼지.</summary>
public enum PartSound { Metal, Gem, Soft, None }

/// <summary>
/// 파츠 정의 데이터. 모델마다 부착 방식이 다르므로 소켓/플러그를 데이터로 가진다
/// (에디터의 Part Socket Editor로 편집, 런타임은 읽기만 한다).
/// </summary>
[CreateAssetMenu(menuName = "EndlessBlade/Part Definition")]
public class PartDefinition : ScriptableObject
{
    public string partId;
    public string displayName;
    public PartSlot slot;
    public GameObject prefab;
    public Vector3 scale = Vector3.one;       // 검 안에서의 크기
    public PartSound attachSound = PartSound.Metal;   // 결합 효과음 재질 (보석·가죽 등 비금속은 금속 소리 금지)
    public Color tint = Color.white;                  // 파츠 색 톤(원본 텍스처에 곱함)
    public bool sparkle;                              // 보석처럼 반짝이는 파츠
    public Color sparkleColor = new Color(0.75f, 0.45f, 1f);
    [Range(0f, 1f)] public float metallic = 0.1f;    // 광택: 금속성
    [Range(0f, 1f)] public float roughness = 0.65f;    // 광택: 거칠기(낮을수록 반짝임)
    [Tooltip("염색대에서 색을 바꿀 재질 슬롯(중립색 텍스처). -1 = 염색할 수 없음")]
    [Min(-1)] public int dyeSlot = -1;
    public Texture undyedTexture;             // 염색 안 한 동안 염색 슬롯에 쓰는 원래 색 텍스처
    public Color undyedColor = Color.white;   // 염색 화면에서 원래 색을 나타내는 칩 색
    public AttachPoint plug;                  // 이 파츠가 소켓에 끼워지는 점 (칼날은 사용 안 함)
    public AttachPoint[] sockets;             // 이 파츠가 다른 파츠를 받는 자리
    public BladeFit fit;                      // 칼날 전용: 이 칼날에 맞춘 부착 위치(없으면 각 파츠의 sockets)
    [Tooltip("칼날 전용: 특수 검의 완제 도안에 지정한 가드·손잡이. 이것만 붙는다. 비우면 일반 검(모두 붙음)")]
    public PartDefinition[] signature = Array.Empty<PartDefinition>();
    public Vector3 grip;                      // 핸들 전용: 손바닥에 닿는 쥐는 부분 가운데(파츠 로컬, 메시 단위)
    public float gripRadius;                  // 핸들 전용: 쥐는 부분 반지름(메시 단위, 손가락이 감싸는 굵기)
    [Tooltip("칼날 전용: 슴베(가드를 끼우는 막대)와 날 몸체의 경계. 칼날 전체 길이 비율(0 = 슴베 끝, 1 = 칼끝). 연마·담금질은 이 위쪽 몸체만")]
    [Range(0f, 0.5f)] public float tang;
    public Texture2D grindIcon;               // 칼날 전용: 연마도 아이콘 마스크(도안서 윤곽의 칼날 부분, 칼끝 오른쪽, 읽기 가능)
    public SwordStats baseStats;

    /// <summary>특수 검 칼날: 일반 제작·수주에 나오지 않고 수리 의뢰로만 들어온다.</summary>
    public bool IsSpecial => signature.Length > 0;

    /// <summary>이 칼날의 검에 part를 붙일 수 있음(조립 후보 표시·부착·의뢰 구성이 함께 쓰는 규칙). 보석은 가드가 받으므로 막지 않음.</summary>
    public bool Takes(PartDefinition part) => !IsSpecial || part.slot == PartSlot.Ornament || Array.IndexOf(signature, part) >= 0;
}
