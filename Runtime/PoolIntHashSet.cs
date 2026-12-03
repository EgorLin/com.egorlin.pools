using System;
using EgorLin.Collections.Unsafe;

namespace EgorLin.Pools
{
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolIntHashSet
    {
        internal static readonly PoolInternalBase Pool = new(() => new IntHashSet(),
            obj => ((IntHashSet)obj).Clear(), typeof(IntHashSet), PoolInternalBase.MaxCollectionInstances,
            obj => ((IntHashSet)obj).capacity is > 0 and <= PoolInternalBase.MaxCollectionCapacity, Retire);

        private static void Retire(object instance)
        {
            if (instance is IDisposable disposable)
            {
                disposable.Dispose();
                return;
            }

            var set = (IntHashSet)instance;
            // Collections 1.0.1 does not release these pins when an IntHashSet is collected.
            if (set.buckets.data != null)
                set.buckets.Dispose();
            if (set.slots.data != null)
                set.slots.Dispose();
        }

        public static PooledIntHashSet Spawn()
        {
            return new PooledIntHashSet((IntHashSet) Pool.Spawn());
        }

        public static void Recycle(ref IntHashSet instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(IntHashSet instance)
        {
            Pool.Recycle(instance);
        }

        public static void Recycle(PooledIntHashSet lease)
        {
            lease.Dispose();
        }
    }

    public readonly struct PooledIntHashSet : IDisposable
    {
        public readonly IntHashSet Value;
        private readonly long version;

        public PooledIntHashSet(IntHashSet value)
        {
            Value = value;
            version = PoolIntHashSet.Pool.GetLeaseVersion(value);
        }

        public void Dispose()
        {
            PoolIntHashSet.Pool.RecycleLease(Value, version);
        }

        public static implicit operator IntHashSet(PooledIntHashSet pooled)
        {
            return pooled.Value;
        }

        public IntHashSet.Enumerator GetEnumerator()
        {
            return Value.GetEnumerator();
        }

        public bool Add(int value)
        {
            return Value.Add(value);
        }

        public void Remove(int key)
        {
            Value.Remove(key);
        }

        public bool Has(int key)
        {
            return Value.Has(key);
        }

        public void Clear()
        {
            Value.Clear();
        }
    }
}
