using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_6000_3_OR_NEWER
namespace EgorLin.Pools
{
    public class PoolMonoResetRegistry
    {
        private static readonly List<Action> resetActions = new();

        internal static void Register(Action resetAction)
        {
            resetActions.Add(resetAction);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearAll()
        {
            foreach (var reset in resetActions)
            {
                reset();
            }
        }
    }
}
#endif