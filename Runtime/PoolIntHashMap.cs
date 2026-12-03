using System;
using EgorLin.Collections.Unsafe;

namespace EgorLin.Pools
{
#if ECS_COMPILE_IL2CPP_OPTIONS
	[Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.NullChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false),
	 Unity.IL2CPP.CompilerServices.Il2CppSetOptionAttribute(Unity.IL2CPP.CompilerServices.Option.DivideByZeroChecks, false)]
#endif
    public static class PoolIntHashMap<TValue>
    {
        internal static readonly PoolInternalBase Pool = new(() => new IntHashMap<TValue>(),
            obj => ((IntHashMap<TValue>)obj).Clear(), typeof(IntHashMap<TValue>), PoolInternalBase.MaxCollectionInstances,
            obj => ((IntHashMap<TValue>)obj).capacity is > 0 and <= PoolInternalBase.MaxCollectionCapacity,
            Retire);

        private static void Retire(object instance)
        {
            // Collections 1.0.1 falls back to the IntHashMap finalizer.
            if (instance is IDisposable disposable)
                disposable.Dispose();
        }

        public static PooledIntHashMap<TValue> Spawn()
        {
            return new PooledIntHashMap<TValue>((IntHashMap<TValue>) Pool.Spawn());
        }

        public static void Recycle(ref IntHashMap<TValue> instance)
        {
            var value = instance;
            instance = null;
            Recycle(value);
        }

        public static void Recycle(IntHashMap<TValue> instance)
        {
            Pool.Recycle(instance);
        }

        public static void Recycle(PooledIntHashMap<TValue> lease)
        {
            lease.Dispose();
        }
    }

    public readonly struct PooledIntHashMap<TValue> : IDisposable
    {
        public readonly IntHashMap<TValue> Value;
        private readonly long version;

        public PooledIntHashMap(IntHashMap<TValue> value)
        {
            Value = value;
            version = PoolIntHashMap<TValue>.Pool.GetLeaseVersion(value);
        }

        public void Dispose()
        {
            PoolIntHashMap<TValue>.Pool.RecycleLease(Value, version);
        }

        public static implicit operator IntHashMap<TValue>(PooledIntHashMap<TValue> pooled)
        {
            return pooled.Value;
        }

        public IntHashMap<TValue>.Enumerator GetEnumerator()
        {
            return Value.GetEnumerator();
        }

        public bool Add(int key, TValue value, out int slotIndex)
        {
            return Value.Add(key, value, out slotIndex);
        }

        public TValue GetValueByKey(int key)
        {
            return Value.GetValueByKey(key);
        }

        public void Set(int key, TValue value)
        {
            Value.Set(key, value);
        }

        public void Remove(int key)
        {
            Value.Remove(key, out _);
        }

        public bool Has(int key)
        {
            return Value.Has(key);
        }

        public bool TryGetValue(int key, out TValue value)
        {
            return Value.TryGetValue(key, out value);
        }
    }
}
