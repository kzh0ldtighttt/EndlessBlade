using UnityEngine;

/// <summary>화로의 연료 상태(하나뿐). 가열(ForgingController)·불꽃(ForgeFire)·장작 넣기(WorkMode)가 모두 이 값을 본다.</summary>
public class ForgeFuel : MonoBehaviour
{
    [SerializeField] FireFuel fuel = new FireFuel();

    public FireFuel State => fuel;

    void Awake() => fuel.Fill();
    void Update() => fuel.Burn(Time.deltaTime);
}
