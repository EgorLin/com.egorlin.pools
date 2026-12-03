using System;
using UnityEngine;

namespace EgorLin.Pools.Tests
{
    public sealed class PoolMonoProbe : MonoBehaviour
    {
        public static Action<PoolMonoProbe> Enabled;
        public static Action<PoolMonoProbe> Disabled;

        private void OnEnable() => Enabled?.Invoke(this);
        private void OnDisable() => Disabled?.Invoke(this);
    }
}
