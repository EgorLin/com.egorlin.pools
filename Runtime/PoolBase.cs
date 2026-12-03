using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace EgorLin.Pools
{
    public class PoolInternalBase
    {
        internal const int MaxCollectionInstances = 32;
        internal const int MaxCollectionCapacity = 4096;

        private sealed class ItemState
        {
            public long Version = 1;
            public bool Active = true;
            public bool CreatedByPool;

            public ItemState()
            {
            }
        }

        private protected sealed class Totals
        {
            public int NewAllocated;
            public int Allocated;
            public int Deallocated;
            public int Used;
        }

        private static readonly List<PoolInternalBase> Registry = new();
        private static readonly Totals GlobalTotals = new();

#if MULTITHREAD_SUPPORT
        private readonly object gate = new();
#endif
        private readonly Totals totals;
        private readonly Stack<object> cache = new();
        private readonly ConditionalWeakTable<object, ItemState> items = new();
        private readonly int maxCached;
        private readonly Predicate<object> canCache;
        private readonly Action<object> retire;
        private readonly Type acceptedType;

        protected Func<object> Constructor;
        protected Action<object> Desctructor;

        public static int StaticNewAllocated => Volatile.Read(ref GlobalTotals.NewAllocated);
        public static int StaticAllocated => Volatile.Read(ref GlobalTotals.Allocated);
        public static int StaticDeallocated => Volatile.Read(ref GlobalTotals.Deallocated);
        public static int StaticUsed => Volatile.Read(ref GlobalTotals.Used);

        public static IReadOnlyList<PoolInternalBase> List
        {
            get
            {
                lock (Registry)
                    return Registry.ToArray();
            }
        }

        public int CacheCount
        {
            get
            {
#if MULTITHREAD_SUPPORT
                lock (gate)
#endif
                    return cache.Count;
            }
        }

        public int NewAllocatedCurrent { get; private set; }
        public int SpawnedTotal { get; private set; }
        public int DespawnedTotal { get; private set; }
        public int TimesUsedFromCache { get; private set; }
        public int NewAllocatedTotal { get; private set; }

#if UNITY_EDITOR
        public Type PoolType { get; private set; }
        public string poolName => PoolType?.PrettyName() ?? "<unknown>";

        public int cacheCount => CacheCount;
#endif

        public PoolInternalBase(Func<object> constructor, Action<object> desctructor)
            : this(constructor, desctructor, (Type)null)
        {
        }

        internal PoolInternalBase(Func<object> constructor, Action<object> desctructor, Type acceptedType,
            int maxCached = int.MaxValue, Predicate<object> canCache = null, Action<object> retire = null)
            : this(constructor, desctructor, GlobalTotals)
        {
            this.acceptedType = acceptedType;
            this.maxCached = maxCached;
            this.canCache = canCache;
            this.retire = retire;
#if UNITY_EDITOR
            PoolType = acceptedType;
#endif
            lock (Registry)
                Registry.Add(this);
        }

        private protected PoolInternalBase(Func<object> constructor, Action<object> desctructor, Totals totals)
        {
            Constructor = constructor;
            Desctructor = desctructor;
            this.totals = totals;
            maxCached = int.MaxValue;
        }

        public static void ClearCaches()
        {
            foreach (var pool in List)
                pool.ClearCache();
        }

        private protected void ClearCache()
        {
#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
            {
                while (cache.Count > 0)
                {
                    var item = cache.Pop();
                    Retire(item, items.GetOrCreateValue(item));
                }

                cache.TrimExcess();
            }
        }

        public void ResetStat()
        {
#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
            {
                SpawnedTotal = 0;
                DespawnedTotal = 0;
                TimesUsedFromCache = 0;
                NewAllocatedTotal = 0;
            }
        }

        public override string ToString()
        {
#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
                return "Allocated: " + SpawnedTotal + ", Deallocated: " + DespawnedTotal + ", Used: " + TimesUsedFromCache +
                       ", cached: " + cache.Count + ", new: " + NewAllocatedTotal;
        }

        // Fill to the requested minimum without cycling the same object through the cache.
        public virtual void Prewarm(int count)
        {
#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
            {
                int target = Math.Min(count, maxCached);
                while (cache.Count < target)
                {
                    int previousCount = cache.Count;
                    var item = Create();
                    if (item == null)
                        break;

                    Recycle(item);
                    if (cache.Count <= previousCount)
                        break;
                }
            }
        }

        public virtual object Spawn()
        {
#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
            {
                if (cache.Count == 0)
                    return Create();

                var item = cache.Pop();
                var state = items.GetOrCreateValue(item);
                ++state.Version;
                state.Active = true;
                ++TimesUsedFromCache;
                Interlocked.Increment(ref totals.Used);
                RecordSpawn();
                return item;
            }
        }

        private object Create()
        {
            var item = Constructor?.Invoke();
            if (item == null)
                return null;

            if (!Accepts(item) || items.TryGetValue(item, out _))
                throw new InvalidOperationException("The pool factory must create a new instance of the expected type.");

            items.Add(item, new ItemState { CreatedByPool = true });
            ++NewAllocatedTotal;
            ++NewAllocatedCurrent;
            Interlocked.Increment(ref totals.NewAllocated);
            RecordSpawn();

#if UNITY_EDITOR
            PoolType = item.GetType();
#if ENABLE_LOG_POOL_ALLOCATE_NEW
            UnityEngine.Debug.Log($"#Pool# {poolName} allocated new object");
#endif
#endif
            return item;
        }

        internal void SetFactoryIfMissing(Func<object> factory)
        {
#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
                Constructor ??= factory;
        }

        private void RecordSpawn()
        {
            ++SpawnedTotal;
            Interlocked.Increment(ref totals.Allocated);
        }

        internal long GetLeaseVersion(object item)
        {
            if (!Accepts(item))
                return 0;

#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
            {
                var state = items.GetOrCreateValue(item);
                return state.Active ? state.Version : 0;
            }
        }

        public virtual void Recycle(object instance)
        {
            if (!Accepts(instance))
                return;

#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
            {
                var state = items.GetOrCreateValue(instance);
                if (state.Active)
                    Return(instance, state);
            }
        }

        internal void RecycleLease(object instance, long version)
        {
            if (version == 0)
                return;

#if MULTITHREAD_SUPPORT
            lock (gate)
#endif
            {
                if (items.TryGetValue(instance, out var state) && state.Active && state.Version == version)
                    Return(instance, state);
            }
        }

        private bool Accepts(object item)
        {
            return item != null && (acceptedType == null || acceptedType.IsInstanceOfType(item));
        }

        private void Return(object item, ItemState state)
        {
            // Stop any second return before invoking user code, and publish only a reset item.
            state.Active = false;
            ++DespawnedTotal;
            Interlocked.Increment(ref totals.Deallocated);
#if UNITY_EDITOR
            PoolType = item.GetType();
#endif
            try
            {
                Desctructor?.Invoke(item);
                if (cache.Count < maxCached && (canCache == null || canCache(item)))
                {
                    cache.Push(item);
                    return;
                }
            }
            catch
            {
                Retire(item, state);
                throw;
            }

            Retire(item, state);
        }

        private void Retire(object item, ItemState state)
        {
            if (state.CreatedByPool)
            {
                --NewAllocatedCurrent;
                state.CreatedByPool = false;
            }

            retire?.Invoke(item);
        }
    }

    public class PoolInternalBaseNoStackPool : PoolInternalBase
    {
        private static readonly List<PoolInternalBaseNoStackPool> Registry = new();
        private static readonly Totals GlobalTotals = new();

        public static int NewAllocated => Volatile.Read(ref GlobalTotals.NewAllocated);
        public static int Allocated => Volatile.Read(ref GlobalTotals.Allocated);
        public static int Deallocated => Volatile.Read(ref GlobalTotals.Deallocated);
        public static int Used => Volatile.Read(ref GlobalTotals.Used);

        public PoolInternalBaseNoStackPool(Func<object> constructor, Action<object> desctructor)
            : base(constructor, desctructor, GlobalTotals)
        {
            lock (Registry)
                Registry.Add(this);
        }

        public static void Clear()
        {
            PoolInternalBaseNoStackPool[] pools;
            lock (Registry)
                pools = Registry.ToArray();

            foreach (var pool in pools)
                pool.ClearCache();
        }
    }
}
