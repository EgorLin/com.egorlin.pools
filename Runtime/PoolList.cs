using System;
using System.Collections.Generic;

namespace EgorLin.Pools
{
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolList<T>
    {
        internal static readonly PoolInternalBase Pool = new(() => new List<T>(),
            obj => ((List<T>)obj).Clear(), typeof(List<T>), PoolInternalBase.MaxCollectionInstances,
            obj => obj.GetType() == typeof(List<T>) && ((List<T>)obj).Capacity <= PoolInternalBase.MaxCollectionCapacity);

        public static PooledList<T> Spawn()
        {
            return new PooledList<T>((List<T>) Pool.Spawn());
        }

        public static void Recycle(ref List<T> instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(List<T> instance)
        {
            Pool.Recycle(instance);
        }

        public static void Recycle(PooledList<T> lease)
        {
            lease.Dispose();
        }
    }

    public readonly struct PooledList<TItem> : IDisposable
    {
        public readonly List<TItem> Value;
        private readonly long version;

        public PooledList(List<TItem> value)
        {
            Value = value;
            version = PoolList<TItem>.Pool.GetLeaseVersion(value);
        }

        public TItem this[int index]
        {
            get => Value[index];
            set => Value[index] = value;
        }

        public int Count => Value.Count;

        public void Dispose()
        {
            PoolList<TItem>.Pool.RecycleLease(Value, version);
        }

        public static implicit operator List<TItem>(PooledList<TItem> pooled)
        {
            return pooled.Value;
        }

        public List<TItem>.Enumerator GetEnumerator()
        {
            return Value.GetEnumerator();
        }

        public void AddRange(IEnumerable<TItem> items)
        {
            Value.AddRange(items);
        }

        public void Sort(IComparer<TItem> comparer)
        {
            Value.Sort(comparer);
        }

        public void Sort(Comparison<TItem> comparison)
        {
            Value.Sort(comparison);
        }

        public void Clear()
        {
            Value.Clear();
        }

        public void Add(TItem item)
        {
            Value.Add(item);
        }

        public void RemoveAt(int i)
        {
            Value.RemoveAt(i);
        }
    }
}
