using System;
using System.Collections.Generic;

namespace EgorLin.Pools
{
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolHashSet<T>
    {
        internal static readonly PoolInternalBase Pool = new(() => new HashSet<T>(),
            obj => ((HashSet<T>)obj).Clear(), typeof(HashSet<T>), PoolInternalBase.MaxCollectionInstances, CanCache);

        private static bool CanCache(object instance)
        {
            var set = (HashSet<T>)instance;
            return set.GetType() == typeof(HashSet<T>) && ReferenceEquals(set.Comparer, EqualityComparer<T>.Default) &&
                   set.EnsureCapacity(0) <= PoolInternalBase.MaxCollectionCapacity;
        }

        public static PooledHashSet<T> Spawn()
        {
            return new PooledHashSet<T>((HashSet<T>) Pool.Spawn());
        }

        public static void Recycle(ref HashSet<T> instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(HashSet<T> instance)
        {
            Pool.Recycle(instance);
        }

        public static void Recycle(PooledHashSet<T> lease)
        {
            lease.Dispose();
        }
    }

    public readonly struct PooledHashSet<T> : IDisposable
    {
        public readonly HashSet<T> Value;
        private readonly long version;

        public PooledHashSet(HashSet<T> value)
        {
            Value = value;
            version = PoolHashSet<T>.Pool.GetLeaseVersion(value);
        }

        public void Dispose()
        {
            PoolHashSet<T>.Pool.RecycleLease(Value, version);
        }

        public static implicit operator HashSet<T>(PooledHashSet<T> pooled)
        {
            return pooled.Value;
        }

        public HashSet<T>.Enumerator GetEnumerator()
        {
            return Value.GetEnumerator();
        }

        public bool Add(T item)
        {
            return Value.Add(item);
        }

        public void Remove(T item)
        {
            Value.Remove(item);
        }

        public void Clear()
        {
            Value.Clear();
        }

        public bool Contains(T item)
        {
            return Value.Contains(item);
        }

        public void AddRange(IEnumerable<T> group)
        {
            foreach (T item in group)
            {
                Value.Add(item);
            }
        }
    }
}
