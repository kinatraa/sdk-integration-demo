using System;
using System.Collections;
using UnityEngine;

namespace kinatraa.AppLovinMax
{
    /// <summary>Hidden object that runs the delayed retries and simulated ads.</summary>
    [AddComponentMenu("")]
    internal sealed class MaxRunner : MonoBehaviour
    {
        public static MaxRunner Create()
        {
            var go = new GameObject("[kinatraa.AppLovinMax]") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            return go.AddComponent<MaxRunner>();
        }

        public void RunAfter(float seconds, Action action) => StartCoroutine(Run(seconds, action));

        private static IEnumerator Run(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            action();
        }
    }
}
