using UnityEngine;

/// <summary>화로의 연료 상태(하나뿐). 가열(ForgingController)·불꽃(ForgeFire)·장작 넣기(WorkMode·AssistantFuel)가 모두 이 값을 본다.
/// 장작은 던지기 전에 자리를 맡고(Reserve) 떨어진 순간 연료가 된다(Land). 플레이어와 조수가 함께 던져도 넘치지 않는다.</summary>
public class ForgeFuel : MonoBehaviour
{
    [SerializeField] FireFuel fuel = new FireFuel();

    int _incoming;   // 자리를 맡고 날아오는 장작

    public FireFuel State => fuel;
    /// <summary>날아오는 것까지 다 들어가고도 하나 더 넣을 자리가 있음.</summary>
    public bool CanAdd => CanAddWithin(1f);
    /// <summary>날아오는 것까지 다 들어가고 하나 더 넣어도 가득의 share(0~1)를 넘지 않음.</summary>
    public bool CanAddWithin(float share) => fuel.Fits(_incoming + 1, share);

    /// <summary>장작 하나의 자리를 맡는다. 가득이면 false. 맡았으면 반드시 Land로 끝낼 것.</summary>
    public bool Reserve()
    {
        if (!CanAdd) return false;
        _incoming++;
        return true;
    }

    /// <summary>맡은 장작이 화구 안에 떨어짐: 연료를 한 번 더한다.</summary>
    public void Land()
    {
        _incoming--;
        fuel.Add();
    }

    void Awake() => fuel.Fill();
    void Update() => fuel.Burn(Time.deltaTime);
}
