using System;
using System.Collections.Generic;
using EgorLin.Collections.Unsafe;

namespace EgorLin.Pools
{
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolFastList<T>
    {
        internal static readonly PoolInternalBase Pool = new(() => new FastList<T>(),
            Reset, typeof(FastList<T>), PoolInternalBase.MaxCollectionInstances,
            obj => ((FastList<T>)obj).data.Length <= PoolInternalBase.MaxCollectionCapacity);

        private static void Reset(object instance)
        {
            var list = (FastList<T>)instance;
            list.Clear();
            list.comparer = EqualityComparer<T>.Default;
            list.lastSwappedIndex = -1;
        }

        public static PooledFastList<T> Spawn()
        {
            return new PooledFastList<T>((FastList<T>) Pool.Spawn());
        }

        public static void Recycle(ref FastList<T> instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(FastList<T> instance)
        {
            Pool.Recycle(instance);
        }

        public static void Recycle(PooledFastList<T> lease)
        {
            lease.Dispose();
        }
    }

    public readonly struct PooledFastList<TItem> : IDisposable
    {
        public readonly FastList<TItem> Value;
        private readonly long version;

        public PooledFastList(FastList<TItem> value)
        {
            Value = value;
            version = PoolFastList<TItem>.Pool.GetLeaseVersion(value);
        }

        public TItem[] data => Value.data;
        public int length => Value.length;

        public void Dispose()
        {
            PoolFastList<TItem>.Pool.RecycleLease(Value, version);
        }

        public static implicit operator FastList<TItem>(PooledFastList<TItem> pooled)
        {
            return pooled.Value;
        }

        public FastList<TItem>.Enumerator GetEnumerator()
        {
            return Value.GetEnumerator();
        }

        public void Add(TItem item)
        {
            Value.Add(item);
        }

        public void Remove(TItem item)
        {
            Value.Remove(item);
        }

        public void Clear()
        {
            Value.Clear();
        }
    }
}
