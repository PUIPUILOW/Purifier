using UnityEngine;

public class AnimationEventRelay : MonoBehaviour
{
    private PlayerCombat combat;

    void Awake() => combat = GetComponentInParent<PlayerCombat>();

    public void OnFire() => combat.OnFire();
    public void OnAttackEnd() => combat.OnAttackEnd();
    public void OnHitEnd() => combat.OnHitEnd();

   
    public void OnHitboxOn()
    {
        combat.OnHitboxOn();
        Debug.Log("OnHitbox 觸發");
        combat.OnFire();
    }
    public void OnHitboxOff() => combat.OnHitboxOff();
}