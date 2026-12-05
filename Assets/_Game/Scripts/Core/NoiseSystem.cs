using System;
using UnityEngine;

namespace SantaHeist
{
    /// Centralny „kanał” hałasu i alarmów. Źródła (kroki, deski, wazony, zabawki, kamery, lasery)
    /// emitują zdarzenia, a domownicy i GameManager ich słuchają.
    public static class NoiseSystem
    {
        public static event Action<Vector3, float> OnNoise;
        public static event Action<Vector3> OnAlarm;

        public static float LastNoiseTime = -99f;
        public static float LastNoiseRadius;

        public static void Emit(Vector3 position, float radius)
        {
            if (radius <= 0f) return;
            LastNoiseTime = Time.time;
            LastNoiseRadius = radius;
            OnNoise?.Invoke(position, radius);
        }

        public static void Alarm(Vector3 position)
        {
            OnAlarm?.Invoke(position);
        }
    }
}
