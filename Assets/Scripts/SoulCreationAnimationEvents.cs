using UnityEngine;

/// <summary>Place on the Animator object: Unity Animation Events cannot target a child reactor directly.</summary>
[DisallowMultipleComponent]
public class SoulCreationAnimationEvents : MonoBehaviour
{
    [SerializeField] private SoulReactor reactor;

    public void Configure(SoulReactor target) => reactor = target;

    public void SoulCreationAnimationSpawn()
    {
        if (reactor != null) reactor.SoulCreationAnimationSpawn();
    }

    public void SoulCreationAnimationComplete()
    {
        if (reactor != null) reactor.SoulCreationAnimationComplete();
    }
}
