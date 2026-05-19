using System.Collections;
using UnityEngine;

namespace TennisApp.Effects {
    public static class HitStop {
        public static IEnumerator Run(float seconds) {
            if (seconds <= 0f) yield break;
            float prev = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = prev;
        }
    }
}
