#if UNITY_6000_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EgorLin.Pools
{
    public static class PoolMono<T> where T : Component
    {
        private enum State { Inactive, Preparing, Activating, ReturnRequested, Rented, Returning, Retired }

        private sealed class Entry
        {
            public readonly T Instance;
            public readonly T Prefab;
            public readonly GameObject GameObject;
            public State State;
            public long Version;

            public Entry(T instance, T prefab)
            {
                Instance = instance;
                Prefab = prefab;
                GameObject = instance.gameObject;
            }
        }

        public readonly struct Lease : IDisposable
        {
            private readonly long version;
            public T Value { get; }

            internal Lease(T value, long version)
            {
                Value = value;
                this.version = version;
            }

            public bool TryRecycle()
            {
                return TryReturn(Value, version);
            }

            public void Dispose()
            {
                TryRecycle();
            }
        }

        public const int MaxInactivePerPrefab = 32;

        private static readonly Dictionary<T, List<Entry>> inactiveByPrefab = new();
        private static ConditionalWeakTable<T, Entry> entries = new();
        private static long nextVersion;

        static PoolMono()
        {
            PoolMonoResetRegistry.Register(Reset, PruneDestroyedPrefabs);
        }

        public static T Spawn(T prefab, Transform parent = null)
        {
            return Rent(prefab, parent, null, null, null).Value;
        }

        public static T Spawn(T prefab, Transform parent, Vector3 position)
        {
            return Rent(prefab, parent, position, null, null).Value;
        }

        public static T Spawn(T prefab, Transform parent, Vector3 position, Quaternion rotation)
        {
            return Rent(prefab, parent, position, rotation, null).Value;
        }

        public static Lease SpawnLease(T prefab, Transform parent = null, Action<T> configure = null)
        {
            return Rent(prefab, parent, null, null, configure);
        }

        public static void Recycle(T instance)
        {
            TryReturn(instance, null);
        }

        private static Lease Rent(T prefab, Transform parent, Vector3? position, Quaternion? rotation, Action<T> configure)
        {
            if (prefab == null)
                throw new ArgumentNullException(nameof(prefab));

            bool active = prefab.gameObject.activeSelf;
            var entry = TakeInactive(prefab);
            if (entry == null)
            {
                var root = GetRoot(prefab.transform);
                var instance = Object.Instantiate(prefab, root, false);
                entry = new Entry(instance, prefab);
                entries.Add(instance, entry);
            }

            long version = ++nextVersion;
            entry.Version = version;
            entry.State = State.Preparing;
            try
            {
                // Reparent and configure even an active prefab without triggering OnEnable.
                entry.GameObject.SetActive(false);
                var transform = entry.Instance.transform;
                transform.SetParent(parent == null ? null : parent, false);
                if (position.HasValue)
                    SetPose(transform, position.Value, rotation);

                configure?.Invoke(entry.Instance);
                if (entry.Instance == null || entry.GameObject.activeSelf)
                    throw new InvalidOperationException("The pool instance was activated or destroyed during configuration.");

                entry.State = State.Activating;
                entry.GameObject.SetActive(active);
                if (entry.State == State.ReturnRequested)
                {
                    Return(entry);
                    throw new InvalidOperationException("The pool instance was returned during activation.");
                }

                if (entry.Instance == null)
                    throw new InvalidOperationException("The pool instance was returned or destroyed during activation.");

                entry.State = State.Rented;
                return new Lease(entry.Instance, version);
            }
            catch
            {
                if (entry.State == State.Preparing || entry.State == State.Activating || entry.State == State.ReturnRequested)
                    Retire(entry);
                throw;
            }
        }

        private static void SetPose(Transform transform, Vector3 position, Quaternion? rotation)
        {
            if (transform is RectTransform rectTransform)
            {
                rectTransform.localPosition = Vector3.zero;
                if (rotation.HasValue)
                    rectTransform.localRotation = rotation.Value;
                rectTransform.anchoredPosition = position;
            }
            else if (rotation.HasValue)
            {
                transform.SetLocalPositionAndRotation(position, rotation.Value);
            }
            else
            {
                transform.localPosition = position;
            }
        }

        private static bool TryReturn(T instance, long? version)
        {
            if (ReferenceEquals(instance, null) || !entries.TryGetValue(instance, out var entry) ||
                (version.HasValue && entry.Version != version.Value))
                return false;

            if (entry.State == State.Activating)
            {
                // Changing hierarchy inside OnEnable can conflict with Unity's activation.
                entry.State = State.ReturnRequested;
                return true;
            }

            if (entry.State != State.Rented)
                return false;

            Return(entry);
            return true;
        }

        private static void Return(Entry entry)
        {
            // OnDisable and transform callbacks can call Recycle again.
            entry.State = State.Returning;
            var instance = entry.Instance;
            try
            {
                if (entry.GameObject != null)
                    entry.GameObject.SetActive(false);

                if (instance != null && !entry.GameObject.activeSelf && entry.Prefab != null)
                {
                    var transform = instance.transform;
                    var root = GetRoot(transform);
                    transform.SetParent(root, false);
                    if (instance != null && !entry.GameObject.activeSelf && transform.parent == root &&
                        entry.Prefab != null && Cache(entry))
                        return;
                }
            }
            catch
            {
                Retire(entry);
                throw;
            }

            Retire(entry);
        }

        private static Transform GetRoot(Transform transform)
        {
            return transform is RectTransform ? PoolMonoParent.RootUI : PoolMonoParent.Root;
        }

        private static Entry TakeInactive(T prefab)
        {
            if (!inactiveByPrefab.TryGetValue(prefab, out var inactive))
                return null;

            while (inactive.Count > 0)
            {
                int last = inactive.Count - 1;
                var entry = inactive[last];
                inactive.RemoveAt(last);
                if (inactive.Count == 0)
                    inactiveByPrefab.Remove(prefab);
                if (entry.Instance != null)
                    return entry;

                Retire(entry);
            }

            return null;
        }

        private static bool Cache(Entry entry)
        {
            if (!inactiveByPrefab.TryGetValue(entry.Prefab, out var inactive))
                inactiveByPrefab.Add(entry.Prefab, inactive = new List<Entry>());

            if (inactive.Count == MaxInactivePerPrefab)
            {
                for (int i = inactive.Count - 1; i >= 0; --i)
                {
                    if (inactive[i].Instance != null)
                        continue;

                    var destroyed = inactive[i];
                    inactive.RemoveAt(i);
                    Retire(destroyed);
                }
            }

            if (inactive.Count == MaxInactivePerPrefab)
                return false;

            entry.State = State.Inactive;
            inactive.Add(entry);
            return true;
        }

        private static void Retire(Entry entry)
        {
            entry.State = State.Retired;
            if (entry.GameObject != null)
                Object.Destroy(entry.GameObject);
        }

        public static void ClearInactive(T prefab)
        {
            if (!ReferenceEquals(prefab, null) && inactiveByPrefab.Remove(prefab, out var inactive))
            {
                foreach (var entry in inactive)
                    Retire(entry);
            }
        }

        public static void ClearInactive()
        {
            foreach (var inactive in inactiveByPrefab.Values)
            {
                foreach (var entry in inactive)
                    Retire(entry);
            }

            inactiveByPrefab.Clear();
        }

        private static void PruneDestroyedPrefabs()
        {
            List<T> destroyed = null;
            foreach (var prefab in inactiveByPrefab.Keys)
            {
                if (prefab == null)
                    (destroyed ??= new List<T>()).Add(prefab);
            }

            if (destroyed == null)
                return;

            foreach (var prefab in destroyed)
                ClearInactive(prefab);
        }

        private static void Reset()
        {
            ClearInactive();
            entries = new ConditionalWeakTable<T, Entry>();
        }
    }
}
#endif
