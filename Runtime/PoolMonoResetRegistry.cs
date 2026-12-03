using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

#if UNITY_6000_3_OR_NEWER
namespace EgorLin.Pools
{
    public class PoolMonoResetRegistry
    {
        private static readonly List<Action> resetActions = new();
        private static readonly List<Action> pruneActions = new();

        internal static void Register(Action resetAction, Action pruneAction)
        {
            resetActions.Add(resetAction);
            pruneActions.Add(pruneAction);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearAll()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;

            foreach (var reset in resetActions.ToArray())
                reset();
        }

        private static void OnSceneUnloaded(Scene scene)
        {
            foreach (var prune in pruneActions.ToArray())
                prune();
        }
    }
}
#endif
