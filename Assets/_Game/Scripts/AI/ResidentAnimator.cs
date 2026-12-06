using UnityEngine;
using UnityEngine.AI;

namespace SantaHeist
{
    /// Steruje animacją modelu domownika (Kenney): stoi / chodzi / biega zależnie od prędkości NavMeshAgenta.
    /// W łóżku (sen) – spokojne stanie (ciało i tak jest położone przez Resident).
    [RequireComponent(typeof(Resident))]
    public class ResidentAnimator : MonoBehaviour
    {
        public Animator animator;
        [Tooltip("Jak szybko animacja dogania zmianę prędkości")]
        public float smoothing = 8f;

        static readonly int SpeedId = Animator.StringToHash("Speed");

        Resident resident;
        NavMeshAgent agent;
        float speed;

        void Awake()
        {
            resident = GetComponent<Resident>();
            agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        void Update()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            float target = 0f;
            if (resident.State != ResidentState.Sleeping && agent != null && agent.enabled)
                target = agent.velocity.magnitude;
            speed = Mathf.Lerp(speed, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
            animator.SetFloat(SpeedId, speed);
        }
    }
}
