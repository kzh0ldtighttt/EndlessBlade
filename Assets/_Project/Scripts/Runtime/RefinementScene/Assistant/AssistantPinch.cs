using System.Collections;
using UnityEngine;

/// <summary>볼 꼬집기(E 한 번): 조수가 멈춰 플레이어를 보고, 빈 오른손이 볼 가장자리까지 뻗어 엄지·검지로 집은 뒤 옆으로 길게 당겨 가장 늘어난 자세로 잠깐 멈춘다.
/// 손가락을 펴기 시작하는 순간 볼 그림이 바로 일반 표정으로 돌아가고(탁), 손은 HandReach.Release로 빈손 자세에 돌아온다(볼을 서서히 되감지 않음).
/// 볼 그림 3단계(잡음 → 조금 늘어남 → 더 늘어남)는 시간이 아니라 집은 손가락 사이 점이 실제로 옮겨 간 거리로 바뀐다.
/// 단계별 볼 끝 = 그림 속 늘어난 볼 끝 픽셀(tips)을 표정 판 위 월드 점으로 바꾼 것. 손은 tips[0] → tips[2]를 따라 움직이고, 다음 단계 볼 끝과의 중간을 넘으면 그림이 바뀐다.
/// 꼬집기 그림은 표정 그림보다 캔버스가 넓을 수 있어, 표정 그림이 놓이는 자리(faceRect)로 판 크기·위치를 맞춘다.</summary>
public class AssistantPinch : MonoBehaviour
{
    [SerializeField] AssistantWalker walker;
    [SerializeField] AssistantFace face;
    [Tooltip("볼을 집을 오른손")]
    [SerializeField] HandReach hand;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;
    [Tooltip("조준 판정(조수 판 앞)")]
    [SerializeField] Collider touch;
    [Tooltip("잡음 → 조금 늘어남 → 더 늘어남(같은 캔버스 크기)")]
    [SerializeField] Texture2D[] stages = new Texture2D[3];
    [Tooltip("꼬집기 그림 캔버스 안에서 일반 표정 그림이 차지하는 사각형(픽셀, 왼쪽 위 원점: x, y, 폭, 높이). y를 늘리면 판이 그만큼 위로")]
    [SerializeField] Rect faceRect = new Rect(0f, 0f, 108f, 100f);
    [Tooltip("단계별 엄지·검지 사이 점(픽셀, 왼쪽 위 원점): 0 = 얼굴 윤곽 안쪽 볼, 1·2 = 늘어난 볼 끝에서 안쪽 약 5px")]
    [SerializeField] Vector2[] tips = { new Vector2(89f, 59f), new Vector2(124f, 59f), new Vector2(139f, 58f) };
    [Tooltip("손등이 향할 방향: 위(y)·오른쪽(x) 비율")]
    [SerializeField] Vector2 backDirection = new Vector2(0.8f, 0.6f);
    [Tooltip("손바닥·손목을 오른쪽으로 빼는 각도(도): 엄지·검지 사이 점(볼 끝)을 축으로 수평으로만 돌려, 높이는 그대로 두고 손이 얼굴 가운데를 덜 가림")]
    [SerializeField, Range(0f, 45f)] float palmOutward = 15f;
    [Tooltip("볼에 손이 닿는 거리(m): 오른쪽 어깨에서 볼 끝까지")]
    [SerializeField, Min(0.1f)] float reachDistance = 0.65f;
    [Tooltip("말을 걸 수 있는 거리(m): 플레이어와 조수 발의 수평 거리. 넘으면 안내·E 모두 없음")]
    [SerializeField, Min(0.1f)] float talkDistance = 1.4f;
    [Tooltip("오른쪽 어깨: 눈에서 오른쪽(x)·아래(y) 거리(m)")]
    [SerializeField] Vector2 shoulder = new Vector2(0.18f, 0.25f);
    [Tooltip("플레이어 쪽으로 도는 시간(초)")]
    [SerializeField, Min(0f)] float turnSeconds = 0.35f;
    [Tooltip("잡은 볼을 끝까지 당기는 시간(초)")]
    [SerializeField, Min(0.1f)] float pullSeconds = 0.8f;
    [Tooltip("가장 늘어난 자세로 멈춰 있는 시간(초). 끝나면 손가락을 펴며 볼이 바로 돌아감")]
    [SerializeField, Min(0f)] float holdSeconds = 0.4f;
    [Tooltip("놓은 뒤 보일 화난 표정과 유지 시간(초, 최소·최대 사이 무작위)")]
    [SerializeField] Texture2D angry;
    [SerializeField] Vector2 angrySeconds = new Vector2(3f, 5f);
    [SerializeField] AssistantVoice voice;

    Transform _point;
    Vector3[] _tips = new Vector3[3];

    public bool Running { get; private set; }
    public Collider Touch => touch;
    /// <summary>지금 보이는 볼 단계(0~2, 꼬집기 중이 아니면 -1, 검증용).</summary>
    public int Stage { get; private set; } = -1;
    /// <summary>집은 손가락 사이 점이 잡은 자리에서 옮겨 간 거리(m, 검증용).</summary>
    public float Pulled { get; private set; }
    /// <summary>손이 처음 집을 볼 끝(월드): 꼬집기 그림 tips[0]을 기본 표정 판 위 점으로 바꾼 것.</summary>
    public Vector3 CheekPoint => face.PlatePoint(new Vector2((tips[0].x - faceRect.x) / faceRect.width, (tips[0].y - faceRect.y) / faceRect.height));

    /// <summary>말을 걸 만큼 가까움(안내·E 실행 같은 판정). 벽 너머인지는 WorkMode가 본다.</summary>
    public bool Near => !walker.IsJwg && (BodyBlock.Flat(viewer.position) - BodyBlock.Flat(walker.Feet)).sqrMagnitude <= talkDistance * talkDistance;

    /// <summary>지금 선 자리에서 오른손이 볼 끝에 닿음(볼 꼬집기용).</summary>
    public bool InReach
    {
        get
        {
            if (walker.IsJwg) return false;
            var eye = viewer.position;
            var from = eye + viewer.right * shoulder.x - Vector3.up * shoulder.y;
            return (CheekPoint - from).sqrMagnitude <= reachDistance * reachDistance;
        }
    }

    void Awake() => _point = new GameObject("CheekPinchPoint").transform;

    void OnDestroy() { if (_point) Destroy(_point.gameObject); }

    public void Begin() { if (!Running && !walker.IsJwg) StartCoroutine(Run()); }

    IEnumerator Run()
    {
        Running = true;
        walker.Hold(viewer.position);
        yield return new WaitForSeconds(turnSeconds);
        Plate(out var size, out var shift);
        Show(0, size, shift);
        var w = stages[0].width; var h = stages[0].height;
        for (int i = 0; i < 3; i++) _tips[i] = face.PlatePoint(new Vector2(tips[i].x / w, tips[i].y / h));
        _point.position = _tips[0];
        var finger = _tips[0] - viewer.position;
        finger.y = 0f;
        finger = Quaternion.AngleAxis(-palmOutward, Vector3.up) * finger.normalized;   // 손가락이 조금 왼쪽을 향함 = 손바닥·손목이 오른쪽으로 빠짐(높이 그대로)
        var right = Vector3.Cross(Vector3.up, finger).normalized;
        yield return hand.Pinch(_point, finger, (Vector3.up * backDirection.y + right * backDirection.x).normalized);
        yield return Pull(size, shift);
        if (voice) voice.Pinched();   // 가장 늘어난 자세를 유지하기 시작할 때 한 번
        yield return new WaitForSeconds(holdSeconds);
        if (voice) voice.Angry();   // 앞 대사가 끝난 뒤 이어서
        if (angry) face.OverrideFor(angry, Random.Range(angrySeconds.x, angrySeconds.y));   // 손가락을 펴는 순간 볼이 탁 돌아가며 화난 얼굴
        else face.ClearOverride();
        Stage = -1;
        yield return hand.Release();
        Pulled = 0f;
        walker.Resume();
        Running = false;
    }

    /// <summary>집은 점을 볼 끝 경로(tips 0 → 1 → 2) 끝까지 옮기며, 손가락 사이 점이 실제로 간 거리로 그림 단계를 고른다.</summary>
    IEnumerator Pull(Vector2 size, Vector2 shift)
    {
        float d1 = Vector3.Distance(_tips[0], _tips[1]), d2 = d1 + Vector3.Distance(_tips[1], _tips[2]);
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / pullSeconds);
            _point.position = Along(Mathf.SmoothStep(0f, 1f, t) * d2, d1, d2);
            yield return null;   // 손(HandReach)이 이번 프레임 점을 따라간 뒤 잰다
            Pulled = Vector3.Distance(hand.PinchPoint, _tips[0]);
            Show(Pulled >= (d1 + d2) * 0.5f ? 2 : Pulled >= d1 * 0.5f ? 1 : 0, size, shift);
        }
    }

    Vector3 Along(float distance, float d1, float d2) =>
        distance <= d1 ? Vector3.Lerp(_tips[0], _tips[1], d1 > 0f ? distance / d1 : 1f)
                       : Vector3.Lerp(_tips[1], _tips[2], d2 > d1 ? (distance - d1) / (d2 - d1) : 1f);

    void Show(int stage, Vector2 size, Vector2 shift)
    {
        if (stage == Stage) return;
        Stage = stage;
        face.Override(stages[stage], size, shift);
    }

    /// <summary>꼬집기 캔버스 판 크기·위치: 표정 그림 자리(faceRect)가 기본 표정 판과 겹치게.</summary>
    void Plate(out Vector2 size, out Vector2 shift)
    {
        float w = stages[0].width, h = stages[0].height;
        var basic = face.Size;
        size = new Vector2(basic.x * w / faceRect.width, basic.y * h / faceRect.height);
        shift = new Vector2((w * 0.5f - faceRect.center.x) / faceRect.width * basic.x, -(h * 0.5f - faceRect.center.y) / faceRect.height * basic.y);
    }
}
