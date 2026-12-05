using UnityEngine;

namespace SantaHeist
{
    /// Wazon/ozdoba: przewrócenie lub upadek = głośny hałas.
    [RequireComponent(typeof(Rigidbody))]
    public class NoisyProp : MonoBehaviour
    {
        public float noiseRadius = 10f;
        public float tipAngle = 50f;
        public float impactSpeed = 3.5f;

        public bool Broken { get; private set; }

        void FixedUpdate()
        {
            if (!Broken && Vector3.Angle(transform.up, Vector3.up) > tipAngle) Break();
        }

        void OnCollisionEnter(Collision collision)
        {
            if (!Broken && collision.rigidbody == null && collision.relativeVelocity.magnitude > impactSpeed) Break();
        }

        void Break()
        {
            var gm = GameManager.I;
            if (gm == null || gm.State != GameState.Playing) return;
            Broken = true;
            NoiseSystem.Emit(transform.position, noiseRadius);
            Sfx.Play(Sfx.Crash, transform.position);
            gm.ShowMessage("Brzdęk! Coś się rozbiło!");
        }
    }
}
