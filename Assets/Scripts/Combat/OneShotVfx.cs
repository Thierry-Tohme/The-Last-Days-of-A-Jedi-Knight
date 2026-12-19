using UnityEngine;

/// <summary>Destroys an effect once its single animation clip has played.</summary>
[RequireComponent(typeof(Animator))]
public class OneShotVfx : MonoBehaviour
{
    [Tooltip("Optional particle prefab spawned alongside; it cleans itself up.")]
    [SerializeField] GameObject particles;

    void Start()
    {
        if (particles != null) Instantiate(particles, transform.position, Quaternion.identity);
        AnimationClip[] clips = GetComponent<Animator>().runtimeAnimatorController.animationClips;
        Destroy(gameObject, clips.Length > 0 ? clips[0].length : 0.5f);
    }
}
