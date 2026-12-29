using UnityEngine;

/// <summary>조수가 물건을 줍고 들고 놓는 그림 묶음(방향별 그림·두께 층 실루엣·손 자리). 손 자리 = 든 파츠의 가운데, 512x800 그림의 왼쪽 위 기준 픽셀.
/// 그림은 Tools/CharacterFrames/carry_frames.py가 만든다.</summary>
[CreateAssetMenu(menuName = "EndlessBlade/Assistant Carry Set")]
public class AssistantCarrySet : ScriptableObject
{
    [System.Serializable]
    public class Frame
    {
        public Texture2D picture, mask;
        public Vector2 hand;
    }

    [System.Serializable]
    public class Side
    {
        [Tooltip("빈손으로 서기 · 들고 서기 · 무릎 내리기(일어날 때도 같은 컷) · 바닥에서 잡기 · 작업대 높이에서 잡기")]
        public Frame ready, stand, halfKneel, floorGrab, benchGrab;
        public Frame[] walk;
        [Tooltip("보행 주기의 시작점(0~1). 1번 컷에서 왼발을 디딘 방향은 0.5: 걷다가 방향이 바뀌어도 디디는 발이 이어짐")]
        [Range(0f, 1f)] public float phase;

        public Frame At(HandleStep step, bool loaded)
        {
            switch (step)
            {
                case HandleStep.HalfKneel: return halfKneel;
                case HandleStep.FloorGrab: return floorGrab;
                case HandleStep.BenchGrab: return benchGrab;
                default: return loaded ? stand : ready;
            }
        }

        public Frame Walk(float cycle) => walk[Index(cycle, phase, walk.Length)];

        public static int Index(float cycle, float phase, int count) => Mathf.Min((int)(Mathf.Repeat(cycle + phase, 1f) * count), count - 1);
    }

    public Side front, rear, left, right;

    /// <summary>판 앞면에 쓸 그림(뒤로 걸을 때도 앞면은 정면 그림).</summary>
    public Side Facing(WalkSide side) => side == WalkSide.Left ? left : side == WalkSide.Right ? right : front;
}
