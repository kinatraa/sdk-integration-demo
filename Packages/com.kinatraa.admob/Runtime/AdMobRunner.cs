using System;
using System.Collections;
using UnityEngine;

namespace kinatraa.AdMob
{
    /// <summary>Hidden object that runs the delayed retries and simulated ads.</summary>
    [AddComponentMenu("")]
    internal sealed class AdMobRunner : MonoBehaviour
    {
        public static AdMobRunner Create()
        {
            var go = new GameObject("[kinatraa.AdMob]") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            return go.AddComponent<AdMobRunner>();
        }

        public void RunAfter(float seconds, Action action) => StartCoroutine(Run(seconds, action));

        private static IEnumerator Run(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            action();
        }
    }
}
